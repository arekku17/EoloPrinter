using System.Text.Json;

namespace EoloPrinter
{
    /// <summary>Configuración del programa. Se guarda en %APPDATA%\EoloPrinter\config.json.</summary>
    public class AppConfig
    {
        /// <summary>Nombre (o nombre compartido, p. ej. \\PC\PRINT-EOLO) de la impresora en Windows.</summary>
        public string PrinterName { get; set; } = "POS58 Printer";

        /// <summary>Ancho del papel en mm: 58 u 80.</summary>
        public int PaperWidthMm { get; set; } = 58;

        public int Port { get; set; } = 9000;

        /// <summary>Orígenes web permitidos separados por coma. "*" permite cualquiera.</summary>
        public string AllowedOrigins { get; set; } = "https://eolo.app";

        /// <summary>Sin bloqueo de CORS: cualquier página web puede mandar a imprimir (ignora AllowedOrigins).</summary>
        public bool AllowAnyOrigin { get; set; } = false;

        public string CodePage{ get; set; } = "IBM860";

        /// <summary>"raster" (GS v 0, continuo, recomendado) o "bandas" (ESC *, clásico).</summary>
        public string ImageMode { get; set; } = "raster";

        /// <summary>Tramado Floyd-Steinberg: menos negro sólido, mejor para impresoras de batería.</summary>
        public bool Dither { get; set; } = true;

        /// <summary>Filas por bloque en modo raster.</summary>
        public int FragmentRows { get; set; } = 240;

        /// <summary>Ruta de la API que devuelve la versión vigente y la liga del ZIP: <c>{ data: { version, url } }</c>.</summary>
        public string UpdateUrl { get; set; } = "https://eolo-api.fly.dev/api/v1/eoloprinter/version";

        /// <summary>Puntos imprimibles por línea (203 dpi).</summary>
        public int PaperDots => PaperWidthMm == 58 ? 384 : 576;

        /// <summary>Caracteres por línea con la fuente normal.</summary>
        public int PaperColumns => PaperWidthMm == 58 ? 32 : 48;

        public static string FilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EoloPrinter", "config.json");

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var cfg = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(FilePath));
                    if (cfg != null)
                    {
                        if (cfg.PaperWidthMm != 58) cfg.PaperWidthMm = 80;
                        if (cfg.Port < 1 || cfg.Port > 65535) cfg.Port = 9000;
                        if (cfg.FragmentRows < 8) cfg.FragmentRows = 240;
                        return cfg;
                    }
                }
            }
            catch
            {
                // Archivo dañado: se usan los valores por defecto.
            }
            return new AppConfig();
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }

        public AppConfig Clone() => (AppConfig)MemberwiseClone();
    }
}
