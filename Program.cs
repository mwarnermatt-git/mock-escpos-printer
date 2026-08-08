using System.Text;

namespace MockPrinter
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            AppDomain.CurrentDomain.UnhandledException += (_, e) => LogCrash(e.ExceptionObject);
            Application.ThreadException += (_, e) =>
            {
                LogCrash(e.Exception);
                MessageBox.Show($"Unexpected error: {e.Exception.Message}\n\nDetails were written to the crash log.",
                    "Mock Printer", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Application.Exit();
            };

            // IBM437 (the classic receipt code page) lives in the CodePages
            // provider on modern .NET and must be registered before first use.
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            ApplicationConfiguration.Initialize();
            Application.Run(new Form1());
        }

        private static void LogCrash(object? exception)
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MockPrinter");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "crash.log"),
                    $"[{DateTime.Now:O}]{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}");
            }
            catch (Exception)
            {
                // Nowhere left to report to.
            }
        }
    }
}
