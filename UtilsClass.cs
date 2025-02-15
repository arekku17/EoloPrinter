using QRCoder;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EoloPrinter
{
    public class UtilsClass
    {
        public static async Task<Bitmap?> GetBitmapFromUrlAsync(string imageUrl)
        {
            try
            {
                using (HttpClient client = new HttpClient())
                {
                    // Descargar los datos de la imagen
                    byte[] imageBytes = await client.GetByteArrayAsync(imageUrl);

                    // Convertir los datos a un MemoryStream
                    using (MemoryStream ms = new MemoryStream(imageBytes))
                    {
                        // Crear un objeto Bitmap desde el MemoryStream
                        return new Bitmap(ms);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al descargar la imagen: {ex.Message}");
                return null; // Maneja adecuadamente los errores
            }
        }

        public static Bitmap CrearImagenConPadding(Bitmap image, int paddingHorizontal, int paddingVertical)
        {
            int newWidth = image.Width + 2 * paddingHorizontal;
            int newHeight = image.Height + 2 * paddingVertical;

            Bitmap imageWithPadding = new Bitmap(newWidth, newHeight);
            using (Graphics g = Graphics.FromImage(imageWithPadding))
            {
                g.Clear(Color.White);
                g.DrawImage(image, paddingHorizontal, paddingVertical, image.Width, image.Height);
            }
            return imageWithPadding;
        }

        public static Bitmap CrearQRConPadding(string idReserva, int paddingHorizontal)
        {
            QRCodeGenerator qrGenerator = new QRCodeGenerator();
            QRCodeData qrCodeData = qrGenerator.CreateQrCode(idReserva, QRCodeGenerator.ECCLevel.Q);
            BitmapByteQRCode qrCode = new BitmapByteQRCode(qrCodeData);
            byte[] qrCodeAsBitmapByteArr = qrCode.GetGraphic(20);

            using (MemoryStream ms = new MemoryStream(qrCodeAsBitmapByteArr))
            {
                Bitmap qrCodeImage = new Bitmap(ms);

                int newWidth = qrCodeImage.Width + 2 * paddingHorizontal;
                Bitmap qrCodeWithPadding = new Bitmap(newWidth, qrCodeImage.Height);
                using (Graphics g = Graphics.FromImage(qrCodeWithPadding))
                {
                    g.Clear(Color.White);
                    g.DrawImage(qrCodeImage, paddingHorizontal, 0);
                }
                return qrCodeWithPadding;
            }
        }
    }

}
