using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace GlassCloud;

public partial class App : Application
{
    private static readonly object CrashLogLock = new();
    private EventWaitHandle? _activateWindow;
    private RegisteredWaitHandle? _activationListener;

    protected override void OnStartup(StartupEventArgs e)
    {
        // O evento é criado atomicamente e guarda o sinal mesmo durante a primeira abertura.
        var activation = new EventWaitHandle(false, EventResetMode.AutoReset,
            @"Local\GlassCloud.Activate.2BF40874-DB44-465D-929A-25361DC50CF7", out var first);
        if (!first)
        {
            activation.Set();
            activation.Dispose();
            Shutdown();
            return;
        }
        _activateWindow = activation;

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            LogCrash(args.ExceptionObject as Exception ?? new Exception("Erro não gerenciado desconhecido."));
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogCrash(args.Exception);
            args.SetObserved();
        };
        base.OnStartup(e);
        MainWindow = new MainWindow();
        MainWindow.Show();
        _activationListener = ThreadPool.RegisterWaitForSingleObject(activation,
            (_, _) => Dispatcher.InvokeAsync(ActivatePlayer), null, Timeout.Infinite, false);
    }

    private void ActivatePlayer()
    {
        if (MainWindow is not { IsVisible: true } window) return;
        if (window.WindowState == WindowState.Minimized)
            SystemCommands.RestoreWindow(window);
        var dialog = window.OwnedWindows.OfType<Window>().LastOrDefault(w => w.IsVisible);
        (dialog ?? window).Activate();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _activationListener?.Unregister(null);
        _activateWindow?.Dispose();
        base.OnExit(e);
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
