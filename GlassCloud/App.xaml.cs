using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace GlassCloud;

public partial class App : Application
{
    private static readonly object CrashLogLock = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            LogCrash(args.ExceptionObject as Exception ?? new Exception("Erro não gerenciado desconhecido."));
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogCrash(args.Exception);
            args.SetObserved();
        };
        base.OnStartup(e);
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogCrash(e.Exception);
        e.Handled = true;
        MessageBox.Show(
            "O GlassCloud encontrou um erro inesperado. Os detalhes foram salvos em crash.log.",
            "GlassCloud", MessageBoxButton.OK, MessageBoxImage.Error);
        Current.Shutdown(-1);
    }

    private static void LogCrash(Exception exception)
    {
        try
        {
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GlassCloud");
            Directory.CreateDirectory(directory);
            lock (CrashLogLock)
            {
                File.AppendAllText(
                    Path.Combine(directory, "crash.log"),
                    $"[{DateTimeOffset.Now:O}]{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}");
            }
        }
        catch
        {
            // O erro original não deve ser substituído por uma falha ao gravar o log.
        }
    }
}
