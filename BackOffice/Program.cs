using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Serilog;
using Velopack;
using Windows.Win32;
using Windows.Win32.Security;
using Windows.Win32.System.Com;

namespace BackOffice;

#if DISABLE_XAML_GENERATED_MAIN

/// <summary>
/// Represents the base entry point of the app.
/// </summary>
/// <remarks>
/// Gets called at the first time when the app launched or activated.
/// </remarks>
public class Program
{
#if DEBUG
    private const string AppInstanceKey = $"{Constants.AppId}-DEBUG";
    private const string MutexName = $@"Local\{Constants.AppId}-SingleInstance-DEBUG";
#else
    private const string AppInstanceKey = $"{Constants.AppId}-RELEASE";
    private const string MutexName = $@"Local\{Constants.AppId}-SingleInstance-RELEASE";
#endif

    private static readonly ILogger _log = Log.ForContext("SourceContext", nameof(Program));
    private static Mutex? _fallbackMutex;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxW")]
    private static extern int NativeMessageBox(IntPtr hWnd, string lpText, string lpCaption, uint uType);

    /// <summary>
    /// Initializes the process; the entry point of the process.
    /// </summary>
    /// <remarks>
    /// <see cref="Main"/> cannot be declared to be async because this prevents Narrator from reading XAML elements in a WinUI app.
    /// </remarks>
    [STAThread]
    private static void Main(string[] args)
    {
        // Velopack install/update/uninstall hook (must run first)
        VelopackApp.Build().Run();

        AppDomain.CurrentDomain.UnhandledException += OnBootstrapUnhandledException;

        try
        {
            // Initialize core helpers
            LocalSettingsHelper.Initialize();

            // Set up Logging (gunakan BaseDirectory agar aman dari shortcut/working directory apa pun)
            Environment.SetEnvironmentVariable("LOGGING_ROOT", Path.Combine(LocalSettingsHelper.LogDirectory, InfoHelper.GetVersion().ToString()));
            var configuration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
                .Build();
            Log.Logger = new LoggerConfiguration()
                .ReadFrom.Configuration(configuration)
                .CreateLogger();

            _log.Information("Program launched with args: {Args} (BaseDir={BaseDir}, Cwd={Cwd})",
                string.Join(' ', args), AppContext.BaseDirectory, Environment.CurrentDirectory);

            WinRT.ComWrappersSupport.InitializeComWrappers();

            if (!AcquireSingleInstanceOrRedirect())
            {
                Environment.Exit(0);
                return;
            }

            Application.Start((p) =>
            {
                var dispatcherQueue = DispatcherQueue.GetForCurrentThread();
                var context = new DispatcherQueueSynchronizationContext(dispatcherQueue);
                SynchronizationContext.SetSynchronizationContext(context);
                _ = new App();
            });

            _log.Information("Program terminated");
        }
        catch (Exception ex)
        {
            ReportFatalStartupError("Main", ex);
        }
        finally
        {
            ReleaseFallbackMutex();
            Log.CloseAndFlush();
        }
    }

    private static bool AcquireSingleInstanceOrRedirect()
    {
        try
        {
            var instance = AppInstance.FindOrRegisterForKey(AppInstanceKey);
            if (instance.IsCurrent)
            {
                instance.Activated += OnActivated;
                return true;
            }
#if SINGLE_INSTANCE
            RedirectActivationTo(instance, AppInstance.GetCurrent().GetActivatedEventArgs());
            return false;
#else
            return true;
#endif
        }
        catch (Exception ex)
        {
            // Fallback Mutex klasik jika AppInstance gagal di lingkungan unpackaged tertentu
            _log.Warning(ex, "AppInstance.FindOrRegisterForKey gagal; menggunakan Mutex fallback.");
            _fallbackMutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
            if (!createdNew)
            {
                _fallbackMutex.Dispose();
                _fallbackMutex = null;
#if SINGLE_INSTANCE
                return false;
#endif
            }
            return true;
        }
    }

    private static void ReleaseFallbackMutex()
    {
        try
        {
            _fallbackMutex?.ReleaseMutex();
            _fallbackMutex?.Dispose();
            _fallbackMutex = null;
        }
        catch
        {
            // Abaikan saat shutdown
        }
    }

    private static void OnBootstrapUnhandledException(object sender, System.UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            ReportFatalStartupError("AppDomain.UnhandledException", ex);
        }
    }

    private static void ReportFatalStartupError(string stage, Exception ex)
    {
        string logPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Constants.AppId,
            "startup_crash.log");

        try
        {
            var sb = new StringBuilder();
            sb.AppendLine($"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz}] FATAL STARTUP ({stage})");
            sb.AppendLine($"Version: {InfoHelper.GetVersion()}");
            sb.AppendLine($"OS: {Environment.OSVersion}");
            sb.AppendLine($"BaseDir: {AppContext.BaseDirectory}");
            sb.AppendLine($"WorkingDir: {Environment.CurrentDirectory}");
            sb.AppendLine(ex.ToString());
            sb.AppendLine(new string('-', 80));

            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.AppendAllText(logPath, sb.ToString(), Encoding.UTF8);
        }
        catch
        {
            logPath = Path.Combine(AppContext.BaseDirectory, "startup_crash.log");
            try { File.AppendAllText(logPath, $"{DateTimeOffset.Now}: {ex}{Environment.NewLine}", Encoding.UTF8); } catch { }
        }

        try { _log.Fatal(ex, "Fatal error on startup stage {Stage}", stage); } catch { }

        try
        {
            if (!Debugger.IsAttached)
            {
                const uint MB_OK = 0x00000000;
                const uint MB_ICONERROR = 0x00000010;
                NativeMessageBox(
                    IntPtr.Zero,
                    $"SIMPOS BackOffice gagal dijalankan ({ex.GetType().Name}).\n\n" +
                    $"Detail: {ex.Message}\n\n" +
                    $"Pastikan Microsoft Visual C++ 2015–2022 Redistributable (x64) terpasang.\n" +
                    $"Log error disimpan di:\n{logPath}",
                    "SIMPOS BackOffice — Gagal Membuka Aplikasi",
                    MB_OK | MB_ICONERROR);
            }
        }
        catch
        {
            // Jangan lempar exception dari crash reporter
        }
    }

    /// <summary>
    /// Gets invoked when the application is activated.
    /// </summary>
    private static async void OnActivated(object? sender, AppActivationArguments args)
    {
        try
        {
            if (Application.Current is App currentApp)
            {
                await currentApp.OnActivatedAsync(args);
            }
        }
        catch (Exception ex)
        {
            _log.Error(ex, "Unhandled exception inside Program.OnActivated");
        }
    }

#if SINGLE_INSTANCE
    /// <summary>
    /// Redirects the activation to the main process.
    /// </summary>
    /// <remarks>
    /// Redirects on another thread and uses a non-blocking wait method to wait for the redirection to complete.
    /// </remarks>
    public static void RedirectActivationTo(AppInstance keyInstance, AppActivationArguments args)
    {
        // Create an event for activation synchronization
        var eventHandle = PInvoke.CreateEvent((SECURITY_ATTRIBUTES?)null, true, false, null!);

        // Redirect activation asynchronously
        Task.Run(() =>
        {
            keyInstance.RedirectActivationToAsync(args).AsTask().Wait();
            PInvoke.SetEvent(eventHandle);
        });

        // Wait for the activation redirection to complete
        _ = PInvoke.CoWaitForMultipleObjects(
            (uint)CWMO_FLAGS.CWMO_DEFAULT,
            PInvoke.INFINITE,
            [new(eventHandle.DangerousGetHandle())],
            out var handleIndex);
    }
#endif

}

#endif
