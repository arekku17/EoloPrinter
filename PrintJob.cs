using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ESC_POS_USB_NET.Enums;
using ESC_POS_USB_NET.Printer;

namespace EoloPrinter
{
    /// <summary>Error en un comando recibido (se responde con 400).</summary>
    public class CommandException : Exception
    {
        public CommandException(string message) : base(message) { }
    }

    /// <summary>Un argumento de un comando. Quoted = venía entre comillas (es texto literal).</summary>
    public readonly record struct Arg(string Text, bool Quoted);

    public record Command(string Name, List<Arg> Args);

    /// <summary>
    /// Interpreta el arreglo recibido en /print y lo manda a la impresora.
    ///
    /// Cada elemento del arreglo es un comando de la librería ESC-POS-USB-NET escrito como llamada:
    ///   "Append('Hola')", "AlignCenter()", "Image('https://...')", "QrCode('texto')", "FullPaperCut()"
    /// o como objeto: { "cmd": "Append", "args": ["Hola"] }
    /// </summary>
    public class PrintJob
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
        private static readonly Regex CallRegex = new(@"^\s*([A-Za-z_]\w*)\s*\((.*)\)\s*;?\s*$", RegexOptions.Singleline | RegexOptions.Compiled);
        private static readonly Regex BareRegex = new(@"^\s*([A-Za-z_]\w*)\s*;?\s*$", RegexOptions.Compiled);

        private readonly AppConfig _cfg;
        private readonly Printer _printer;
        private Align _align = Align.Left;

        public PrintJob(AppConfig cfg)
        {
            _cfg = cfg;
            _printer = new Printer(cfg.PrinterName, cfg.CodePage);
        }

        // ---------- Lectura del body ----------

        public static List<Command> Parse(string body)
        {
            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(body, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            }
            catch (JsonException ex)
            {
                throw new CommandException("El body no es JSON válido: " + ex.Message);
            }

            using (doc)
            {
                var root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("commands", out var inner))
                    root = inner;
                if (root.ValueKind != JsonValueKind.Array)
                    throw new CommandException("El body debe ser un arreglo de comandos, p. ej. [\"Append('Test')\", \"FullPaperCut()\"].");

                var list = new List<Command>();
                int index = 0;
                foreach (var item in root.EnumerateArray())
                {
                    try
                    {
                        list.Add(item.ValueKind switch
                        {
                            JsonValueKind.String => ParseCall(item.GetString() ?? ""),
                            JsonValueKind.Object => ParseObject(item),
                            _ => throw new CommandException("Cada comando debe ser un texto o un objeto.")
                        });
                    }
                    catch (CommandException ex)
                    {
                        throw new CommandException($"Comando #{index + 1}: {ex.Message}");
                    }
                    index++;
                }
                return list;
            }
        }

        private static Command ParseObject(JsonElement obj)
        {
            string? name = null;
            foreach (var key in new[] { "cmd", "command", "comando" })
                if (obj.TryGetProperty(key, out var n) && n.ValueKind == JsonValueKind.String) { name = n.GetString(); break; }
            if (string.IsNullOrWhiteSpace(name))
                throw new CommandException("Al objeto le falta la propiedad \"cmd\".");

            var args = new List<Arg>();
            if (obj.TryGetProperty("args", out var a))
            {
                if (a.ValueKind == JsonValueKind.Array)
                    foreach (var e in a.EnumerateArray()) args.Add(ToArg(e));
                else
                    args.Add(ToArg(a));
            }
            return new Command(name!.Trim(), args);
        }

        private static Arg ToArg(JsonElement e) => e.ValueKind switch
        {
            JsonValueKind.String => new Arg(e.GetString() ?? "", true),
            JsonValueKind.True => new Arg("true", false),
            JsonValueKind.False => new Arg("false", false),
            JsonValueKind.Number => new Arg(e.GetRawText(), false),
            _ => throw new CommandException("Argumento no soportado: " + e.GetRawText())
        };

        private static Command ParseCall(string text)
        {
            var m = CallRegex.Match(text);
            if (m.Success)
                return new Command(m.Groups[1].Value, ParseArgs(m.Groups[2].Value));
            m = BareRegex.Match(text);
            if (m.Success)
                return new Command(m.Groups[1].Value, new List<Arg>());
            throw new CommandException($"No se entiende \"{Shorten(text)}\". Usa el formato Comando(argumentos), p. ej. Append('Hola').");
        }

        private static List<Arg> ParseArgs(string s)
        {
            var args = new List<Arg>();
            int i = 0;
            while (true)
            {
                while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
                if (i >= s.Length)
                {
                    if (args.Count > 0) throw new CommandException("Sobra una coma al final de los argumentos.");
                    break;
                }

                if (s[i] == '\'' || s[i] == '"')
                {
                    char quote = s[i++];
                    var sb = new StringBuilder();
                    bool closed = false;
                    while (i < s.Length)
                    {
                        char c = s[i++];
                        if (c == '\\' && i < s.Length)
                        {
                            char e = s[i++];
                            sb.Append(e switch { 'n' => '\n', 't' => '\t', 'r' => '\r', _ => e });
                        }
                        else if (c == quote) { closed = true; break; }
                        else sb.Append(c);
                    }
                    if (!closed) throw new CommandException("Falta cerrar una comilla.");
                    args.Add(new Arg(sb.ToString(), true));
                }
                else
                {
                    int start = i;
                    while (i < s.Length && s[i] != ',') i++;
                    string token = s[start..i].Trim();
                    if (token.Length == 0) throw new CommandException("Hay un argumento vacío.");
                    args.Add(new Arg(token, false));
                }

                while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
                if (i >= s.Length) break;
                if (s[i] != ',') throw new CommandException("Se esperaba una coma entre argumentos.");
                i++;
            }
            return args;
        }

        // ---------- Ejecución ----------

        public async Task RunAsync(List<Command> commands)
        {
            for (int i = 0; i < commands.Count; i++)
            {
                try
                {
                    await ExecuteAsync(commands[i]);
                }
                catch (CommandException ex)
                {
                    throw new CommandException($"Comando #{i + 1} ({commands[i].Name}): {ex.Message}");
                }
            }
            _printer.PrintDocument();
        }

        private async Task ExecuteAsync(Command c)
        {
            var a = c.Args;
            switch (c.Name.ToLowerInvariant())
            {
                // Texto
                case "print":
                case "println":
                case "text":
                case "append":
                    _printer.Append(Str(a, 0));
                    break;
                case "appendwithoutlf":
                    _printer.AppendWithoutLf(Str(a, 0));
                    break;
                case "newline":
                    Raw(0x0A);
                    break;
                case "newlines":
                    Raw(Enumerable.Repeat((byte)0x0A, Int(a, 0, 1, 1, 50)).ToArray());
                    break;
                case "separator":
                    {
                        string ch = a.Count > 0 ? a[0].Text : "-";
                        if (ch.Length != 1) throw new CommandException("Separator recibe un solo carácter.");
                        _printer.Append(new string(ch[0], _cfg.PaperColumns));
                        break;
                    }

                // Estilos: con texto imprimen esa línea; con true/false (o sin argumentos) encienden/apagan el modo.
                case "boldmode":
                case "bold":
                    Mode(a, _printer.BoldMode, _printer.BoldMode);
                    break;
                case "underlinemode":
                case "underline":
                    Mode(a, _printer.UnderlineMode, _printer.UnderlineMode);
                    break;
                case "expandedmode":
                case "expanded":
                    Mode(a, _printer.ExpandedMode, _printer.ExpandedMode);
                    break;
                case "condensedmode":
                case "condensed":
                    Mode(a, _printer.CondensedMode, _printer.CondensedMode);
                    break;
                case "font":
                    {
                        string fontName = a.Count > 1 ? a[1].Text : "FontA";
                        if (!Enum.TryParse<Fonts>(fontName, true, out var font))
                            throw new CommandException($"Fuente desconocida \"{fontName}\". Opciones: {string.Join(", ", Enum.GetNames<Fonts>())}.");
                        _printer.Font(Str(a, 0), font);
                        break;
                    }
                case "normalwidth": _printer.NormalWidth(); break;
                case "doublewidth2": _printer.DoubleWidth2(); break;
                case "doublewidth3": _printer.DoubleWidth3(); break;
                case "normallineheight": _printer.NormalLineHeight(); break;
                case "setlineheight": _printer.SetLineHeight((byte)Int(a, 0, null, 0, 255)); break;

                // Alineación
                case "alignleft": _printer.AlignLeft(); _align = Align.Left; break;
                case "aligncenter": _printer.AlignCenter(); _align = Align.Center; break;
                case "alignright": _printer.AlignRight(); _align = Align.Right; break;

                // Imágenes
                case "image":
                    await ImageAsync(Str(a, 0), OptWidth(a, 1), null);
                    break;
                case "imageurl":
                    await ImageAsync(Str(a, 0), OptWidth(a, 1), true);
                    break;
                case "imagebase64":
                    await ImageAsync(Str(a, 0), OptWidth(a, 1), false);
                    break;

                // QR y códigos de barras
                case "qrcode":
                case "qr":
                    {
                        int size = OptWidth(a, 1) ?? (_cfg.PaperWidthMm == 58 ? 240 : 300);
                        using var qr = EscPosImage.RenderQr(Str(a, 0), size);
                        Raw(EscPosImage.Encode(qr, _cfg, null, _align, dither: false));
                        break;
                    }
                case "qrcodenative":
                    {
                        if (a.Count > 1)
                        {
                            if (!Enum.TryParse<QrCodeSize>(a[1].Text, true, out var qs) && !Enum.TryParse("Size" + a[1].Text, true, out qs))
                                throw new CommandException("Tamaño de QR nativo: Size0, Size1 o Size2.");
                            _printer.QrCode(Str(a, 0), qs);
                        }
                        else _printer.QrCode(Str(a, 0));
                        break;
                    }
                case "code128": _printer.Code128(Str(a, 0), Position(a, 1)); break;
                case "code39": _printer.Code39(Str(a, 0), Position(a, 1)); break;
                case "ean13": _printer.Ean13(Str(a, 0), Position(a, 1)); break;

                // Control
                case "fullpapercut": _printer.FullPaperCut(); break;
                case "partialpapercut": _printer.PartialPaperCut(); break;
                case "opendrawer": _printer.OpenDrawer(); break;
                case "testprinter": _printer.TestPrinter(); break;
                case "autotest": _printer.AutoTest(); break;
                case "initializeprint":
                case "initializeprinter":
                    Raw(0x1B, 0x40);
                    _align = Align.Left;
                    break;
                case "clear":
                    _printer.Clear();
                    _align = Align.Left;
                    break;
                case "raw":
                    Raw(a.Select((_, i) => (byte)Int(a, i, null, 0, 255)).ToArray());
                    break;
                case "printdocument":
                    break; // el documento se envía solo al terminar el arreglo

                default:
                    throw new CommandException("Comando desconocido.");
            }
        }

        private async Task ImageAsync(string source, int? width, bool? isUrl)
        {
            source = source.Trim();
            bool url = isUrl ?? (source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || source.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

            byte[] bytes;
            if (url)
            {
                try
                {
                    bytes = await Http.GetByteArrayAsync(source);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or UriFormatException)
                {
                    throw new CommandException("No se pudo descargar la imagen: " + ex.Message);
                }
            }
            else
            {
                if (source.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    int comma = source.IndexOf(',');
                    if (comma >= 0) source = source[(comma + 1)..];
                }
                try
                {
                    bytes = Convert.FromBase64String(source);
                }
                catch (FormatException)
                {
                    throw new CommandException("La imagen no es una URL http(s) ni un base64 válido.");
                }
            }

            Bitmap bmp;
            using var ms = new MemoryStream(bytes);
            try
            {
                bmp = new Bitmap(ms);
            }
            catch (ArgumentException)
            {
                throw new CommandException("El contenido recibido no es una imagen soportada (PNG, JPG, BMP o GIF).");
            }
            using (bmp)
                Raw(EscPosImage.Encode(bmp, _cfg, width, _align, _cfg.Dither));
        }

        // ---------- Ayudas ----------

        private void Raw(params byte[] bytes) => _printer.Append(bytes);

        private static void Mode(List<Arg> a, Action<string> withText, Action<PrinterModeState> withState)
        {
            if (a.Count == 0) { withState(PrinterModeState.On); return; }
            if (!a[0].Quoted && TryBool(a[0].Text, out bool on)) { withState(on ? PrinterModeState.On : PrinterModeState.Off); return; }
            withText(a[0].Text);
        }

        private static bool TryBool(string s, out bool value)
        {
            switch (s.ToLowerInvariant())
            {
                case "true": case "on": case "1": value = true; return true;
                case "false": case "off": case "0": value = false; return true;
                default: value = false; return false;
            }
        }

        private static string Str(List<Arg> a, int i)
        {
            if (a.Count <= i) throw new CommandException("Falta el argumento de texto.");
            return a[i].Text;
        }

        private static int Int(List<Arg> a, int i, int? fallback, int min, int max)
        {
            if (a.Count <= i)
                return fallback ?? throw new CommandException("Falta un argumento numérico.");
            if (!double.TryParse(a[i].Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) || d < min || d > max)
                throw new CommandException($"\"{Shorten(a[i].Text)}\" debe ser un número entre {min} y {max}.");
            return (int)d;
        }

        private int? OptWidth(List<Arg> a, int i) => a.Count > i ? Int(a, i, null, 8, 2000) : null;

        private static Positions Position(List<Arg> a, int i)
        {
            if (a.Count <= i) return Positions.NotPrint;
            string t = a[i].Text;
            if (Enum.TryParse<Positions>(t, true, out var p)) return p;
            if (t.Equals("AboveBarcode", StringComparison.OrdinalIgnoreCase)) return Positions.AbovBarcode;
            throw new CommandException($"Posición desconocida \"{Shorten(t)}\". Opciones: NotPrint, AboveBarcode, BelowBarcode, Both.");
        }

        private static string Shorten(string s) => s.Length <= 60 ? s : s[..60] + "…";
    }
}
