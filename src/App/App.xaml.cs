using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Vetrino.App.Accessibility;
using Vetrino.App.Theming;
using Vetrino.Core;
using Vetrino.Core.Localization;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Logging;
using Vetrino.Core.Settings;

namespace Vetrino.App;

/// <summary>
/// Application entry point.
/// </summary>
public partial class App : Application
{
    // One window per Windows session: two windows could each run a change at the same time.
    private const string InstanceName = @"Local\Vetrino.Window";

    // "Restart as administrator" starts the new copy just before the old one closes.
    private static readonly TimeSpan InstanceWait = TimeSpan.FromSeconds(5);

    private Mutex? _instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => SaveError(args.ExceptionObject as Exception, "process");
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            SaveError(args.Exception, "task");
            args.SetObserved();
        };

        // Windows is shutting down or the user signs out: a tool that is still running is ended with Vetrino, not left alone.
        SessionEnding += (_, _) => RunningChange.StopAll();

        // The palette is chosen before the first window is created.
        ThemeManager.Initialize();
        LiveRegions.Register();
        Elevation.Current = LaunchOptions.Parse(e.Args);

        if (!TakeInstance())
        {
            MessageBox.Show(Text.Get(TextKeys.WindowAlreadyOpen), AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_instance is not null)
        {
            _instance.ReleaseMutex();
            _instance.Dispose();
            _instance = null;
        }

        base.OnExit(e);
    }

    private bool TakeInstance()
    {
        try
        {
            var instance = new Mutex(initiallyOwned: false, InstanceName);
            bool taken;
            try
            {
                taken = instance.WaitOne(InstanceWait);
            }
            catch (AbandonedMutexException)
            {
                // The other copy ended without releasing it: the name is free and now ours.
                taken = true;
            }

            if (!taken)
            {
                instance.Dispose();
                return false;
            }

            _instance = instance;
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            // A copy started as administrator holds the name and this one may not open it.
            return false;
        }
        catch (Exception ex) when (ex is WaitHandleCannotBeOpenedException or System.IO.IOException)
        {
            // The check itself failed; starting is better than refusing for a reason the user cannot fix.
            return true;
        }
    }

    // An error nobody handled in the window: it is saved and shown, and the window stays open so a change
    // that is running can finish and reach the log.
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        var file = SaveError(e.Exception, "window");
        var text = file is null
            ? Text.Format(TextKeys.WindowErrorNotSaved, e.Exception.Message)
            : Text.Format(TextKeys.WindowErrorSaved, e.Exception.Message, file);
        MessageBox.Show(text, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private static string? SaveError(Exception? error, string where) =>
        error is null
            ? null
            : CrashReport.Save(
                System.IO.Path.Combine(SafetyServices.DefaultDataDirectory, "Logs"),
                error,
                DateTimeOffset.Now,
                AppInfo.Version,
                where);
}
