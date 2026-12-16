using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using QRCoder;

namespace EoloPrinter
{
    public enum Align { Left, Center, Right }

    /// <summary>
    /// Convierte imágenes a comandos ESC/POS.
    ///
    /// La librería ESC-POS-USB-NET imprime las imágenes en bandas de 24 puntos (ESC *) con un salto de
    /// línea entre cada banda y siempre a 576 puntos de ancho. En impresoras de batería el avance de papel
    /// entre bandas no es exacto y aparecen líneas blancas. Aquí se usa el comando raster (GS v 0), que
    /// manda la imagen como un bloque continuo sin saltos de línea, al ancho real del papel, y con tramado
    /// opcional para no exigir tanta corriente en zonas de negro sólido.
    /// </summary>
    internal static class EscPosImage
    {
        public static byte[] Encode(Bitmap source, AppConfig cfg, int? requestedWidth, Align align, bool dither)
        {
            int paper = cfg.PaperDots;
            int w = Math.Clamp(requestedWidth ?? source.Width, 8, paper);
            int h = Math.Max(1, (int)Math.Round(source.Height * (w / (double)source.Width)));

            float[] gray = ToGray(source, w, h);
            bool[] dots = dither ? FloydSteinberg(gray, w, h) : Threshold(gray);

            // El margen se dibuja dentro de la propia imagen: no todas las impresoras
            // respetan la alineación (ESC a) con imágenes raster.
            int offset = align switch
            {
                Align.Center => (paper - w) / 2,
                Align.Right => paper - w,
                _ => 0
            };

            using var ms = new MemoryStream();
            ms.Write(new byte[] { 0x1B, 0x61, 0x00 }); // alinear a la izquierda mientras se imprime la imagen
            if (string.Equals(cfg.ImageMode, "bandas", StringComparison.OrdinalIgnoreCase))
                WriteBands(ms, dots, w, h, offset);
            else
                WriteRaster(ms, dots, w, h, offset, cfg.FragmentRows);
            ms.Write(new byte[] { 0x1B, 0x61, (byte)(align == Align.Center ? 1 : align == Align.Right ? 2 : 0) });
            return ms.ToArray();
        }

        /// <summary>Genera un QR con módulos de tamaño entero (bordes nítidos, sin reescalado).</summary>
        public static Bitmap RenderQr(string data, int targetSize)
        {
            using var generator = new QRCodeGenerator();
            using var qr = generator.CreateQrCode(data, QRCodeGenerator.ECCLevel.M);
            var matrix = qr.ModuleMatrix; // incluye la zona de silencio
            int modules = matrix.Count;
            int scale = Math.Max(1, targetSize / modules);
            var bmp = new Bitmap(modules * scale, modules * scale, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.Clear(Color.White);
            for (int y = 0; y < modules; y++)
                for (int x = 0; x < modules; x++)
                    if (matrix[y][x])
                        g.FillRectangle(Brushes.Black, x * scale, y * scale, scale, scale);
            return bmp;
        }

        private static float[] ToGray(Bitmap source, int w, int h)
        {
            using var scaled = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(scaled))
            {
                g.Clear(Color.White); // las transparencias quedan en blanco
                bool resize = w != source.Width || h != source.Height;
                g.InterpolationMode = resize ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                using var attrs = new ImageAttributes();
                attrs.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(source, new Rectangle(0, 0, w, h), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attrs);
            }

            var data = scaled.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var raw = new byte[data.Stride * h];
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0, raw, 0, raw.Length);
                var gray = new float[w * h];
                for (int y = 0; y < h; y++)
                {
                    int row = y * data.Stride;
                    for (int x = 0; x < w; x++)
                    {
                        int i = row + x * 4; // B, G, R, A
                        gray[y * w + x] = raw[i + 2] * 0.299f + raw[i + 1] * 0.587f + raw[i] * 0.114f;
                    }
                }
                return gray;
            }
            finally
            {
                scaled.UnlockBits(data);
            }
        }

        private static bool[] Threshold(float[] gray)
        {
            var dots = new bool[gray.Length];
            for (int i = 0; i < gray.Length; i++) dots[i] = gray[i] < 128f;
            return dots;
        }

        private static bool[] FloydSteinberg(float[] gray, int w, int h)
        {
            var dots = new bool[gray.Length];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float old = gray[i];
                    bool black = old < 128f;
                    dots[i] = black;
                    float err = old - (black ? 0f : 255f);
                    if (x + 1 < w) gray[i + 1] += err * 7 / 16;
                    if (y + 1 < h)
                    {
                        if (x > 0) gray[i + w - 1] += err * 3 / 16;
                        gray[i + w] += err * 5 / 16;
                        if (x + 1 < w) gray[i + w + 1] += err * 1 / 16;
                    }
                }
            }
            return dots;
        }

        /// <summary>GS v 0: imagen raster continua, en bloques de <paramref name="fragmentRows"/> filas.</summary>
        private static void WriteRaster(Stream s, bool[] dots, int w, int h, int offset, int fragmentRows)
        {
            int canvas = offset + w;
            int bytesPerRow = (canvas + 7) / 8;
            fragmentRows = Math.Clamp(fragmentRows, 8, 2000);

            for (int y0 = 0; y0 < h; y0 += fragmentRows)
            {
                int rows = Math.Min(fragmentRows, h - y0);
                s.Write(new byte[]
                {
                    0x1D, 0x76, 0x30, 0x00,
                    (byte)(bytesPerRow & 0xFF), (byte)(bytesPerRow >> 8),
                    (byte)(rows & 0xFF), (byte)(rows >> 8)
                });
                var block = new byte[bytesPerRow * rows];
                for (int y = 0; y < rows; y++)
                {
                    int src = (y0 + y) * w;
                    int dst = y * bytesPerRow;
                    for (int x = 0; x < w; x++)
                    {
                        if (!dots[src + x]) continue;
                        int cx = offset + x;
                        block[dst + (cx >> 3)] |= (byte)(0x80 >> (cx & 7));
                    }
                }
                s.Write(block);
            }
        }

        /// <summary>ESC * 33: modo clásico por bandas de 24 puntos (puede dejar líneas en impresoras de batería).</summary>
        private static void WriteBands(Stream s, bool[] dots, int w, int h, int offset)
        {
            int canvas = offset + w;
            s.Write(new byte[] { 0x1B, 0x33, 24 }); // interlineado de 24 puntos
            for (int y0 = 0; y0 < h; y0 += 24)
            {
                s.Write(new byte[] { 0x1B, 0x2A, 33, (byte)(canvas & 0xFF), (byte)(canvas >> 8) });
                var band = new byte[canvas * 3];
                for (int x = 0; x < w; x++)
                {
                    for (int k = 0; k < 24; k++)
                    {
                        int y = y0 + k;
                        if (y < h && dots[y * w + x])
                            band[(offset + x) * 3 + (k >> 3)] |= (byte)(0x80 >> (k & 7));
                    }
                }
                s.Write(band);
                s.WriteByte(0x0A);
            }
            s.Write(new byte[] { 0x1B, 0x32 }); // interlineado por defecto
        }
    }
}
