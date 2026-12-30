using System.Diagnostics;
using CommunityToolkit.Mvvm.DependencyInjection;
#if !DISABLE_XAML_GENERATED_MAIN
using Microsoft.Extensions.Configuration;
#endif
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Serilog;

using BackOffice.Core.Contracts.Services;
using BackOffice.Core.Services;
using BackOffice.Infrastructure.Api;

namespace BackOffice;

public partial class App : Application
{
    private static readonly ILogger _log = Log.ForContext("SourceContext", nameof(App));

    #region Main Window

    public static MainWindow MainWindow { get; set; } = null!;

    public static LoginWindow? LoginWindow { get; set; }

    public static Microsoft.UI.Dispatching.DispatcherQueue UiDispatcher { get; private set; } = null!;

    private static LaunchActivatedEventArgs? _launchArgs;

#if !DISABLE_XAML_GENERATED_MAIN && SINGLE_INSTANCE
    private static bool IsExistWindow { get; set; } = false;
#endif

#if TRAY_ICON
    public static bool CanCloseWindow { get; set; } = false;
#endif

    #endregion

    #region Tray Icon

#if TRAY_ICON
    public static TrayMenuControl TrayIcon { get; set; } = null!;
#endif

    #endregion

    #region Splash Screen

    public static TaskCompletionSource? SplashScreenLoadingTCS { get; private set; }

    #endregion

    #region Constructor

    public App()
    {
#if !DISABLE_XAML_GENERATED_MAIN && SINGLE_INSTANCE
        // Check if app is already running
        if (SystemHelper.IsWindowExist(null, ConstantHelper.AppDisplayName, true))
        {
            IsExistWindow = true;
            Current.Exit();
            return;
        }
#endif

        // Initialize the component
        InitializeComponent();

        UiDispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

#if !DISABLE_XAML_GENERATED_MAIN
        // Initialize core helpers
        LocalSettingsHelper.Initialize();

        // Set up Logging
        Environment.SetEnvironmentVariable("LOGGING_ROOT", Path.Combine(LocalSettingsHelper.LogDirectory, InfoHelper.GetVersion().ToString()));
        var configuration = new ConfigurationBuilder()
            .AddJsonFile("appsettings.json")
            .Build();
        Log.Logger = new LoggerConfiguration()
            .ReadFrom.Configuration(configuration)
            .CreateLogger();
#endif

        // Build the host
        var host = Host
            .CreateDefaultBuilder()
            .UseContentRoot(AppContext.BaseDirectory)
            .ConfigureLogging(builder => builder
                .AddSerilog(dispose: true))
            .UseDefaultServiceProvider((context, options) =>
            {
                options.ValidateOnBuild = true;
            })
            .ConfigureServices((context, services) =>
            {
                #region Core Service

                // Default Activation Handler
                services.AddSingleton<ActivationHandler<LaunchActivatedEventArgs>, DefaultActivationHandler>();

                // Other Activation Handlers
                services.AddSingleton<IActivationHandler, AppNotificationActivationHandler>();

                // Windows Activation
                services.AddSingleton<IActivationService, ActivationService>();

                // Notifications
                services.AddSingleton<IAppNotificationService, AppNotificationService>();

                // File Storage
                services.AddSingleton<IFileService, FileService>();

                // Theme Management
                services.AddSingleton<IThemeSelectorService, ThemeSelectorService>();

                // Backdrop Management
                services.AddSingleton<IBackdropSelectorService, BackdropSelectorService>();

                // Dialog Managment
                services.AddSingleton<IDialogService, DialogService>();

                // File Picker Service
                services.AddSingleton<IFilePickerService, FilePickerService>();

                // Main window: Allow access to the main window
                // from anywhere in the application.
                services.AddTransient<Window>(_ => (Window?)MainWindow ?? LoginWindow!);

                // DispatcherQueue: Allow access to the DispatcherQueue for
                // the main window for general purpose UI thread access.
                services.AddSingleton(_ => UiDispatcher);

                #endregion

                #region Navigation Service

                // MainWindow Pages
                services.AddSingleton<IPageService, PageService>();

                // MainWindow Navigation View
                services.AddSingleton<INavigationViewService, NavigationViewService>();

                // MainWindow Navigation
                services.AddSingleton<INavigationService, NavigationService>();

                #endregion

                #region Settings Service

                // Local Stettings
                services.AddSingleton<LocalSettingsKeys>();

                // Local Storage
                services.AddSingleton<ILocalSettingsService, LocalSettingsService>();

                // Settings Management
                services.AddSingleton<IAppSettingsService, AppSettingsService>();

                #endregion

                #region API & Session Services

                services.AddHttpClient("KasirApi")
                    .ConfigurePrimaryHttpMessageHandler(() => new System.Net.Http.SocketsHttpHandler
                    {
                        AutomaticDecompression = System.Net.DecompressionMethods.All,
                        PooledConnectionLifetime = TimeSpan.FromMinutes(10)
                    });
                services.AddSingleton<IKasirApiClient>(sp =>
                {
                    var factory = sp.GetRequiredService<IHttpClientFactory>();
                    return new KasirApiClient(factory.CreateClient("KasirApi"));
                });
                services.AddSingleton<ISessionService, SessionService>();
                services.AddSingleton<BackOffice.Services.AiChatHistoryStore>();
                services.AddSingleton<BackOffice.Services.AiCopilotCoordinatorService>();
                services.AddTransient<BackOffice.ViewModels.Controls.AiCopilotDrawerViewModel>();
                services.AddSingleton<AppUpdateService>();
                services.AddSingleton<IPdfViewerService, PdfViewerService>();

                #endregion

                #region Views & ViewModels

                // Main Window Pages
                services.AddTransient<NavShellPageViewModel>();
                services.AddTransient<NavShellPage>();
                services.AddTransient<LoginPageViewModel>();
                services.AddTransient<LoginPage>();
                services.AddTransient<HomePageViewModel>();
                services.AddTransient<HomePage>();
                services.AddTransient<MasterPageViewModel>();
                services.AddTransient<MasterPage>();
                services.AddTransient<SalesPageViewModel>();
                services.AddTransient<SalesPage>();
                services.AddTransient<SalesReturnEntryPageViewModel>();
                services.AddTransient<SalesReturnEntryPage>();
                services.AddTransient<PurchasingPageViewModel>();
                services.AddTransient<PurchasingPage>();
                services.AddTransient<PurchaseEntryPageViewModel>();
                services.AddTransient<PurchaseEntryPage>();
                services.AddTransient<ConsignmentEntryPageViewModel>();
                services.AddTransient<ConsignmentEntryPage>();
                services.AddTransient<PurchaseReturnEntryPageViewModel>();
                services.AddTransient<PurchaseReturnEntryPage>();
                services.AddTransient<StockAdjustmentEntryPageViewModel>();
                services.AddTransient<StockAdjustmentEntryPage>();
                services.AddTransient<InventoryPageViewModel>();
                services.AddTransient<InventoryPage>();
                services.AddTransient<FinancePageViewModel>();
                services.AddTransient<FinancePage>();
                services.AddTransient<ReportsPageViewModel>();
                services.AddTransient<ReportsPage>();
                services.AddTransient<PdfReportsPageViewModel>();
                services.AddTransient<PdfReportsPage>();
                services.AddTransient<TanyaDataAiPageViewModel>();
                services.AddTransient<TanyaDataAiPage>();
                services.AddTransient<AdminPageViewModel>();
                services.AddTransient<AdminPage>();
                services.AddTransient<SettingsPageViewModel>();
                services.AddTransient<SettingsPage>();

                #endregion
            })
            .Build();
        Ioc.Default.ConfigureServices(host.Services);

        // Configure exception handlers
        UnhandledException += (sender, e) =>
        {
            var msg = ExceptionFormatter.FormatExcpetion(e.Exception);
            _log.Error(e.Exception, $"UI UnhandledException: {msg}");
            e.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
            HandleAppUnhandledException(e.ExceptionObject as Exception, false);
        TaskScheduler.UnobservedTaskException += (sender, e) =>
        {
            var msg = ExceptionFormatter.FormatExcpetion(e.Exception);
            _log.Error(e.Exception, $"UnobservedTaskException: {msg}");
            e.SetObserved();
        };

        // Initialize core services
        Ioc.Default.GetRequiredService<IAppSettingsService>().Initialize();
        Ioc.Default.GetRequiredService<IAppNotificationService>().Initialize();

        // Initialize core helpers after services
        AppLanguageHelper.Initialize();

        _log.Information($"App initialized. Language: {AppLanguageHelper.PreferredLanguage}.");
    }

    #endregion

    #region App Lifecycle

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        base.OnLaunched(args);

#if !DISABLE_XAML_GENERATED_MAIN && SINGLE_INSTANCE
        if (IsExistWindow)
        {
            return;
        }
#endif

        // Ensure the current window is active
        if (LoginWindow != null || MainWindow != null)
        {
            return;
        }

        _launchArgs = args;

        _ = ActivateAsync();

        async Task ActivateAsync()
        {
            Ioc.Default.GetRequiredService<ISessionService>().Initialize();
            _log.Information($"App launched. Launch args type: {args.GetType().Name}.");

            Ioc.Default.GetRequiredService<AppUpdateService>().StartBackgroundLoop();

            // Check startup
            _ = StartupHelper.CheckStartup();

            await OpenLoginWindowAsync();
        }
    }

    public static async Task OpenLoginWindowAsync()
    {
        if (LoginWindow is not null)
        {
            LoginWindow.AppWindow.MoveInZOrderAtTop();
            LoginWindow.Activate();
            return;
        }

        var loginWin = new LoginWindow();
        LoginWindow = loginWin;

        await Ioc.Default.GetRequiredService<IThemeSelectorService>().SetRequestedThemeAsync(loginWin);
        loginWin.ConfigureAndCenter();
        loginWin.Activate();
    }

    public static async Task CompleteLoginAsync()
    {
        if (MainWindow is null)
        {
            MainWindow = new MainWindow();
        }

        await Ioc.Default.GetRequiredService<IActivationService>()
            .ActivateMainWindowAsync(_launchArgs ?? (object)string.Empty);

        if (LoginWindow is { } lw)
        {
            lw.SuppressExitOnClose = true;
            LoginWindow = null;
            lw.Close();
        }
    }

    public static async Task ReturnToLoginWindowAsync()
    {
        await OpenLoginWindowAsync();

        if (MainWindow is { } mw)
        {
            mw.SuppressExitOnClose = true;
            MainWindow = null!;
            mw.Close();
        }
    }

    private static void HandleAppUnhandledException(Exception? ex, bool showToastNotification)
    {
        var exceptionString = ExceptionFormatter.FormatExcpetion(ex);

        if (Debugger.IsAttached)
            Debugger.Break();

        // Log the error
        _log.Fatal(ex, $"An unhandled error occurred : {exceptionString}");

        // Close the log
        Log.CloseAndFlush();

        // Try to show a notification
        if (showToastNotification)
        {
            Ioc.Default.GetRequiredService<IAppNotificationService>().TryShow(
                string.Format("AppNotificationUnhandledExceptionPayload".GetLocalizedString(),
                $"{ex?.ToString()}{Environment.NewLine}"));
        }

        Environment.FailFast(exceptionString, ex);
    }

#if DISABLE_XAML_GENERATED_MAIN
    public async Task OnActivatedAsync(AppActivationArguments activatedEventArgs)
    {
        _log.Information($"App is activated. Activation type: {activatedEventArgs.Data.GetType().Name}");

        if (MainWindow is not null)
        {
            await MainWindow.EnqueueOrInvokeAsync(async (_) => await Ioc.Default.GetRequiredService<IActivationService>().ActivateMainWindowAsync(activatedEventArgs));
        }
        else if (LoginWindow is not null)
        {
            UiDispatcher.TryEnqueue(() =>
            {
                if (LoginWindow is { } lw)
                {
                    lw.AppWindow.MoveInZOrderAtTop();
                    lw.Activate();
                }
            });
        }
    }
#endif

    public static async new void Exit()
    {
        _log.Information("Exiting current application");
        try
        {
            Ioc.Default.GetService<AppUpdateService>()?.StopBackgroundLoop();

            // Unregister app notification service
            Ioc.Default.GetRequiredService<IAppNotificationService>().Unregister();

            // Close all windows
            await WindowsExtensions.CloseAllWindowsAsync();
        }
        catch (Exception ex)
        {
            _log.Error(ex, "Error during App.Exit cleanup");
        }
        finally
        {
            Current.Exit();
        }
    }

    public static void RestartApplication(string? param = null, bool admin = false)
    {
        _log.Information("Restarting current application with args: {param}, admin: {admin}", param, admin);

        // Get the path to the executable
        var exePath = Process.GetCurrentProcess().MainModule?.FileName;

        if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
        {
            // Start a new instance of the application
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = exePath,
                    UseShellExecute = true,
                    WorkingDirectory = Environment.CurrentDirectory,
                    Arguments = param,
                    Verb = admin ? "runas" : string.Empty
                });
            }
            catch (Exception)
            {
                // Ignore any exceptions that occur while starting the new process
            }

            // Close the log
            Log.CloseAndFlush();

            // Kill the current process
            Process.GetCurrentProcess().Kill();
        }
    }

    #endregion
}
