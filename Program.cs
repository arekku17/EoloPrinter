using System.Text;

namespace EoloPrinter
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            // Necesario para las páginas de códigos (IBM860, etc.) que usa la librería ESC/POS.
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
    }
}
