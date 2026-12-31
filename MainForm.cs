using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Text;
using System.Text.Json;

namespace EoloPrinter
{
    public class MainForm : Form
    {
        private static readonly string AppVersion = Updater.Current.ToString(3);

        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(40) };
        private AppConfig _config = AppConfig.Load();
        private readonly PrintServer _server;

        private readonly ComboBox _cmbPrinter = new();
        private readonly RadioButton _rb58 = new();
        private readonly RadioButton _rb80 = new();
        private readonly NumericUpDown _numPort = new();
        private readonly TextBox _txtOrigins = new();
        private readonly CheckBox _chkAnyOrigin = new();
        private readonly ComboBox _cmbImageMode = new();
        private readonly CheckBox _chkDither = new();
        private readonly Label _lblStatus = new();
        private readonly TextBox _txtLog = new();
        private readonly Button _btnTest = new();
        private readonly Spinner _spinner = new();
        private readonly Label _lblUpdate = new();
        private readonly ProgressBar _prgUpdate = new();
        private readonly Button _btnUpdate = new();
        private bool _checkingUpdate;

        public MainForm()
        {
            _server = new PrintServer(() => _config, Log);
            BuildUi();
            LoadConfigIntoUi();
            StartServer();
        }

        // ---------- Interfaz ----------

        private void BuildUi()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            Text = $"Eolo Printer v{AppVersion}";
            ClientSize = new Size(760, 474);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var title = new Label
            {
                Text = "Eolo Printer",
                Font = new Font("Segoe UI", 16F, FontStyle.Bold),
                Location = new Point(16, 10),
                AutoSize = true
            };
            var lblVersion = new Label
            {
                Text = $"v{AppVersion}",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(99, 121, 154),
                AutoSize = true
            };
            lblVersion.Location = new Point(title.Left + title.PreferredWidth, 21);
            _lblStatus.Location = new Point(lblVersion.Left + lblVersion.PreferredWidth + 14, 21);
            _lblStatus.AutoSize = true;
            _lblStatus.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            Controls.Add(title);
            Controls.Add(lblVersion);
            Controls.Add(_lblStatus);

            // --- Configuración ---
            var grpConfig = new GroupBox { Text = "Configuración", Location = new Point(16, 52), Size = new Size(728, 176) };

            grpConfig.Controls.Add(MakeLabel("Impresora (nombre compartido):", 14, 28));
            _cmbPrinter.Location = new Point(210, 24);
            _cmbPrinter.Size = new Size(380, 23);
            _cmbPrinter.DropDownStyle = ComboBoxStyle.DropDown; // se puede escribir un nombre compartido, p. ej. \\PC\PRINT-EOLO
            grpConfig.Controls.Add(_cmbPrinter);
            var btnRefresh = new Button { Text = "Actualizar lista", Location = new Point(600, 23), Size = new Size(114, 25) };
            btnRefresh.Click += (_, _) => FillPrinters(_cmbPrinter.Text);
            grpConfig.Controls.Add(btnRefresh);

            grpConfig.Controls.Add(MakeLabel("Tamaño del papel:", 14, 60));
            _rb58.Text = "58 mm";
            _rb58.Location = new Point(210, 58);
            _rb58.AutoSize = true;
            _rb80.Text = "80 mm";
            _rb80.Location = new Point(290, 58);
            _rb80.AutoSize = true;
            grpConfig.Controls.Add(_rb58);
            grpConfig.Controls.Add(_rb80);

            grpConfig.Controls.Add(MakeLabel("Puerto:", 400, 60));
            _numPort.Location = new Point(452, 57);
            _numPort.Size = new Size(80, 23);
            _numPort.Minimum = 1;
            _numPort.Maximum = 65535;
            grpConfig.Controls.Add(_numPort);

            grpConfig.Controls.Add(MakeLabel("Orígenes web permitidos:", 14, 92));
            _txtOrigins.Location = new Point(210, 88);
            _txtOrigins.Size = new Size(380, 23);
            _txtOrigins.PlaceholderText = "https://eolo.app, http://localhost:3000  (o * para cualquiera)";
            grpConfig.Controls.Add(_txtOrigins);

            _chkAnyOrigin.Text = "Sin bloqueo CORS";
            _chkAnyOrigin.Location = new Point(600, 90);
            _chkAnyOrigin.AutoSize = true;
            _chkAnyOrigin.CheckedChanged += (_, _) => _txtOrigins.Enabled = !_chkAnyOrigin.Checked;
            new ToolTip().SetToolTip(_chkAnyOrigin, "Permite que cualquier página web mande a imprimir, sin revisar el origen.");
            grpConfig.Controls.Add(_chkAnyOrigin);

            grpConfig.Controls.Add(MakeLabel("Modo de imagen:", 14, 124));
            _cmbImageMode.Location = new Point(210, 120);
            _cmbImageMode.Size = new Size(380, 23);
            _cmbImageMode.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbImageMode.Items.Add("Raster continuo (recomendado, evita líneas)");
            _cmbImageMode.Items.Add("Clásico por bandas (ESC *)");
            grpConfig.Controls.Add(_cmbImageMode);

            _chkDither.Text = "Tramado en imágenes (recomendado para impresoras de batería)";
            _chkDither.Location = new Point(210, 148);
            _chkDither.AutoSize = true;
            grpConfig.Controls.Add(_chkDither);

            var btnSave = new Button { Text = "Guardar", Location = new Point(600, 138), Size = new Size(114, 28) };
            btnSave.Click += (_, _) => SaveConfig();
            grpConfig.Controls.Add(btnSave);
            Controls.Add(grpConfig);

            // --- Prueba ---
            _btnTest.Text = "Imprimir recibo de prueba";
            _btnTest.Location = new Point(16, 238);
            _btnTest.Size = new Size(200, 30);
            _btnTest.Click += async (_, _) => await TestTicket();
            Controls.Add(_btnTest);

            // --- Registro ---
            Controls.Add(MakeLabel("Registro:", 16, 278));
            _txtLog.Location = new Point(16, 298);
            _txtLog.Size = new Size(728, 124);
            _txtLog.Multiline = true;
            _txtLog.ReadOnly = true;
            _txtLog.ScrollBars = ScrollBars.Vertical;
            _txtLog.Font = new Font("Consolas", 9F);
            _txtLog.BackColor = Color.White;
            Controls.Add(_txtLog);

            // --- Actualizaciones ---
            Controls.Add(new Label { BorderStyle = BorderStyle.Fixed3D, Location = new Point(16, 432), Size = new Size(728, 2) });
            _spinner.Location = new Point(16, 444);
            _spinner.Visible = false;
            Controls.Add(_spinner);
            _lblUpdate.Location = new Point(16, 446);
            _lblUpdate.AutoSize = true;
            _lblUpdate.Text = $"Versión instalada: v{AppVersion}";
            Controls.Add(_lblUpdate);
            _prgUpdate.Location = new Point(360, 446);
            _prgUpdate.Size = new Size(218, 16);
            _prgUpdate.Visible = false;
            Controls.Add(_prgUpdate);
            _btnUpdate.Text = "Buscar actualización";
            _btnUpdate.Location = new Point(590, 439);
            _btnUpdate.Size = new Size(154, 28);
            _btnUpdate.Click += async (_, _) => await CheckUpdateAsync(true);
            Controls.Add(_btnUpdate);

            ResumeLayout(false);
            PerformLayout();
        }

        private static Label MakeLabel(string text, int x, int y) => new() { Text = text, Location = new Point(x, y), AutoSize = true };

        // ---------- Configuración ----------

        private void FillPrinters(string selected)
        {
            _cmbPrinter.Items.Clear();
            try
            {
                foreach (string name in PrinterSettings.InstalledPrinters)
                    _cmbPrinter.Items.Add(name);
            }
            catch
            {
                // Sin servicio de impresión: se puede escribir el nombre a mano.
            }
            _cmbPrinter.Text = selected;
        }

        private void LoadConfigIntoUi()
        {
            FillPrinters(_config.PrinterName);
            _rb58.Checked = _config.PaperWidthMm == 58;
            _rb80.Checked = _config.PaperWidthMm != 58;
            _numPort.Value = _config.Port;
            _txtOrigins.Text = _config.AllowedOrigins;
            _chkAnyOrigin.Checked = _config.AllowAnyOrigin;
            _txtOrigins.Enabled = !_config.AllowAnyOrigin;
            _cmbImageMode.SelectedIndex = _config.ImageMode == "bandas" ? 1 : 0;
            _chkDither.Checked = _config.Dither;
        }

        private void SaveConfig()
        {
            string printer = _cmbPrinter.Text.Trim();
            if (printer.Length == 0)
            {
                MessageBox.Show(this, "Escribe o elige el nombre de la impresora.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var cfg = _config.Clone();
            cfg.PrinterName = printer;
            cfg.PaperWidthMm = _rb58.Checked ? 58 : 80;
            cfg.Port = (int)_numPort.Value;
            cfg.AllowedOrigins = _txtOrigins.Text.Trim();
            cfg.AllowAnyOrigin = _chkAnyOrigin.Checked;
            cfg.ImageMode = _cmbImageMode.SelectedIndex == 1 ? "bandas" : "raster";
            cfg.Dither = _chkDither.Checked;

            bool portChanged = cfg.Port != _config.Port;
            _config = cfg;
            try
            {
                cfg.Save();
                Log($"Configuración guardada: \"{cfg.PrinterName}\", {cfg.PaperWidthMm}mm, puerto {cfg.Port}, " +
                    (cfg.AllowAnyOrigin ? "sin bloqueo CORS (cualquier origen)" : $"orígenes: {cfg.AllowedOrigins}"));
            }
            catch (Exception ex)
            {
                Log("No se pudo guardar la configuración: " + ex.Message);
            }

            if (portChanged || !_server.IsRunning)
                StartServer();
        }

        private void StartServer()
        {
            try
            {
                _server.Start(_config.Port);
                _lblStatus.ForeColor = Color.ForestGreen;
                _lblStatus.Text = $"Servidor activo:  POST http://localhost:{_config.Port}/print";
                Log($"Servidor escuchando en http://localhost:{_config.Port}/print");
            }
            catch (Exception ex)
            {
                _lblStatus.ForeColor = Color.Firebrick;
                _lblStatus.Text = $"Servidor detenido: no se pudo abrir el puerto {_config.Port}";
                Log($"No se pudo iniciar el servidor en el puerto {_config.Port}: {ex.Message}");
            }
        }

        // ---------- Prueba ----------

        /// <summary>Manda un recibo de ejemplo a /print, igual que lo haría la página web.</summary>
        private async Task TestTicket()
        {
            string logo;
            using (var ms = new MemoryStream())
            {
                Properties.Resources.EOLO_PERFIL_600px.Save(ms, ImageFormat.Png);
                logo = Convert.ToBase64String(ms.ToArray());
            }
            var commands = new[]
            {
                "AlignCenter()",
                $"Image('{logo}', {(_config.PaperWidthMm == 58 ? 200 : 280)})",
                "NewLines(1)",
                "BoldMode('ESTACIONAMIENTO EOLO')",
                "Append('Recibo de prueba')",
                "AlignLeft()",
                "Separator()",
                $"Append('Fecha: {DateTime.Now:dd/MM/yyyy HH:mm}')",
                "Append('Folio: 000123')",
                "Append('Placa: ABC-123')",
                "Separator()",
                "AlignCenter()",
                "DoubleWidth2()",
                "BoldMode('Total: $150.00')",
                "NormalWidth()",
                "NewLines(1)",
                "QrCode('https://eolo.app/facturacion')",
                "CondensedMode('Para facturar ingresa a https://eolo.app/facturacion')",
                "AlignLeft()",
                "NewLines(3)",
                "FullPaperCut()"
            };

            _btnTest.Enabled = false;
            try
            {
                using var content = new StringContent(JsonSerializer.Serialize(commands), Encoding.UTF8, "application/json");
                using var response = await Http.PostAsync($"http://localhost:{_config.Port}/print", content);
                string body = await response.Content.ReadAsStringAsync();
                Log($"Respuesta {(int)response.StatusCode}: {body}");
            }
            catch (Exception ex)
            {
                Log("No se pudo enviar la prueba: " + ex.Message);
            }
            finally
            {
                _btnTest.Enabled = true;
            }
        }

        // ---------- Actualizaciones ----------

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            await CheckUpdateAsync(false);
        }

        private void SetUpdateStatus(string text, Color color, bool spinning)
        {
            _spinner.Spinning = spinning;
            _lblUpdate.Left = spinning ? _spinner.Right + 8 : _spinner.Left;
            _lblUpdate.ForeColor = color;
            _lblUpdate.Text = text;
        }

        /// <summary>Pregunta a la API por la versión vigente; si es más nueva, ofrece descargarla e instalarla.</summary>
        private async Task CheckUpdateAsync(bool manual)
        {
            if (_checkingUpdate) return;
            _checkingUpdate = true;
            _btnUpdate.Enabled = false;
            _prgUpdate.Visible = false;
            SetUpdateStatus($"v{AppVersion} · Buscando actualizaciones…", SystemColors.ControlText, true);
            string step = "buscar actualizaciones";
            try
            {
                // La animación se deja ver un momento aunque la API conteste al instante.
                var minimum = Task.Delay(1200);
                string endpoint = Environment.GetEnvironmentVariable("EOLOPRINTER_UPDATE_URL") is { Length: > 0 } custom ? custom : _config.UpdateUrl;
                var info = await Updater.GetLatestAsync(Http, endpoint);
                await minimum;

                if (info.Version <= Updater.Current)
                {
                    SetUpdateStatus($"v{AppVersion} · Tienes la versión más reciente.", Color.ForestGreen, false);
                    if (manual) Log($"Sin actualizaciones: v{AppVersion} es la versión más reciente.");
                    return;
                }

                string latest = info.Version.ToString(3);
                SetUpdateStatus($"v{AppVersion} · Nueva versión disponible: v{latest}", Color.FromArgb(36, 101, 223), false);
                Log($"Actualización disponible: v{latest} (instalada: v{AppVersion}).");
                var answer = MessageBox.Show(this,
                    $"Una nueva actualización está disponible (v{latest}). Tu versión actual es v{AppVersion}." +
                    (string.IsNullOrWhiteSpace(info.Notes) ? "" : $"\n\n{info.Notes}") +
                    "\n\n¿Quieres descargar la nueva versión?",
                    "Actualización disponible", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (answer != DialogResult.Yes) return;

                step = "descargar la actualización";
                _prgUpdate.Value = 0;
                _prgUpdate.Visible = true;
                SetUpdateStatus($"Descargando v{latest}… 0%", SystemColors.ControlText, true);
                var progress = new Progress<int>(p =>
                {
                    _prgUpdate.Value = Math.Clamp(p, 0, 100);
                    _lblUpdate.Text = $"Descargando v{latest}… {p}%";
                });
                string newFiles = await Updater.DownloadAsync(Http, info, progress);

                step = "instalar la actualización";
                _prgUpdate.Visible = false;
                SetUpdateStatus($"Instalando v{latest}… el programa se va a reiniciar.", SystemColors.ControlText, true);
                Log($"Actualización v{latest} descargada. Reiniciando…");
                Updater.ReplaceAndRestart(newFiles);
                await Task.Delay(600);
                Application.Exit();
            }
            catch (Exception ex)
            {
                _prgUpdate.Visible = false;
                SetUpdateStatus($"v{AppVersion} · No se pudo {step}.", Color.Firebrick, false);
                Log($"No se pudo {step}: {ex.Message}");
            }
            finally
            {
                _checkingUpdate = false;
                _btnUpdate.Enabled = true;
            }
        }

        // ---------- Registro ----------

        private void Log(string message)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                // Aún no hay ventana (arranque): se agrega directo.
                if (!IsDisposed && !InvokeRequired) AppendLog(message);
                return;
            }
            if (InvokeRequired)
            {
                try { BeginInvoke(() => AppendLog(message)); } catch { }
                return;
            }
            AppendLog(message);
        }

        private void AppendLog(string message)
        {
            if (_txtLog.TextLength > 60000) _txtLog.Clear();
            _txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _server.Dispose();
            base.OnFormClosed(e);
        }
    }
}
