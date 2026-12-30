using System.Net;
using System.Text;
using System.Text.Json;

namespace EoloPrinter
{
    /// <summary>Servidor HTTP local con una sola ruta: POST /print.</summary>
    public class PrintServer : IDisposable
    {
        private readonly Func<AppConfig> _getConfig;
        private readonly Action<string> _log;
        private readonly SemaphoreSlim _printLock = new(1, 1); // un ticket a la vez
        private HttpListener? _listener;

        public PrintServer(Func<AppConfig> getConfig, Action<string> log)
        {
            _getConfig = getConfig;
            _log = log;
        }

        public bool IsRunning => _listener?.IsListening == true;

        public void Start(int port)
        {
            Stop();
            var listener = new HttpListener();
            listener.Prefixes.Add($"http://localhost:{port}/");
            listener.Prefixes.Add($"http://127.0.0.1:{port}/");
            listener.Start();
            _listener = listener;
            _ = Task.Run(() => AcceptLoop(listener));
        }

        public void Stop()
        {
            var l = _listener;
            _listener = null;
            try { l?.Close(); } catch { }
        }

        private async Task AcceptLoop(HttpListener listener)
        {
            while (listener.IsListening)
            {
                HttpListenerContext ctx;
                try
                {
                    ctx = await listener.GetContextAsync();
                }
                catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException)
                {
                    break; // servidor detenido
                }
                _ = Task.Run(() => HandleAsync(ctx));
            }
        }

        private async Task HandleAsync(HttpListenerContext ctx)
        {
            var req = ctx.Request;
            var res = ctx.Response;
            try
            {
                var cfg = _getConfig();
                string? origin = req.Headers["Origin"];
                bool originAllowed = origin == null || cfg.AllowAnyOrigin || IsOriginAllowed(origin, cfg.AllowedOrigins);

                if (origin != null && originAllowed)
                {
                    res.Headers["Access-Control-Allow-Origin"] = origin;
                    res.Headers["Vary"] = "Origin";
                    res.Headers["Access-Control-Allow-Methods"] = "POST, OPTIONS";
                    // Se aceptan los encabezados que pida el navegador en el preflight.
                    string? requestedHeaders = req.Headers["Access-Control-Request-Headers"];
                    res.Headers["Access-Control-Allow-Headers"] = string.IsNullOrWhiteSpace(requestedHeaders) ? "Content-Type" : requestedHeaders;
                    res.Headers["Access-Control-Allow-Private-Network"] = "true";
                    res.Headers["Access-Control-Max-Age"] = "600";
                }

                if (!originAllowed)
                {
                    _log($"Rechazado: origen no permitido ({origin})");
                    await WriteJson(res, 403, new { ok = false, mensaje = "Origen no permitido", detalle = origin });
                    return;
                }

                if (req.HttpMethod == "OPTIONS")
                {
                    res.StatusCode = 204;
                    res.Close();
                    return;
                }

                string path = (req.Url?.AbsolutePath ?? "").TrimEnd('/').ToLowerInvariant();
                if (path != "/print")
                {
                    await WriteJson(res, 404, new { ok = false, mensaje = "Ruta no encontrada. La única ruta es POST /print" });
                    return;
                }
                if (req.HttpMethod != "POST")
                {
                    await WriteJson(res, 405, new { ok = false, mensaje = "Método no soportado. Usa POST /print" });
                    return;
                }

                string body;
                using (var reader = new StreamReader(req.InputStream, Encoding.UTF8))
                    body = await reader.ReadToEndAsync();

                try
                {
                    var commands = PrintJob.Parse(body);
                    await _printLock.WaitAsync();
                    try
                    {
                        await new PrintJob(cfg).RunAsync(commands);
                    }
                    finally
                    {
                        _printLock.Release();
                    }
                    _log($"Impreso: {commands.Count} comando(s) en \"{cfg.PrinterName}\" ({cfg.PaperWidthMm}mm)");
                    await WriteJson(res, 200, new { ok = true, mensaje = "Impresión enviada", comandos = commands.Count });
                }
                catch (CommandException ex)
                {
                    _log("Error en comandos: " + ex.Message);
                    await WriteJson(res, 400, new { ok = false, mensaje = "Error en los comandos", detalle = ex.Message });
                }
                catch (Exception ex)
                {
                    _log("Error de impresión: " + ex.Message);
                    await WriteJson(res, 500, new { ok = false, mensaje = "Error en la impresión", detalle = ex.Message });
                }
            }
            catch (Exception ex)
            {
                _log("Error atendiendo la petición: " + ex.Message);
                try { res.Abort(); } catch { }
            }
        }

        private static bool IsOriginAllowed(string origin, string allowed)
        {
            foreach (var entry in allowed.Split(new[] { ',', ';', ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string e = entry.Trim().TrimEnd('/');
                if (e == "*" || string.Equals(e, origin.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static async Task WriteJson(HttpListenerResponse res, int status, object payload)
        {
            byte[] buffer = JsonSerializer.SerializeToUtf8Bytes(payload);
            res.StatusCode = status;
            res.ContentType = "application/json; charset=utf-8";
            res.ContentLength64 = buffer.Length;
            await res.OutputStream.WriteAsync(buffer);
            res.Close();
        }

        public void Dispose() => Stop();
    }
}
