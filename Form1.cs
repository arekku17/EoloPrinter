using System.Diagnostics;
using System.Reflection.Metadata;

namespace EoloPrinter
{
    public partial class Form1 : Form
    {
        private const string currentVersion = "1.9";
        public Form1()
        {
            InitializeComponent();
            CheckVersionAsync();
        }

        private async void CheckVersionAsync()
        {
            try
            {
                using (HttpClient client = new HttpClient())
                {
                    string versionUrl = "https://raw.githubusercontent.com/arekku17/AutoUpdate-EoloPrinter/refs/heads/main/Ver";
                    string onlineVersion = await client.GetStringAsync(versionUrl);

                    // Elimina caracteres invisibles y espacios en blanco
                    onlineVersion = onlineVersion.Trim();


                    if (onlineVersion.Equals(currentVersion))
                    {
                        Form2 form2 = new Form2();
                        form2.Show();
                        this.Hide();
                    }else{
                        var result = MessageBox.Show(
                            $"Una nueva actualización está disponible (v{onlineVersion}). Tu versión actual es {currentVersion} ¿Quieres descargar la nueva versión?",
                            "Actualización disponible",
                            MessageBoxButtons.YesNo);
                        if (result == DialogResult.Yes)
                        {
                            await DownloadUpdateAsync(onlineVersion);
                        }
                        else
                        {
                            Application.Exit();
                        }

                    }
                }
               
            }
            catch (Exception ex) {
                MessageBox.Show($"Error: {ex.Message}");
            }
        }

        private async Task DownloadUpdateAsync(string onlineVersion)
        {
            try
            {
                using (HttpClient client = new HttpClient())
                {
                    string updateUrl = "https://raw.githubusercontent.com/arekku17/AutoUpdate-EoloPrinter/refs/heads/main/Update";
                    // URL del archivo ZIP que contiene la nueva versión
                    string updateZipUrl = await client.GetStringAsync(updateUrl);

                    // Carpeta temporal para la descarga y extracción
                    string tempFolder = Path.Combine(Application.StartupPath, "TempUpdate");
                    if (Directory.Exists(tempFolder))
                        Directory.Delete(tempFolder, true);
                    Directory.CreateDirectory(tempFolder);

                    // Ruta del archivo ZIP descargado
                    string zipPath = Path.Combine(tempFolder, "Update.zip");

                    // Descargar el archivo ZIP
                    using (var response = await client.GetAsync(updateZipUrl, HttpCompletionOption.ResponseHeadersRead))
                    {
                        response.EnsureSuccessStatusCode();
                        using (var contentStream = await response.Content.ReadAsStreamAsync())
                        using (var fileStream = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true))
                        {
                            await contentStream.CopyToAsync(fileStream);
                        }
                    }


                    // Extraer el archivo ZIP
                    string extractPath = Path.Combine(tempFolder, "Extracted");
                    System.IO.Compression.ZipFile.ExtractToDirectory(zipPath, extractPath);

                    MessageBox.Show("Actualización descargada. Reiniciando aplicación...");

                    // Llamar a replaceAndRestart para reemplazar todos los archivos y reiniciar
                    replaceAndRestart(extractPath);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error descargando o aplicando actualización: {ex.Message}");
            }
        }

        private void replaceAndRestart(string newFilesPath)
        {
            string currentFolder = Application.StartupPath;
            string batFilePath = Path.Combine(Path.GetTempPath(), "update.bat");

            // Crear un script por lotes para reemplazar todos los archivos y reiniciar la aplicación
            string batContent = $@"
        @echo off
        timeout 2
        xcopy /Y /E /I ""{newFilesPath}"" ""{currentFolder}""
        start """" ""{Path.Combine(currentFolder, Path.GetFileName(Application.ExecutablePath))}""
        rmdir /S /Q ""{newFilesPath}""
        del ""%~f0""";

            File.WriteAllText(batFilePath, batContent);

            // Ejecutar el script por lotes y cerrar la aplicación actual
            ProcessStartInfo startInfo = new ProcessStartInfo()
            {
                FileName = batFilePath,
                WindowStyle = ProcessWindowStyle.Hidden,
                CreateNoWindow = true
            };

            Process.Start(startInfo);
            Application.Exit(); // Cerrar la aplicación actual
        }


    }
}
