using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace EoloPrinter
{
    /// <summary>Versión publicada, tal como la devuelve la API de Eolo.</summary>
    internal sealed record UpdateInfo(Version Version, string Url, string? Notes);

    /// <summary>
    /// Actualizador: pregunta a la API cuál es la versión vigente (<c>{ data: { version, url } }</c>), descarga el ZIP
    /// y reemplaza los archivos del programa con un script que espera a que se cierre y lo vuelve a abrir.
    /// </summary>
    internal static class Updater
    {
        /// <summary>Versión de este programa (la de EoloPrinter.csproj), a tres cifras.</summary>
        public static Version Current { get; } = Normalize(typeof(Updater).Assembly.GetName().Version ?? new Version(0, 0, 0));

        public static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

        public static async Task<UpdateInfo> GetLatestAsync(HttpClient http, string endpoint)
        {
            using var response = await http.GetAsync(endpoint);
            response.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = doc.RootElement;
            if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object) root = data;

            string? version = root.TryGetProperty("version", out var v) ? v.GetString() : null;
            string? url = root.TryGetProperty("url", out var u) ? u.GetString() : null;
            string? notes = root.TryGetProperty("notas", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;

            if (!Version.TryParse(version?.Trim().TrimStart('v', 'V'), out var parsed))
                throw new InvalidDataException("La respuesta no trae una versión válida.");
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !(uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)))
                throw new InvalidDataException("La respuesta no trae una liga de descarga válida.");

            return new UpdateInfo(Normalize(parsed), uri.AbsoluteUri, notes);
        }

        /// <summary>Descarga el ZIP a una carpeta temporal y lo extrae. Devuelve la carpeta con los archivos nuevos.</summary>
        public static async Task<string> DownloadAsync(HttpClient http, UpdateInfo info, IProgress<int> progress)
        {
            string temp = TempFolder;
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
            Directory.CreateDirectory(temp);
            string zipPath = Path.Combine(temp, "Update.zip");

            using (var response = await http.GetAsync(info.Url, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                long total = response.Content.Headers.ContentLength ?? -1;
                await using var source = await response.Content.ReadAsStreamAsync();
                await using var file = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);
                var buffer = new byte[81920];
                long read = 0;
                int n, last = -1;
                while ((n = await source.ReadAsync(buffer)) > 0)
                {
                    await file.WriteAsync(buffer.AsMemory(0, n));
                    read += n;
                    int percent = total > 0 ? (int)(read * 100 / total) : 0;
                    if (percent != last) progress.Report(last = percent);
                }
            }

            string extracted = Path.Combine(temp, "Extracted");
            await Task.Run(() => ZipFile.ExtractToDirectory(zipPath, extracted));
            File.Delete(zipPath);

            // El ZIP puede traer los archivos sueltos o dentro de una sola carpeta.
            string exeName = Path.GetFileName(Application.ExecutablePath);
            if (!File.Exists(Path.Combine(extracted, exeName)))
            {
                var dirs = Directory.GetDirectories(extracted);
                if (dirs.Length == 1 && File.Exists(Path.Combine(dirs[0], exeName))) extracted = dirs[0];
                else throw new InvalidDataException($"El ZIP de la actualización no contiene {exeName}.");
            }
            return extracted;
        }

        /// <summary>Lanza el script que copia los archivos nuevos sobre los actuales y reabre el programa. Después hay que cerrar la aplicación.</summary>
        public static void ReplaceAndRestart(string newFilesPath)
        {
            string exePath = Application.ExecutablePath;
            string currentFolder = Path.GetDirectoryName(exePath)!;
            string batPath = Path.Combine(Path.GetTempPath(), "eoloprinter-update.bat");
            int pid = Environment.ProcessId;

            string bat = string.Join("\r\n",
                "@echo off",
                "chcp 65001 >nul",
                ":espera",
                $"tasklist /FI \"PID eq {pid}\" 2>nul | find \"{pid}\" >nul",
                "if not errorlevel 1 (",
                "  ping -n 2 127.0.0.1 >nul",
                "  goto espera",
                ")",
                // robocopy y no xcopy: xcopy falla sin avisar cuando el script corre sin consola.
                $"robocopy \"{newFilesPath}\" \"{currentFolder}\" /E /R:10 /W:1 >nul",
                $"start \"\" \"{exePath}\"",
                $"rmdir /S /Q \"{TempFolder}\"",
                "del \"%~f0\"",
                "");
            File.WriteAllText(batPath, bat, new UTF8Encoding(false));

            Process.Start(new ProcessStartInfo
            {
                FileName = batPath,
                WindowStyle = ProcessWindowStyle.Hidden,
                CreateNoWindow = true,
                UseShellExecute = false
            });
        }

        private static string TempFolder => Path.Combine(Path.GetTempPath(), "EoloPrinterUpdate");
    }
}
