using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Navigation;
using BackOffice.Core.Contracts.Services;

namespace BackOffice.ViewModels.Pages;

public partial class NavShellPageViewModel : ObservableRecipient, IDisposable
{
    private readonly ISessionService _sessionService;

    [ObservableProperty]
    private bool _isBackEnabled;

    [ObservableProperty]
    private object? _selected;

    [ObservableProperty]
    private bool _isPaneVisible;

    [ObservableProperty]
    private string _userDisplay = string.Empty;

    [ObservableProperty]
    private bool _canViewMaster;

    [ObservableProperty]
    private bool _canViewSales;

    [ObservableProperty]
    private bool _canViewPurchasing;

    [ObservableProperty]
    private bool _canViewInventory;

    [ObservableProperty]
    private bool _canViewFinance;

    [ObservableProperty]
    private bool _canViewReports;

    [ObservableProperty]
    private bool _canViewPdfReports;

    [ObservableProperty]
    private bool _canViewAdmin;

    public INavigationService NavigationService { get; }
    public INavigationViewService NavigationViewService { get; }

    public NavShellPageViewModel(
        INavigationService navigationService,
        INavigationViewService shellService,
        ISessionService sessionService)
    {
        NavigationService = navigationService;
        NavigationViewService = shellService;
        _sessionService = sessionService;

        NavigationService.Navigated += OnNavigated;
        _sessionService.SessionChanged += OnSessionChanged;
        SyncSessionState();
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        var dq = App.MainWindow?.DispatcherQueue;
        if (dq is not null && !dq.HasThreadAccess)
            dq.TryEnqueue(SyncSessionState);
        else
            SyncSessionState();
    }

    public void Dispose()
    {
        NavigationService.Navigated -= OnNavigated;
        _sessionService.SessionChanged -= OnSessionChanged;
        GC.SuppressFinalize(this);
    }

    private void SyncSessionState()
    {
        IsPaneVisible = _sessionService.IsAuthenticated;
        UserDisplay = _sessionService.CurrentUser is null
            ? string.Empty
            : $"{_sessionService.CurrentUser.NamaKaryawan} ({_sessionService.CurrentUser.UsrLevel})";

        CanViewMaster = _sessionService.HasAnyMenuAccess(
            "MN0066", "MN0067", "MN0068", "MN0069", "MN0070", "MN0071", "MN0072", "MN0073", "MN0074", "MN0075", "MN0076", "MN0077");
        CanViewSales = _sessionService.HasAnyMenuAccess("MN0052", "MN0095", "MN0054", "MN0013");
        CanViewPurchasing = _sessionService.HasAnyMenuAccess("MN0026", "MN0027", "MN0057", "MN0059", "MN0028", "MN0031", "MN0113");
        CanViewInventory = _sessionService.HasAnyMenuAccess("MN0128", "MN0047", "MN0042", "MN0043", "MN0048", "MN0049");
        CanViewFinance = _sessionService.HasAnyMenuAccess("MN0021", "MN0024", "MN0101");
        CanViewReports = _sessionService.HasAnyMenuAccess(
            "MN0126", "MN0139", "MN0086", "MN0085", "MN0090", "MN0091", "MN0089", "MN0123", "MN0124", "MN0121", "MN0120", "MN0122", "MN0125", "MN0129");
        CanViewPdfReports = CanViewReports || CanViewSales;
        CanViewAdmin = _sessionService.HasAnyMenuAccess("MN0146", "MN0147", "MN0150", "MN0149", "MN0148", "MN0009", "MN0071", "MN0072", "MN0073", "MN0074", "MN0075", "MN0076", "MN0077");
    }

    /// <summary>
    /// Menentukan halaman awal setelah autentikasi: Beranda Analitik jika punya hak laporan,
    /// atau fallback ke modul pertama yang diizinkan untuk user non-admin.
    /// </summary>
    public static string ResolveLandingPageViewModelName(ISessionService sessionService)
    {
        if (sessionService.HasAnyMenuAccess(
            "MN0126", "MN0139", "MN0086", "MN0085", "MN0090", "MN0091", "MN0089", "MN0123", "MN0124", "MN0121", "MN0120", "MN0122", "MN0125", "MN0129"))
            return typeof(ReportsPageViewModel).FullName!;
        if (sessionService.HasAnyMenuAccess(
            "MN0066", "MN0067", "MN0068", "MN0069", "MN0070", "MN0071", "MN0072", "MN0073", "MN0074", "MN0075", "MN0076", "MN0077"))
            return typeof(MasterPageViewModel).FullName!;
        if (sessionService.HasAnyMenuAccess("MN0052", "MN0095", "MN0054", "MN0013"))
            return typeof(SalesPageViewModel).FullName!;
        if (sessionService.HasAnyMenuAccess("MN0026", "MN0027", "MN0057", "MN0059", "MN0028", "MN0031", "MN0113"))
            return typeof(PurchasingPageViewModel).FullName!;
        if (sessionService.HasAnyMenuAccess("MN0128", "MN0047", "MN0042", "MN0043", "MN0048", "MN0049"))
            return typeof(InventoryPageViewModel).FullName!;
        if (sessionService.HasAnyMenuAccess("MN0021", "MN0024", "MN0101"))
            return typeof(FinancePageViewModel).FullName!;
        if (sessionService.HasAnyMenuAccess("MN0146", "MN0147", "MN0150", "MN0149", "MN0148", "MN0009"))
            return typeof(AdminPageViewModel).FullName!;
        return typeof(TanyaDataAiPageViewModel).FullName!;
    }

    [RelayCommand]
    private void Logout()
    {
        _sessionService.ClearSession();
        NavigationService.NavigateTo(typeof(LoginPageViewModel).FullName!, clearNavigation: true);
    }

    private void OnNavigated(object sender, NavigationEventArgs e)
    {
        IsBackEnabled = NavigationService.CanGoBack;
        var selectedItem = NavigationViewService.GetItem(e.SourcePageType);
        if (selectedItem != null)
        {
            Selected = selectedItem;
        }
    }
}
