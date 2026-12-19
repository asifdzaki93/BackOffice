using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinUI3Template.Controls;
using WinUI3Template.Core.Contracts.Services;
using WinUI3Template.Infrastructure.Api;
using WinUI3Template.Infrastructure.Api.Models;
using WinUI3Template.Infrastructure.Helpers;

namespace WinUI3Template.ViewModels.Pages;

public sealed record DashboardActionItem(string Title, string Subtitle, string ActionLabel, string TargetKind, string Code);
public sealed record DashboardRecentSaleItem(string Waktu, string NoStruk, string TotalText, string Metode, string Status);

public partial class HomePageViewModel : ObservableRecipient
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;
    private readonly INavigationService _navigationService;

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private ApiErrorKind _errorKind = ApiErrorKind.None;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string _subtitleText = "Memuat ringkasan...";
    [ObservableProperty] private string _periodText = "7 Hari Terakhir";
    [ObservableProperty] private string _userLabel = "Admin";
    [ObservableProperty] private bool _hasAlerts;

    // Filter Periode (0=Hari Ini, 1=Kemarin, 2=7 Hari, 3=30 Hari, 4=Bulan Ini, 5=Kustom)
    [ObservableProperty] private int _selectedPeriodIndex = 2;
    [ObservableProperty] private DateTimeOffset _fromDate = DateTimeOffset.Now.AddDays(-6);
    [ObservableProperty] private DateTimeOffset _toDate = DateTimeOffset.Now;
    [ObservableProperty] private bool _isCustomPeriod;

    // 4 KPI Cards
    [ObservableProperty] private string _omzetText = "Rp 0";
    [ObservableProperty] private string _omzetFooter = "Barang aktif: 0";
    [ObservableProperty] private string _labaKotorText = "Rp 0";
    [ObservableProperty] private string _marginFooter = "Margin: 0%";
    [ObservableProperty] private double _marginPercent;
    [ObservableProperty] private string _transaksiText = "0 Struk";
    [ObservableProperty] private string _transaksiFooter = "Rata-rata: Rp 0";
    [ObservableProperty] private string _piutangHutangText = "Rp 0";
    [ObservableProperty] private string _piutangHutangBadge = "0 Stok Min";
    [ObservableProperty] private string _piutangHutangFooter = "Hutang: Rp 0";

    // Chart
    [ObservableProperty] private IList<ChartPointItem> _hourlyPoints = [];
    [ObservableProperty] private string _chartSubtitle = "Tren omzet harian";
    [ObservableProperty] private string _peakHourLabel = "Puncak: -";

    // Bottom Cards
    [ObservableProperty] private int _actionTabIndex;
    [ObservableProperty] private string _sortColumn = "waktu";
    [ObservableProperty] private bool _sortDescending = true;
    public ObservableCollection<DashboardActionItem> ActionItems { get; } = [];
    public ObservableCollection<DashboardRecentSaleItem> RecentSales { get; } = [];

    private readonly List<DashboardActionItem> _lowStockAlerts = [];
    private readonly List<DashboardActionItem> _dueAlerts = [];

    public HomePageViewModel(
        IKasirApiClient apiClient,
        ISessionService sessionService,
        INavigationService navigationService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        _navigationService = navigationService;
    }

    partial void OnActionTabIndexChanged(int value) => RefreshVisibleActions();

    partial void OnSelectedPeriodIndexChanged(int value)
    {
        var today = DateTimeOffset.Now.Date;
        IsCustomPeriod = value == 5;
        switch (value)
        {
            case 0: FromDate = today; ToDate = today; PeriodText = "Hari Ini"; break;
            case 1: FromDate = today.AddDays(-1); ToDate = today.AddDays(-1); PeriodText = "Kemarin"; break;
            case 2: FromDate = today.AddDays(-6); ToDate = today; PeriodText = "7 Hari Terakhir"; break;
            case 3: FromDate = today.AddDays(-29); ToDate = today; PeriodText = "30 Hari Terakhir"; break;
            case 4: FromDate = new DateTimeOffset(new DateTime(today.Year, today.Month, 1)); ToDate = today; PeriodText = "Bulan Ini"; break;
            default: PeriodText = $"{FromDate:dd MMM} - {ToDate:dd MMM}"; break;
        }
        if (value != 5)
            _ = LoadAsync();
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy || !_sessionService.IsAuthenticated) return;
        IsBusy = true;
        ErrorKind = ApiErrorKind.None;
        ErrorMessage = null;

        try
        {
            UserLabel = _sessionService.CurrentUser?.NamaKaryawan ?? "Admin";
            var dFrom = FromDate.Date;
            var dTo = ToDate.Date < dFrom ? dFrom : ToDate.Date;
            if (IsCustomPeriod)
                PeriodText = $"{dFrom:dd MMM} - {dTo:dd MMM yy}";

            string fromStr = dFrom.ToString("yyyy-MM-dd");
            string toStr = dTo.ToString("yyyy-MM-dd");
            bool isSingleDay = dFrom == dTo;
            ChartSubtitle = isSingleDay ? "Penjualan per jam" : $"Tren penjualan harian ({fromStr} s/d {toStr})";

            var dashTask = _apiClient.GetDashboardAsync(dFrom, dTo);
            var trendTask = isSingleDay
                ? _apiClient.GetRowsAsync($"/api/reports/sales-by-hour?from={fromStr}&to={toStr}")
                : _apiClient.GetRowsAsync($"/api/reports/trends?granularity=daily&from={fromStr}&to={toStr}");
            var remTask = _apiClient.GetRowAsync("/api/reports/reminders");
            var salesTask = _apiClient.GetRowsAsync($"/api/pos/sales?from={fromStr}&to={toStr}&limit=8");

            await Task.WhenAll(dashTask, trendTask, remTask, salesTask);

            var dashRes = await dashTask;
            if (dashRes.Success && dashRes.Data is not null)
            {
                var d = dashRes.Data;
                OmzetText = $"Rp {d.OmzetHariIni.ToString("N0", IdCulture)}";
                OmzetFooter = $"Barang aktif: {d.TotalBarangAktif:N0} item";
                LabaKotorText = $"Rp {d.LabaKotorHariIni.ToString("N0", IdCulture)}";
                double margin = d.OmzetHariIni > 0 ? (double)(d.LabaKotorHariIni / d.OmzetHariIni * 100m) : 0d;
                MarginPercent = Math.Clamp(margin, 0, 100);
                MarginFooter = $"Margin: {margin:N1}%";
                TransaksiText = $"{d.TotalTransaksiHariIni:N0} Struk";
                decimal avg = d.TotalTransaksiHariIni > 0 ? d.OmzetHariIni / d.TotalTransaksiHariIni : 0m;
                TransaksiFooter = $"Rata-rata keranjang: Rp {avg.ToString("N0", IdCulture)}";
                PiutangHutangText = $"Rp {d.TotalPiutang.ToString("N0", IdCulture)}";
                PiutangHutangBadge = $"{d.BarangStokMinimum:N0} Stok Min";
                PiutangHutangFooter = $"Total Hutang: Rp {d.TotalHutang.ToString("N0", IdCulture)}";
                SubtitleText = $"Terakhir diperbarui: {DateTime.Now:HH:mm} WIB";
            }
            else
            {
                ErrorKind = dashRes.ErrorKind;
                ErrorMessage = dashRes.Error ?? "Gagal memuat ringkasan dashboard.";
            }

            // Chart points (hourly or daily)
            var trendRes = await trendTask;
            var pts = new List<ChartPointItem>();
            if (trendRes.Success && trendRes.Data is not null && trendRes.Data.Count > 0)
            {
                if (isSingleDay)
                {
                    var peak = trendRes.Data.OrderByDescending(x => x.GetDecimal("TOTAL_OMZET")).First();
                    PeakHourLabel = $"Puncak: {peak.GetInt("JAM"):00}:00 WIB";
                    foreach (var r in trendRes.Data)
                        pts.Add(new ChartPointItem($"{r.GetInt("JAM"):00}:00", r.GetDecimal("TOTAL_OMZET")));
                }
                else
                {
                    var peak = trendRes.Data.OrderByDescending(x => x.GetDecimal("omzet")).First();
                    PeakHourLabel = $"Puncak: {peak.GetString("periode")}";
                    foreach (var r in trendRes.Data)
                    {
                        var lbl = r.GetString("periode");
                        if (lbl.Length >= 10) lbl = lbl[5..10];
                        pts.Add(new ChartPointItem(lbl, r.GetDecimal("omzet")));
                    }
                }
            }
            else
            {
                PeakHourLabel = "Puncak: -";
            }
            HourlyPoints = pts;

            // Reminders
            _lowStockAlerts.Clear();
            _dueAlerts.Clear();
            var remRes = await remTask;
            if (remRes.Success && remRes.Data is not null)
            {
                HasAlerts = remRes.Data.GetInt("totalAlerts") > 0;
                if (remRes.Data.Fields.TryGetValue("lowStock", out var lsEl) && lsEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in lsEl.EnumerateArray().Take(5))
                    {
                        var kd = item.TryGetProperty("KODE_BARANG", out var kp) ? kp.GetString()?.Trim() ?? "" : "";
                        var nm = item.TryGetProperty("NAMA_BARANG", out var np) ? np.GetString()?.Trim() ?? kd : kd;
                        var sk = item.TryGetProperty("STOK_AKHIR", out var sp) ? sp.GetDecimal() : 0m;
                        var mn = item.TryGetProperty("STOK_MIN", out var mp) ? mp.GetDecimal() : 0m;
                        _lowStockAlerts.Add(new DashboardActionItem($"Stok Kritis: {nm}", $"Sisa {sk:N0} · Batas {mn:N0}", "Buat PO", "PO", kd));
                    }
                }
                if (remRes.Data.Fields.TryGetValue("payablesDue", out var pdEl) && pdEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in pdEl.EnumerateArray().Take(5))
                    {
                        var no = item.TryGetProperty("NOTRANS", out var np) ? np.GetString()?.Trim() ?? "" : "";
                        var sup = item.TryGetProperty("NAMA_PEMASOK", out var sp) ? sp.GetString()?.Trim() ?? "" : "";
                        _dueAlerts.Add(new DashboardActionItem($"Hutang Jatuh Tempo: {no}", sup, "Bayar", "PAY", no));
                    }
                }
            }
            RefreshVisibleActions();

            // Recent Sales (menggunakan GetTotalJual() & GetCaraBayar() sesuai VIEW_JUAL)
            RecentSales.Clear();
            var salesRes = await salesTask;
            if (salesRes.Success && salesRes.Data is not null)
            {
                foreach (var r in salesRes.Data.Take(6))
                {
                    var jam = r.GetString("JAM_TRANS", r.GetString("TGL_TRANS").Split('T')[0]);
                    if (jam.Length > 5 && jam.Contains(':')) jam = jam[..5];
                    RecentSales.Add(new DashboardRecentSaleItem(
                        jam,
                        r.GetString("NOTRANS"),
                        $"Rp {r.GetTotalJual().ToString("N0", IdCulture)}",
                        r.GetCaraBayar(),
                        r.GetInt("STATUS_TERBAYAR") == 0 ? "Kredit" : "Berhasil"));
                }
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void RefreshVisibleActions()
    {
        ActionItems.Clear();
        var src = ActionTabIndex == 0 ? _lowStockAlerts : _dueAlerts;
        foreach (var item in src) ActionItems.Add(item);
    }

    [RelayCommand]
    private void SortRecentBy(string? columnKey)
    {
        if (string.IsNullOrWhiteSpace(columnKey)) return;
        if (string.Equals(SortColumn, columnKey, StringComparison.OrdinalIgnoreCase))
            SortDescending = !SortDescending;
        else
        {
            SortColumn = columnKey;
            SortDescending = columnKey is "waktu" or "total";
        }
        ApplyRecentSort();
    }

    private void ApplyRecentSort()
    {
        Func<DashboardRecentSaleItem, string?> selector = SortColumn switch
        {
            "waktu" => r => r.Waktu,
            "nostruk" => r => r.NoStruk,
            "total" => r => r.TotalText,
            "metode" => r => r.Metode,
            "status" => r => r.Status,
            _ => r => r.Waktu
        };
        var sorted = NaturalSortHelper.Sort(RecentSales.ToList(), selector, SortDescending);
        RecentSales.Clear();
        foreach (var item in sorted)
            RecentSales.Add(item);
    }

    [RelayCommand]
    private void GoToSales() => _navigationService.NavigateTo(typeof(SalesPageViewModel).FullName!);

    [RelayCommand]
    private void GoToAction(DashboardActionItem? item)
    {
        if (item is null) return;
        _navigationService.NavigateTo(typeof(PurchasingPageViewModel).FullName!);
    }
}
