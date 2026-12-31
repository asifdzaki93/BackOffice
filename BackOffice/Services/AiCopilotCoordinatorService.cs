using System.ComponentModel;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Navigation;
using BackOffice.Contracts.Services;
using BackOffice.Contracts.ViewModels;
using BackOffice.Core.Contracts.Services;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;
using BackOffice.Views.Pages;

namespace BackOffice.Services;

/// <summary>
/// Koordinator tunggal untuk Outlook-style Copilot Side Drawer:
/// - Mengelola state buka/tutup drawer & Context Chip real-time mengikuti halaman/tab/PDF aktif.
/// - Otomatis menutup drawer saat masuk ke halaman penuh Asisten AI (TanyaDataAiPage).
/// - Menyinkronkan perubahan riwayat chat antara drawer dan halaman utama Asisten AI.
/// - Menyediakan deep-link router (NavigateToActionLink) dari Action Chips kartu jawaban AI.
/// </summary>
public sealed partial class AiCopilotCoordinatorService : ObservableObject
{
    private static readonly Regex DocRefRegex = new(@"\b(TS|TR|PO|PR|RB|KN|KR|SO|SK|ST)(?=[A-Z0-9\-]*\d)[A-Z0-9\-]{4,}\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly IPdfViewerService _pdfViewerService;
    private INavigationService? _navigationService;
    private INotifyPropertyChanged? _activeVmNotifier;
    private DispatcherQueueTimer? _debounceTimer;
    private DispatcherQueue? _dispatcher;

    [ObservableProperty]
    private bool _isDrawerOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveContext))]
    [NotifyPropertyChangedFor(nameof(ActiveChipLabel))]
    private AiPageContextSnapshot? _activePageContext;

    [ObservableProperty]
    private bool _usePageContext = true;

    [ObservableProperty]
    private bool _isOnMainAiPage;

    public bool HasActiveContext => ActivePageContext is not null;
    public string ActiveChipLabel => ActivePageContext?.ChipLabel ?? "Halaman aktif";

    public event EventHandler? SessionsChanged;

    public AiCopilotCoordinatorService(IPdfViewerService pdfViewerService)
    {
        _pdfViewerService = pdfViewerService;
        _pdfViewerService.StateChanged += OnPdfViewerStateChanged;
        _pdfViewerService.PropertyChanged += OnPdfViewerPropertyChanged;
    }

    public void NotifySessionsChanged() =>
        SessionsChanged?.Invoke(this, EventArgs.Empty);

    public void AttachNavigation(INavigationService navigationService)
    {
        if (_navigationService is not null)
            _navigationService.Navigated -= OnNavigated;

        _navigationService = navigationService;
        _navigationService.Navigated += OnNavigated;
        _dispatcher = App.MainWindow?.DispatcherQueue;

        HandleCurrentPage(navigationService.Frame?.Content?.GetType());
    }

    public void DetachNavigation()
    {
        if (_navigationService is not null)
        {
            _navigationService.Navigated -= OnNavigated;
            _navigationService = null;
        }
        UnsubscribeActiveVm();
        _debounceTimer?.Stop();
    }

    public void ToggleDrawer()
    {
        if (IsOnMainAiPage) return;
        IsDrawerOpen = !IsDrawerOpen;
        if (IsDrawerOpen)
            RefreshActivePageContext();
    }

    public void OpenDrawer()
    {
        if (IsOnMainAiPage) return;
        RefreshActivePageContext();
        IsDrawerOpen = true;
    }

    public void CloseDrawer() => IsDrawerOpen = false;

    public void ExpandToFullPage(string? sessionId)
    {
        IsDrawerOpen = false;
        _navigationService?.NavigateTo(
            typeof(TanyaDataAiPageViewModel).FullName!,
            new TanyaDataAiNavArgs(OpenSessionId: sessionId));
    }

    public void NavigateToActionLink(AnalystActionLinkDto action)
    {
        if (action is null || string.IsNullOrWhiteSpace(action.TargetRoute) || _navigationService is null)
            return;

        if (_pdfViewerService.IsOverlayOpen)
            _pdfViewerService.Minimize();

        var route = action.TargetRoute.Trim().ToLowerInvariant();
        var sub = action.SubTarget?.Trim().ToLowerInvariant();

        switch (route)
        {
            case "reports":
                _navigationService.NavigateTo(typeof(ReportsPageViewModel).FullName!);
                break;

            case "master":
                _navigationService.NavigateTo(typeof(MasterPageViewModel).FullName!);
                if (_navigationService.Frame?.GetPageViewModel() is MasterPageViewModel mVm && !string.IsNullOrEmpty(sub))
                {
                    mVm.SelectedTabIndex = sub switch
                    {
                        "items" or "barang" => 0,
                        "suppliers" or "pemasok" => 1,
                        "customers" or "pelanggan" or "member" => 2,
                        "employees" or "karyawan" => 3,
                        _ => mVm.SelectedTabIndex
                    };
                }
                break;

            case "sales":
                _navigationService.NavigateTo(typeof(SalesPageViewModel).FullName!);
                if (_navigationService.Frame?.GetPageViewModel() is SalesPageViewModel sVm && !string.IsNullOrEmpty(sub))
                {
                    sVm.SelectedTabIndex = sub switch
                    {
                        "history" or "riwayat" => 0,
                        "returns" or "retur" => 1,
                        "receivables" or "piutang" => 2,
                        _ => sVm.SelectedTabIndex
                    };
                }
                break;

            case "purchasing":
                _navigationService.NavigateTo(typeof(PurchasingPageViewModel).FullName!);
                if (_navigationService.Frame?.GetPageViewModel() is PurchasingPageViewModel pVm && !string.IsNullOrEmpty(sub))
                {
                    pVm.SelectedTabIndex = sub switch
                    {
                        "receipts" or "po" or "orders" => 0,
                        "payables" or "hutang" => 1,
                        "returns" or "retur" => 2,
                        "consignments" or "konsinyasi" => 4,
                        _ => pVm.SelectedTabIndex
                    };
                }
                break;

            case "inventory":
                _navigationService.NavigateTo(typeof(InventoryPageViewModel).FullName!);
                if (_navigationService.Frame?.GetPageViewModel() is InventoryPageViewModel iVm && !string.IsNullOrEmpty(sub))
                {
                    iVm.SelectedTabIndex = sub switch
                    {
                        "stock" or "stok" => 0,
                        "card" or "kartu" => 1,
                        "mutation" or "mutasi" => 2,
                        "promo" => 3,
                        "voucher" => 4,
                        _ => iVm.SelectedTabIndex
                    };
                }
                break;

            case "finance":
                _navigationService.NavigateTo(typeof(FinancePageViewModel).FullName!);
                if (_navigationService.Frame?.GetPageViewModel() is FinancePageViewModel fVm && !string.IsNullOrEmpty(sub))
                {
                    fVm.SelectedTabIndex = sub switch
                    {
                        "cash" or "petty" or "buku-kas" => 0,
                        "shift" or "setoran" or "deposit" => 1,
                        "payables" or "payable" or "hutang" or "ap" => 2,
                        "receivables" or "receivable" or "piutang" or "ar" => 3,
                        "giro" or "bilyet-giro" => 4,
                        "mutation" or "mutasi" => 0,
                        _ => fVm.SelectedTabIndex
                    };
                }
                break;

            case "pdf-reports":
                if (!string.IsNullOrWhiteSpace(sub))
                {
                    var req = new PdfReportNavigationRequest(
                        ReportKey: sub,
                        PeriodKey: "7d",
                        FromDate: DateTimeOffset.Now.AddDays(-6),
                        ToDate: DateTimeOffset.Now,
                        DivisionKey: "",
                        GroupKey: "",
                        DeadStockDaysKey: "30",
                        SearchQuery: "",
                        IncludeZeroSales: false);
                    _navigationService.NavigateTo(typeof(PdfReportsPageViewModel).FullName!, req);
                }
                else
                {
                    _navigationService.NavigateTo(typeof(PdfReportsPageViewModel).FullName!);
                }
                break;

            case "utility":
            case "admin":
                _navigationService.NavigateTo(typeof(AdminPageViewModel).FullName!);
                if (_navigationService.Frame?.GetPageViewModel() is AdminPageViewModel aVm && !string.IsNullOrEmpty(sub))
                {
                    aVm.SelectedTabIndex = sub switch
                    {
                        "users" or "user" => 0,
                        "settings" or "store" or "toko" or "logo" => 1,
                        "logs" or "log" => 2,
                        "maintenance" or "backup" => 3,
                        "excel" => 4,
                        "references" or "referensi" => 5,
                        _ => aVm.SelectedTabIndex
                    };
                }
                break;

            case "settings":
                _navigationService.NavigateTo(typeof(SettingsPageViewModel).FullName!);
                break;

            case "purchase-entry":
                _navigationService.NavigateTo(typeof(PurchaseEntryPageViewModel).FullName!);
                break;

            case "consignment-entry":
                _navigationService.NavigateTo(typeof(ConsignmentEntryPageViewModel).FullName!);
                break;

            case "stock-opname":
                _navigationService.NavigateTo(typeof(StockAdjustmentEntryPageViewModel).FullName!);
                break;

            case "sales-return":
                _navigationService.NavigateTo(typeof(SalesReturnEntryPageViewModel).FullName!);
                break;

            case "purchase-return":
                _navigationService.NavigateTo(typeof(PurchaseReturnEntryPageViewModel).FullName!);
                break;
        }

        // Layar lebar (Inline mode >= 1280px): biarkan drawer terbuka agar pengguna bisa sambil praktik.
        // Layar sempit (Overlay mode < 1280px): tutup drawer supaya halaman tujuan langsung terlihat penuh.
        var winWidth = App.MainWindow?.Bounds.Width ?? 1280;
        if (winWidth < 1280)
            IsDrawerOpen = false;
    }

    public void RefreshActivePageContext()
    {
        // Prioritas 1: Penampil PDF Multi-Tab sedang terbuka di layar
        if (_pdfViewerService.IsOverlayOpen && _pdfViewerService.ActiveTab is { } pdfTab)
        {
            IsOnMainAiPage = false;
            ActivePageContext = BuildActivePdfTabContext(pdfTab);
            return;
        }

        var frame = _navigationService?.Frame;
        if (frame?.Content is TanyaDataAiPage)
        {
            IsOnMainAiPage = true;
            ActivePageContext = null;
            return;
        }

        IsOnMainAiPage = false;
        var vm = frame?.GetPageViewModel();
        if (vm is IAiPageContextProvider provider)
        {
            try
            {
                ActivePageContext = provider.BuildAiPageContext();
                return;
            }
            catch (Exception ex)
            {
                Serilog.Log.Debug(ex, "BuildAiPageContext failed for {VmType}", vm.GetType().Name);
            }
        }

        var friendlyTitle = ResolveFriendlyPageTitle(frame?.Content?.GetType()?.Name ?? "");
        ActivePageContext = new AiPageContextSnapshot(
            Context: new AnalystPageContextDto
            {
                PageKey = frame?.Content?.GetType()?.Name ?? "app",
                PageTitle = friendlyTitle
            },
            ChipLabel: friendlyTitle,
            SuggestedPrompts:
            [
                "Cek barang yang stoknya menipis dan saran belanja PO",
                "Bagaimana omzet dan keuntungan toko hari ini?",
                "Cek piutang pelanggan dan hutang pemasok jatuh tempo"
            ]);
    }

    private static AiPageContextSnapshot BuildActivePdfTabContext(PdfViewerTabItem tab)
    {
        var searchBlob = $"{tab.DedupeKey} {tab.Title} {tab.FileName}";
        var match = DocRefRegex.Match(searchBlob);
        var docRef = match.Success ? match.Value.ToUpperInvariant() : null;

        var lower = searchBlob.ToLowerInvariant();
        string docType = lower.Contains("surat") || lower.Contains("delivery") ? "delivery-note"
            : lower.Contains("struk") || lower.Contains("receipt") ? "receipt"
            : lower.Contains("faktur") || lower.Contains("invoice") ? "invoice"
            : lower.Contains("retur jual") || lower.Contains("sale-return") || (docRef?.StartsWith("TR") == true) ? "sale-return"
            : lower.Contains("retur beli") || lower.Contains("purchase-return") || (docRef?.StartsWith("PR") == true) || (docRef?.StartsWith("RB") == true) ? "purchase-return"
            : lower.Contains("konsinyasi") || (docRef?.StartsWith("KN") == true) || (docRef?.StartsWith("KR") == true) ? "consignment"
            : lower.Contains("pembelian") || lower.Contains("order") || (docRef?.StartsWith("PO") == true) ? "purchase"
            : lower.Contains("barcode") || lower.Contains("label") ? "barcode"
            : "pdf-doc";

        return new AiPageContextSnapshot(
            Context: new AnalystPageContextDto
            {
                PageKey = "pdf-viewer",
                PageTitle = "Penampil PDF Multi-Tab",
                ActiveTab = tab.Title,
                DocumentType = docType,
                DocumentRef = docRef,
                ActiveFilters = $"File: {tab.FileName} · Profil: {tab.BadgeText}"
            },
            ChipLabel: $"PDF · {tab.Title}",
            SuggestedPrompts:
            [
                "Jelaskan isi dokumen PDF ini",
                "Cek rincian barang & total pada dokumen ini",
                "Bagaimana cara mencetak atau menyimpan PDF ini?"
            ]);
    }

    private void OnPdfViewerStateChanged(object? sender, EventArgs e) =>
        EnqueueRefresh();

    private void OnPdfViewerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(IPdfViewerService.ActiveTab) or nameof(IPdfViewerService.IsMinimized))
            EnqueueRefresh();
    }

    private void EnqueueRefresh()
    {
        if (_dispatcher is null)
            RefreshActivePageContext();
        else
            _dispatcher.TryEnqueue(RefreshActivePageContext);
    }

    private void OnNavigated(object sender, NavigationEventArgs e)
    {
        HandleCurrentPage(e.SourcePageType);
    }

    private void HandleCurrentPage(Type? pageType)
    {
        UnsubscribeActiveVm();
        _debounceTimer?.Stop();

        if (pageType == typeof(TanyaDataAiPage))
        {
            IsOnMainAiPage = true;
            IsDrawerOpen = false;
            ActivePageContext = null;
            return;
        }

        IsOnMainAiPage = false;
        UsePageContext = true;

        var vm = _navigationService?.Frame?.GetPageViewModel();
        if (vm is INotifyPropertyChanged npc)
        {
            _activeVmNotifier = npc;
            _activeVmNotifier.PropertyChanged += OnActiveVmPropertyChanged;
        }

        RefreshActivePageContext();
    }

    private void OnActiveVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is "IsBusy" or "ProgressLabel" or "ErrorMessage" or "StatusMessage" or "IsSidebarOpen")
            return;

        if (_dispatcher is null)
        {
            RefreshActivePageContext();
            return;
        }

        _dispatcher.TryEnqueue(() =>
        {
            if (_debounceTimer is null)
            {
                _debounceTimer = _dispatcher.CreateTimer();
                _debounceTimer.Interval = TimeSpan.FromMilliseconds(160);
                _debounceTimer.IsRepeating = false;
                _debounceTimer.Tick += (_, _) => RefreshActivePageContext();
            }
            _debounceTimer.Stop();
            _debounceTimer.Start();
        });
    }

    private void UnsubscribeActiveVm()
    {
        if (_activeVmNotifier is not null)
        {
            _activeVmNotifier.PropertyChanged -= OnActiveVmPropertyChanged;
            _activeVmNotifier = null;
        }
    }

    private static string ResolveFriendlyPageTitle(string pageName) => pageName switch
    {
        nameof(ReportsPage) => "Beranda Analitik",
        nameof(HomePage) => "Ringkasan Hari Ini",
        nameof(MasterPage) => "Master Data",
        nameof(SalesPage) => "Penjualan & Piutang",
        nameof(PurchasingPage) => "Pembelian & GRN",
        nameof(PurchaseEntryPage) => "Input Pembelian",
        nameof(ConsignmentEntryPage) => "Input Konsinyasi",
        nameof(PurchaseReturnEntryPage) => "Retur Pembelian",
        nameof(SalesReturnEntryPage) => "Retur Penjualan",
        nameof(StockAdjustmentEntryPage) => "Stok Opname",
        nameof(InventoryPage) => "Inventori",
        nameof(FinancePage) => "Keuangan",
        nameof(PdfReportsPage) => "Laporan PDF",
        nameof(AdminPage) => "Utility & Pengaturan Toko",
        nameof(SettingsPage) => "Pengaturan",
        _ => "BackOffice"
    };
}
