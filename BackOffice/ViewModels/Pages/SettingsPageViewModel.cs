using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.Infrastructure.Models;

namespace BackOffice.ViewModels.Pages;

public partial class SettingsPageViewModel : ObservableRecipient, INavigationAware, IDisposable
{
    #region View Properties

    public ObservableCollection<AppLanguageItem> AppLanguages = AppLanguageHelper.SupportedLanguages;

    public Visibility NonlogonTaskCardVisibility = RuntimeHelper.IsMSIX ? Visibility.Visible : Visibility.Collapsed;
    public Visibility LogonTaskExpanderVisibility = RuntimeHelper.IsMSIX ? Visibility.Collapsed : Visibility.Visible;

    [ObservableProperty]
    private int _languageIndex;

    [ObservableProperty]
    private bool _showRestartTip;

    [ObservableProperty]
    private bool _runStartup;

    [ObservableProperty]
    private bool _logonTask;

    [ObservableProperty]
    private int _themeIndex;

    [ObservableProperty]
    private int _backdropTypeIndex;

    [ObservableProperty]
    private string _appDisplayName = ConstantHelper.AppDisplayName;

    [ObservableProperty]
    private string _version = $"v{InfoHelper.GetVersion()}";

    [ObservableProperty]
    private string _copyRight = $"{InfoHelper.GetCopyright()}";

    // Printer & Label Retail Settings
    public ObservableCollection<FilterOption> InstalledPrinters { get; } = [];
    public IReadOnlyList<LabelPresetOption> LabelPresets { get; } = BarcodePrinterSettings.AllPresets;
    public IReadOnlyList<string> CodeSourceOptions { get; } = ["barcode", "plu"];
    public IReadOnlyList<string> PointOperatorOptions { get; } = [">=", ">", "="];
    public IReadOnlyList<FilterOption> PriceTagTemplateOptions { get; } =
    [
        new("pricetag_normal", "Normal Lengkap (Multi-Satuan + Grosir)"),
        new("pricetag_compact", "Normal Ringkas (Rak Kecil)"),
        new("pricetag_promo", "Promosi (Harga Coret + Min/Max)")
    ];
    public IReadOnlyList<FilterOption> LabelTopInfoOptions { get; } =
    [
        new("alias", "Alias (Brcd_Info)"),
        new("nama", "Nama Barang"),
        new("barcode2", "Barcode 2"),
        new("none", "Kosong")
    ];

    [ObservableProperty] private string _printerStoreName = string.Empty;
    [ObservableProperty] private FilterOption? _priceTagPrinterOption;
    [ObservableProperty] private FilterOption? _priceTagTemplateOption;
    [ObservableProperty] private LabelPresetOption? _priceTagPreset;
    [ObservableProperty] private double _priceTagWidthMm = 70;
    [ObservableProperty] private double _priceTagHeightMm = 37;
    [ObservableProperty] private double _priceTagColumns = 3;
    [ObservableProperty] private double _priceTagGapHMm;
    [ObservableProperty] private double _priceTagMarginLeftMm;
    [ObservableProperty] private double _priceTagMarginTopMm = 0.5;
    [ObservableProperty] private bool _priceTagShowStore = true;
    [ObservableProperty] private bool _priceTagShowRack = true;
    [ObservableProperty] private bool _priceTagShowWholesale;
    [ObservableProperty] private bool _priceTagShowPlu = true;

    [ObservableProperty] private FilterOption? _barcodeLabelPrinterOption;
    [ObservableProperty] private LabelPresetOption? _barcodeLabelPreset;
    [ObservableProperty] private double _barcodeLabelWidthMm = 33;
    [ObservableProperty] private double _barcodeLabelHeightMm = 15;
    [ObservableProperty] private double _barcodeLabelColumns = 3;
    [ObservableProperty] private double _barcodeLabelGapHMm = 2;
    [ObservableProperty] private double _barcodeLabelMarginLeftMm = 1.5;
    [ObservableProperty] private double _barcodeLabelMarginTopMm;
    [ObservableProperty] private bool _barcodeLabelShowName = true;
    [ObservableProperty] private bool _barcodeLabelShowPrice = true;
    [ObservableProperty] private bool _barcodeLabelShowUnit;
    [ObservableProperty] private bool _barcodeLabelShowPlu = true;
    [ObservableProperty] private string _barcodeLabelCodeSource = "barcode";
    [ObservableProperty] private FilterOption? _barcodeLabelTopInfoOption;
    [ObservableProperty] private string? _printerStatusMessage;

    // Loyalty Settings (SETING)
    [ObservableProperty] private double _loyaltyNilaiPoin = 750;
    [ObservableProperty] private double _loyaltyMinBeliVoucher = 100000;
    [ObservableProperty] private bool _loyaltyPoinDariTotalJual = true;
    [ObservableProperty] private string _loyaltyOperatorPoin = ">=";
    [ObservableProperty] private double _loyaltyNominalPoin = 20000;
    [ObservableProperty] private double _loyaltyPoinBonus = 1;
    [ObservableProperty] private bool _loyaltyHadiahMember;
    [ObservableProperty] private bool _loyaltyAktifLevel = true;
    [ObservableProperty] private bool _loyaltyHrgLevelDgnPersen;
    [ObservableProperty] private bool _loyaltyIjinUserUpdateDiskon = true;
    [ObservableProperty] private bool _loyaltyAktifPromo = true;
    [ObservableProperty] private bool _loyaltyPromoVcrAktif;
    [ObservableProperty] private double _loyaltyPromoVcrMinTrans = 100000;
    [ObservableProperty] private double _loyaltyPromoVcrNominal = 5000;
    [ObservableProperty] private double _loyaltyPromoVcrMasa = 30;
    [ObservableProperty] private string? _loyaltyStatusMessage;

    // Auto-Update Status (Velopack)
    [ObservableProperty] private string _updateStatusText = string.Empty;
    [ObservableProperty] private bool _isUpdateReady;

    // Server API & LAN Discovery
    [ObservableProperty] private string _serverApiUrl = "http://localhost:5050";
    [ObservableProperty] private string _serverHealthStatus = string.Empty;
    [ObservableProperty] private bool _isScanningLan;

    // Centralized AI Config (Sumopod & Tavily — disimpan terenkripsi DPAPI di KasirApiService)
    [ObservableProperty] private bool _aiEnabled;
    [ObservableProperty] private string _aiBaseUrl = "https://ai.sumopod.com";
    [ObservableProperty] private string _aiModel = "gpt-4o-mini";
    [ObservableProperty] private string _aiVisionModel = "gpt-4o-mini";
    [ObservableProperty] private string _aiSumopodKeyInput = string.Empty;
    [ObservableProperty] private string _aiTavilyKeyInput = string.Empty;
    [ObservableProperty] private string _aiStatusMessage = string.Empty;

    #endregion

    private readonly IAppSettingsService _appSettingsService;
    private readonly IBackdropSelectorService _backdropSelectorService;
    private readonly IThemeSelectorService _themeSelectorService;
    private readonly IKasirApiClient _apiClient;
    private readonly AppUpdateService _updateService;
    private readonly Microsoft.UI.Dispatching.DispatcherQueue _dispatcherQueue;

    private bool _isInitialized;

    public SettingsPageViewModel(
        IAppSettingsService appSettingsService,
        IBackdropSelectorService backdropSelectorService,
        IThemeSelectorService themeSelectorService,
        IKasirApiClient apiClient,
        AppUpdateService updateService,
        Microsoft.UI.Dispatching.DispatcherQueue dispatcherQueue)
    {
        _appSettingsService = appSettingsService;
        _backdropSelectorService = backdropSelectorService;
        _themeSelectorService = themeSelectorService;
        _apiClient = apiClient;
        _updateService = updateService;
        _dispatcherQueue = dispatcherQueue;

        UpdateStatusText = _updateService.StatusText;
        IsUpdateReady = _updateService.IsUpdateReady;
        _updateService.StatusChanged += OnUpdateServiceStatusChanged;

        InitializeSettings();
    }

    private void OnUpdateServiceStatusChanged(object? sender, EventArgs e)
    {
        _dispatcherQueue.TryEnqueue(() =>
        {
            UpdateStatusText = _updateService.StatusText;
            IsUpdateReady = _updateService.IsUpdateReady;
        });
    }

    public void Dispose()
    {
        _updateService.StatusChanged -= OnUpdateServiceStatusChanged;
        GC.SuppressFinalize(this);
    }

    [RelayCommand]
    private async Task CheckAppUpdateAsync() => await _updateService.CheckAndDownloadSilentlyAsync(manual: true);

    [RelayCommand]
    private void ApplyAppUpdateNow() => _updateService.ApplyNowAndRestart();

    private void InitializeSettings()
    {
        ThemeIndex = (int)_themeSelectorService.Theme;
        BackdropTypeIndex = (int)_appSettingsService.BackdropType;

        RefreshPrinters();
        LoadPrinterSettings();
        _ = LoadLoyaltySettingsAsync();

        _isInitialized = true;
    }

    private async Task LoadLoyaltySettingsAsync()
    {
        var res = await _apiClient.GetLoyaltySettingsAsync();
        if (!res.Success || res.Data is not { } d) return;
        LoyaltyNilaiPoin = (double)d.NilaiPoin;
        LoyaltyMinBeliVoucher = (double)d.MinBeliVoucher;
        LoyaltyPoinDariTotalJual = d.PoinDariTotalJual == 1;
        LoyaltyOperatorPoin = string.IsNullOrWhiteSpace(d.OperatorPoin) ? ">=" : d.OperatorPoin;
        LoyaltyNominalPoin = (double)d.NominalPoin;
        LoyaltyPoinBonus = d.PoinBonus;
        LoyaltyHadiahMember = d.HadiahMember == 1;
        LoyaltyAktifLevel = d.AktifLevel == 1;
        LoyaltyHrgLevelDgnPersen = d.HrgLevelDgnPersen == 1;
        LoyaltyIjinUserUpdateDiskon = d.IjinUserUpdateDiskon == 1;
        LoyaltyAktifPromo = d.AktifPromo == 1;
        LoyaltyPromoVcrAktif = d.PromoVcrAktif == 1;
        LoyaltyPromoVcrMinTrans = (double)d.PromoVcrMinTrans;
        LoyaltyPromoVcrNominal = (double)d.PromoVcrNominal;
        LoyaltyPromoVcrMasa = d.PromoVcrMasa;
    }

    [RelayCommand]
    private async Task SaveLoyaltySettingsAsync()
    {
        var req = new LoyaltySettingsDto
        {
            NilaiPoin = (decimal)(double.IsNaN(LoyaltyNilaiPoin) ? 0 : LoyaltyNilaiPoin),
            MinBeliVoucher = (decimal)(double.IsNaN(LoyaltyMinBeliVoucher) ? 0 : LoyaltyMinBeliVoucher),
            PoinDariTotalJual = LoyaltyPoinDariTotalJual ? 1 : 0,
            OperatorPoin = string.IsNullOrWhiteSpace(LoyaltyOperatorPoin) ? ">=" : LoyaltyOperatorPoin,
            NominalPoin = (decimal)(double.IsNaN(LoyaltyNominalPoin) ? 0 : LoyaltyNominalPoin),
            PoinBonus = Math.Max(0, (int)Math.Round(double.IsNaN(LoyaltyPoinBonus) ? 0 : LoyaltyPoinBonus)),
            HadiahMember = LoyaltyHadiahMember ? 1 : 0,
            AktifLevel = LoyaltyAktifLevel ? 1 : 0,
            HrgLevelDgnPersen = LoyaltyHrgLevelDgnPersen ? 1 : 0,
            IjinUserUpdateDiskon = LoyaltyIjinUserUpdateDiskon ? 1 : 0,
            AktifPromo = LoyaltyAktifPromo ? 1 : 0,
            PromoVcrAktif = LoyaltyPromoVcrAktif ? 1 : 0,
            PromoVcrMinTrans = (decimal)(double.IsNaN(LoyaltyPromoVcrMinTrans) ? 0 : LoyaltyPromoVcrMinTrans),
            PromoVcrNominal = (decimal)(double.IsNaN(LoyaltyPromoVcrNominal) ? 0 : LoyaltyPromoVcrNominal),
            PromoVcrMasa = Math.Max(1, (int)Math.Round(double.IsNaN(LoyaltyPromoVcrMasa) ? 30 : LoyaltyPromoVcrMasa))
        };
        var res = await _apiClient.UpdateLoyaltySettingsAsync(req);
        LoyaltyStatusMessage = res.Success
            ? "Pengaturan poin, voucher & member berhasil disimpan ke SETING (tercatat di USR_LOG)."
            : $"Gagal menyimpan: {res.Error}";
    }

    private void LoadPrinterSettings()
    {
        var s = BarcodePrinterSettings.Load();
        PrinterStoreName = s.StoreName;

        var pt = s.PriceTagProfile;
        PriceTagPrinterOption = InstalledPrinters.FirstOrDefault(x => string.Equals(x.Kode, pt.PrinterName, StringComparison.OrdinalIgnoreCase)) ?? InstalledPrinters.FirstOrDefault();
        PriceTagTemplateOption = PriceTagTemplateOptions.FirstOrDefault(x => x.Kode == pt.Template) ?? PriceTagTemplateOptions[0];
        PriceTagPreset = LabelPresets.FirstOrDefault(p => p.Code == pt.Preset) ?? LabelPresets[0];
        PriceTagWidthMm = pt.LabelWidthMm;
        PriceTagHeightMm = pt.LabelHeightMm;
        PriceTagColumns = pt.Columns;
        PriceTagGapHMm = pt.HorizontalGapMm;
        PriceTagMarginLeftMm = pt.PageMarginLeftMm;
        PriceTagMarginTopMm = pt.PageMarginTopMm;
        PriceTagShowStore = pt.ShowStoreName;
        PriceTagShowRack = pt.ShowRackCode;
        PriceTagShowWholesale = pt.ShowWholesalePrice;
        PriceTagShowPlu = pt.ShowPlu;

        var bl = s.BarcodeLabelProfile;
        BarcodeLabelPrinterOption = InstalledPrinters.FirstOrDefault(x => string.Equals(x.Kode, bl.PrinterName, StringComparison.OrdinalIgnoreCase)) ?? InstalledPrinters.FirstOrDefault();
        BarcodeLabelPreset = LabelPresets.FirstOrDefault(p => p.Code == bl.Preset) ?? LabelPresets.FirstOrDefault(p => p.Code == "roll_3c_33x15") ?? LabelPresets[0];
        BarcodeLabelWidthMm = bl.LabelWidthMm;
        BarcodeLabelHeightMm = bl.LabelHeightMm;
        BarcodeLabelColumns = bl.Columns;
        BarcodeLabelGapHMm = bl.HorizontalGapMm;
        BarcodeLabelMarginLeftMm = bl.PageMarginLeftMm;
        BarcodeLabelMarginTopMm = bl.PageMarginTopMm;
        BarcodeLabelShowName = bl.ShowName;
        BarcodeLabelShowPrice = bl.ShowPrice;
        BarcodeLabelShowUnit = bl.ShowUnit;
        BarcodeLabelShowPlu = bl.ShowPlu;
        BarcodeLabelCodeSource = string.IsNullOrWhiteSpace(bl.CodeSource) ? "barcode" : bl.CodeSource;
        BarcodeLabelTopInfoOption = LabelTopInfoOptions.FirstOrDefault(x => x.Kode == bl.LabelTopInfo) ?? LabelTopInfoOptions[0];
    }

    partial void OnPriceTagPresetChanged(LabelPresetOption? value)
    {
        if (!_isInitialized || value is null || value.Code == "custom") return;
        PriceTagWidthMm = value.WidthMm;
        PriceTagHeightMm = value.HeightMm;
        PriceTagColumns = value.Columns;
        PriceTagGapHMm = value.GapHMm;
        PriceTagMarginLeftMm = value.MarginLeftMm;
        PriceTagMarginTopMm = value.MarginTopMm;
    }

    partial void OnBarcodeLabelPresetChanged(LabelPresetOption? value)
    {
        if (!_isInitialized || value is null || value.Code == "custom") return;
        BarcodeLabelWidthMm = value.WidthMm;
        BarcodeLabelHeightMm = value.HeightMm;
        BarcodeLabelColumns = value.Columns;
        BarcodeLabelGapHMm = value.GapHMm;
        BarcodeLabelMarginLeftMm = value.MarginLeftMm;
        BarcodeLabelMarginTopMm = value.MarginTopMm;
    }

    [RelayCommand]
    private void RefreshPrinters()
    {
        var prevPt = PriceTagPrinterOption?.Kode ?? string.Empty;
        var prevBl = BarcodeLabelPrinterOption?.Kode ?? string.Empty;
        InstalledPrinters.Clear();
        InstalledPrinters.Add(new FilterOption(string.Empty, "Printer default Windows"));
        foreach (var p in PrinterPrintHelper.GetInstalledPrinters())
            InstalledPrinters.Add(new FilterOption(p, p));
        PriceTagPrinterOption = InstalledPrinters.FirstOrDefault(x => string.Equals(x.Kode, prevPt, StringComparison.OrdinalIgnoreCase)) ?? InstalledPrinters[0];
        BarcodeLabelPrinterOption = InstalledPrinters.FirstOrDefault(x => string.Equals(x.Kode, prevBl, StringComparison.OrdinalIgnoreCase)) ?? InstalledPrinters[0];
    }

    [RelayCommand]
    private void SavePrinterSettings()
    {
        var s = new BarcodePrinterSettings
        {
            StoreName = PrinterStoreName?.Trim() ?? string.Empty,
            PriceTagProfile = new BarcodeLabelProfile
            {
                PrinterName = PriceTagPrinterOption?.Kode ?? string.Empty,
                PaperMode = PriceTagPreset?.PaperMode ?? "a4",
                Preset = PriceTagPreset?.Code ?? "a4_3x8",
                Template = PriceTagTemplateOption?.Kode ?? "pricetag_normal",
                LabelWidthMm = (float)Math.Clamp(PriceTagWidthMm, 15, 210),
                LabelHeightMm = (float)Math.Clamp(PriceTagHeightMm, 10, 297),
                Columns = (int)Math.Clamp(PriceTagColumns, 1, 6),
                HorizontalGapMm = (float)Math.Clamp(PriceTagGapHMm, 0, 20),
                PageMarginLeftMm = (float)Math.Clamp(PriceTagMarginLeftMm, 0, 30),
                PageMarginTopMm = (float)Math.Clamp(PriceTagMarginTopMm, 0, 30),
                ShowStoreName = PriceTagShowStore,
                ShowName = true,
                ShowPrice = true,
                ShowUnit = true,
                ShowPlu = PriceTagShowPlu,
                ShowRackCode = PriceTagShowRack,
                ShowWholesalePrice = PriceTagShowWholesale,
                CodeSource = "barcode"
            },
            BarcodeLabelProfile = new BarcodeLabelProfile
            {
                PrinterName = BarcodeLabelPrinterOption?.Kode ?? string.Empty,
                PaperMode = BarcodeLabelPreset?.PaperMode ?? "roll",
                Preset = BarcodeLabelPreset?.Code ?? "roll_3c_33x15",
                Template = "barcode_label",
                LabelWidthMm = (float)Math.Clamp(BarcodeLabelWidthMm, 15, 210),
                LabelHeightMm = (float)Math.Clamp(BarcodeLabelHeightMm, 10, 297),
                Columns = (int)Math.Clamp(BarcodeLabelColumns, 1, 6),
                HorizontalGapMm = (float)Math.Clamp(BarcodeLabelGapHMm, 0, 20),
                PageMarginLeftMm = (float)Math.Clamp(BarcodeLabelMarginLeftMm, 0, 30),
                PageMarginTopMm = (float)Math.Clamp(BarcodeLabelMarginTopMm, 0, 30),
                ShowStoreName = false,
                ShowName = BarcodeLabelShowName,
                ShowPrice = BarcodeLabelShowPrice,
                ShowUnit = BarcodeLabelShowUnit,
                ShowPlu = BarcodeLabelShowPlu,
                ShowRackCode = false,
                ShowWholesalePrice = false,
                CodeSource = BarcodeLabelCodeSource,
                LabelTopInfo = BarcodeLabelTopInfoOption?.Kode ?? "alias"
            }
        };
        s.Save();

        // Sinkronkan profil Label ke konfigurasi terpadu %LocalAppData%\Simpos\printers.json (dipakai bersama FrontDesk)
        try
        {
            var store = new Simpos.Printing.Config.PrinterConfigStore();
            var shared = store.Load();
            shared.Label.Name = s.PriceTagProfile.PrinterName;
            shared.Label.LabelPreset = s.PriceTagProfile.Preset;
            shared.Label.LabelPaperMode = s.PriceTagProfile.PaperMode;
            shared.Label.LabelWidthMm = s.PriceTagProfile.LabelWidthMm;
            shared.Label.LabelHeightMm = s.PriceTagProfile.LabelHeightMm;
            shared.Label.LabelColumns = s.PriceTagProfile.Columns;
            shared.Label.LabelGapHMm = s.PriceTagProfile.HorizontalGapMm;
            shared.Label.LabelMarginLeftMm = s.PriceTagProfile.PageMarginLeftMm;
            shared.Label.LabelMarginTopMm = s.PriceTagProfile.PageMarginTopMm;
            store.Save(shared);
        }
        catch { /* jangan ganggu penyimpanan lokal BackOffice */ }

        PrinterStatusMessage = $"Pengaturan printer & label tersimpan & tersinkronisasi ({DateTime.Now:HH:mm:ss}).";
    }

    #region INavigationAware

    public async void OnNavigatedTo(object parameter)
    {
        try
        {
            LanguageIndex = AppLanguageHelper.SupportedLanguages.IndexOf(AppLanguageHelper.PreferredLanguage);

            var logonTask = await StartupHelper.GetStartupAsync(logon: true);
            var startupEntry = await StartupHelper.GetStartupAsync();
            RunStartup = logonTask || startupEntry;
            LogonTask = logonTask;

            ShowRestartTip = false;
            ServerApiUrl = _apiClient.BaseUrl;
            await LoadAiConfigSafeAsync();
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "SettingsPageViewModel.OnNavigatedTo failed");
        }
    }

    [RelayCommand]
    private async Task TestServerConnectionAsync()
    {
        try
        {
            ServerApiUrl = LanServerScanner.NormalizeBaseUrl(ServerApiUrl);
            var session = CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.ISessionService>();
            session.SetServerBaseUrl(ServerApiUrl);
            var res = await _apiClient.CheckHealthAsync();
            if (res.Success && res.Data is not null)
            {
                var ver = string.IsNullOrWhiteSpace(res.Data.ApiVersion) ? "" : $" v{res.Data.ApiVersion}";
                var tunnel = res.Data.TunnelEnabled && !string.IsNullOrWhiteSpace(res.Data.TunnelStatus)
                    ? $" · Tunnel: {res.Data.TunnelStatus}"
                    : "";
                ServerHealthStatus = $"Terhubung ({res.Data.Status}{ver}){tunnel}";
            }
            else
            {
                ServerHealthStatus = res.Error ?? "Gagal terhubung ke server.";
            }
        }
        catch (Exception ex)
        {
            ServerHealthStatus = ex.Message;
        }
    }

    [RelayCommand]
    private async Task ScanLanServerAsync()
    {
        if (IsScanningLan) return;
        IsScanningLan = true;
        ServerHealthStatus = "Memindai server LAN port 5050...";
        try
        {
            var found = await LanServerScanner.ScanLocalNetworkAsync(LanServerScanner.DefaultLanPort);
            if (found.Count > 0)
            {
                ServerApiUrl = found[0].Url;
                var session = CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.ISessionService>();
                session.SetServerBaseUrl(ServerApiUrl);
                ServerHealthStatus = $"Ditemukan {found.Count} server — dipilih {found[0].Url} ({found[0].LatencyMs} ms)";
            }
            else
            {
                ServerHealthStatus = "Tidak ditemukan server KasirApiService pada port 5050 di LAN.";
            }
        }
        catch (Exception ex)
        {
            ServerHealthStatus = $"Gagal scan LAN: {ex.Message}";
        }
        finally
        {
            IsScanningLan = false;
        }
    }

    private async Task LoadAiConfigSafeAsync()
    {
        try
        {
            var res = await _apiClient.GetAiConfigAsync();
            if (!res.Success || res.Data is null) return;
            AiEnabled = res.Data.Enabled;
            AiBaseUrl = res.Data.SumopodBaseUrl;
            AiModel = res.Data.SumopodModel;
            AiVisionModel = res.Data.SumopodVisionModel;
            AiSumopodKeyInput = res.Data.SumopodKeyMasked;
            AiTavilyKeyInput = res.Data.TavilyKeyMasked;
            AiStatusMessage = res.Data.HasSumopodKey
                ? "API Key Sumopod tersimpan terenkripsi di server."
                : "API Key Sumopod belum dikonfigurasi.";
        }
        catch
        {
            // Non-admin mungkin tidak punya MN0147 — abaikan diam-diam.
        }
    }

    [RelayCommand]
    private async Task SaveAiConfigAsync()
    {
        try
        {
            var res = await _apiClient.UpdateAiConfigAsync(new UpdateAiConfigDto
            {
                Enabled = AiEnabled,
                SumopodBaseUrl = AiBaseUrl.Trim(),
                SumopodModel = AiModel.Trim(),
                SumopodVisionModel = AiVisionModel.Trim(),
                SumopodApiKey = AiSumopodKeyInput.Trim(),
                TavilyApiKey = AiTavilyKeyInput.Trim()
            });
            if (!res.Success || res.Data is null)
            {
                AiStatusMessage = res.Error ?? "Gagal menyimpan konfigurasi AI (perlu akses Admin MN0147).";
                return;
            }
            AiSumopodKeyInput = res.Data.SumopodKeyMasked;
            AiTavilyKeyInput = res.Data.TavilyKeyMasked;
            AiStatusMessage = $"Konfigurasi AI tersimpan terenkripsi di server ({DateTime.Now:HH:mm:ss}) — aktif untuk Desktop & Android.";
        }
        catch (Exception ex)
        {
            AiStatusMessage = $"Gagal menyimpan AI config: {ex.Message}";
        }
    }

    public void OnNavigatedFrom()
    {
        _updateService.StatusChanged -= OnUpdateServiceStatusChanged;
    }

    #endregion

    #region Commands

#pragma warning disable CA1822 // Mark members as static
    [RelayCommand]
    private void RestartApplication()
    {
        App.RestartApplication();
    }
#pragma warning restore CA1822 // Mark members as static

    [RelayCommand]
    private void CancelRestart()
    {
        ShowRestartTip = false;
    }

    #endregion

    #region Property Events

    partial void OnLanguageIndexChanging(int value)
    {
        if (_isInitialized)
        {
            if (RuntimeHelper.IsMSIX)
            {
                // No need to store the preference in packaged app - it is already stored by the app
                AppLanguageHelper.TryChange(value);
            }
            else
            {
                // No need to set PrimaryLanguageOverride in unpackaged app - it will be set by the app in the next launch
                _appSettingsService.SetLanguageAsync(AppLanguageHelper.GetLanguageCode(value));
            }

            ShowRestartTip = true;
        }
    }

    partial void OnRunStartupChanged(bool value)
    {
        if (_isInitialized)
        {
            if (value)
            {
                _ = StartupHelper.SetStartupAsync(true, logon: LogonTask);
            }
            else
            {
                _ = StartupHelper.SetStartupAsync(false, logon: true);
                _ = StartupHelper.SetStartupAsync(false);
            }
        }
    }

    partial void OnLogonTaskChanged(bool value)
    {
        if (_isInitialized)
        {
            if (RunStartup)
            {
                _ = StartupHelper.SetStartupAsync(false, logon: !value);
                _ = StartupHelper.SetStartupAsync(true, logon: value);
            }
        }
    }

    partial void OnThemeIndexChanged(int value)
    {
        if (_isInitialized)
        {
            _themeSelectorService.SetThemeAsync((ElementTheme)value);
        }
    }

    partial void OnBackdropTypeIndexChanged(int value)
    {
        if (_isInitialized)
        {
            _backdropSelectorService.SetBackdropTypeAsync((BackdropType)value);
        }
    }

    #endregion
}
