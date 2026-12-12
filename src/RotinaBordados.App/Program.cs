using System.Windows.Forms;
using RotinaBordados.App.MVP;
using RotinaBordados.App.UI;
using RotinaBordados.Data;

namespace RotinaBordados.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

        Application.ThreadException += (_, ex) => LogAndShowCrash(ex.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, ex) =>
        {
            if (ex.ExceptionObject is Exception e) LogAndShowCrash(e);
        };

        try
        {
            // Backend Composition Root: SQLite + Repository + MVP View + Presenter
            var dbContext = new SqliteDatabaseContext();
            dbContext.InitializeSchemaAndSeed();
            IRotinaRepository repository = new SqliteRotinaRepository(dbContext);

            using var mainForm = new MainStudioForm(dbContext.DatabasePath);
            var presenter = new StudioPresenter(mainForm, repository);

            // Support opening .rbd / .dst / .pes / .exp / .u01 / .u03 / .emb via Windows Explorer
            if (args.Length > 0 && File.Exists(args[0]))
            {
                mainForm.Shown += (_, _) => presenter.OpenFile(args[0]);
            }

            Application.Run(mainForm);
        }
        catch (Exception ex)
        {
            LogAndShowCrash(ex);
        }
    }

    private static void LogAndShowCrash(Exception ex)
    {
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RotinaBordados");
            Directory.CreateDirectory(dir);
            string logPath = Path.Combine(dir, "crash.log");
            File.AppendAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\r\n\r\n");
        }
        catch { /* ignore logging failure */ }

        MessageBox.Show(
            $"Ocorreu um erro inesperado:\n{ex.Message}\n\nDetalhes guardados em %LocalAppData%\\RotinaBordados\\crash.log",
            "RotinaBordados Studio Pro",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }
}
