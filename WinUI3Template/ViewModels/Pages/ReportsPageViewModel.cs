using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinUI3Template.Controls;
using WinUI3Template.Core.Contracts.Services;
using WinUI3Template.Infrastructure.Api;
using WinUI3Template.Infrastructure.Api.Models;

namespace WinUI3Template.ViewModels.Pages;

public sealed record ReportRowModel(string Col1, string Col2, string Col3, string Col4);
public sealed record DivisionRankItem(string Name, string AmountText, string PercentText, double ProgressPercent);

public partial class ReportsPageViewModel : ObservableRecipient
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;

    [ObservableProperty] private string _selectedReportKey = "profit-loss";
    [ObservableProperty] private int _selectedPeriodIndex = 1;
    [ObservableProperty] private DateTimeOffset _fromDate = DateTimeOffset.Now.AddDays(-29);
    [ObservableProperty] private DateTimeOffset _toDate = DateTimeOffset.Now;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private ApiErrorKind _errorKind = ApiErrorKind.None;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string _userLabel = "Admin";

    // 4 KPI Cards
    [ObservableProperty] private string _kpiOmzetText = "Rp 0";
    [ObservableProperty] private string _kpiLabaText = "Rp 0";
    [ObservableProperty] private string _kpiMarginText = "0,0%";
    [ObservableProperty] private double _kpiMarginPercent;
    [ObservableProperty] private string _kpiAvgStrukText = "Rp 0";
    [ObservableProperty] private string _kpiTransSubText = "0 transaksi";

    // Combo Chart
    [ObservableProperty] private IList<ComboPointItem> _chartPoints = [];

    public ObservableCollection<ReportRowModel> Rows { get; } = [];
    public ObservableCollection<DivisionRankItem> TopDivisions { get; } = [];

    public bool CanExportCsv => SelectedReportKey is "posisi-stok" or "profit-loss";

    public ReportsPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        UserLabel = _sessionService.CurrentUser?.NamaKaryawan ?? "Admin";
    }

    partial void OnSelectedReportKeyChanged(string value)
    {
        OnPropertyChanged(nameof(CanExportCsv));
        _ = LoadAsync();
    }

    partial void OnSelectedPeriodIndexChanged(int value)
    {
        var today = DateTimeOffset.Now.Date;
        switch (value)
        {
            case 0: FromDate = today.AddDays(-6); ToDate = today; break;
            case 1: FromDate = today.AddDays(-29); ToDate = today; break;
            case 2: FromDate = new DateTimeOffset(new DateTime(today.Year, today.Month, 1)); ToDate = today; break;
            case 3: FromDate = new DateTimeOffset(new DateTime(today.Year, 1, 1)); ToDate = today; break;
        }
        if (value != 4) _ = LoadAsync();
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorKind = ApiErrorKind.None;
        ErrorMessage = null;

        try
        {
            var from = FromDate.ToString("yyyy-MM-dd");
            var to = ToDate.ToString("yyyy-MM-dd");

            var endpoint = SelectedReportKey switch
            {
                "posisi-stok" => "/api/reports/posisi-stok",
                "profit-loss" => $"/api/reports/profit-loss?from={from}&to={to}",
                "sales-by-hour" => $"/api/reports/sales-by-hour?from={from}&to={to}",
                "sales-by-division" => $"/api/reports/sales-by-division?from={from}&to={to}",
                "sales-by-payment" => $"/api/reports/sales-by-payment?from={from}&to={to}",
                "sales-by-card" => $"/api/reports/sales-by-card?from={from}&to={to}",
                "top-items" => "/api/reports/top-items?limit=25",
                "top-revenue" => "/api/reports/top-revenue?limit=25",
                "low-stock" => "/api/reports/low-stock",
                "over-stock" => "/api/reports/over-stock",
                "zero-stock" => "/api/reports/zero-stock",
                "dead-stock" => "/api/reports/dead-stock?days=30",
                "stock-valuation" => "/api/reports/stock-valuation",
                _ => $"/api/reports/profit-loss?from={from}&to={to}"
            };

            var reportTask = _apiClient.GetRowsAsync(endpoint);
            var plTask = _apiClient.GetRowsAsync($"/api/reports/profit-loss?from={from}&to={to}");
            var divTask = _apiClient.GetRowsAsync($"/api/reports/sales-by-division?from={from}&to={to}");

            await Task.WhenAll(reportTask, plTask, divTask);

            // Populate Table
            Rows.Clear();
            var res = await reportTask;
            if (!res.Success || res.Data is null)
            {
                ErrorKind = res.ErrorKind;
                ErrorMessage = res.Error ?? "Gagal memuat laporan.";
            }
            else
            {
                foreach (var r in res.Data)
                {
                    var keys = r.Fields.Keys.ToList();
                    var c1 = keys.Count > 0 ? r.GetString(keys[0]) : "-";
                    var c2 = keys.Count > 1 ? r.GetString(keys[1]) : "-";
                    var c3 = keys.Count > 2 ? r.GetString(keys[2]) : "-";
                    var c4 = keys.Count > 3 ? r.GetString(keys[3]) : "-";
                    Rows.Add(new ReportRowModel(c1, c2, c3, c4));
                }
            }

            // Populate KPI + Combo Chart from profit-loss
            var plRes = await plTask;
            var chart = new List<ComboPointItem>();
            if (plRes.Success && plRes.Data is not null)
            {
                decimal sumOmzet = 0m, sumLaba = 0m;
                int sumTx = 0;

                foreach (var r in plRes.Data.OrderBy(x => x.GetString("TGL_TRANS")))
                {
                    var omz = r.GetDecimal("TOTAL_PENJUALAN");
                    var laba = r.GetDecimal("LABA_RUGI");
                    var tx = r.GetInt("JML_TRANSAKSI");
                    sumOmzet += omz;
                    sumLaba += laba;
                    sumTx += tx;

                    var tgl = r.GetString("TGL_TRANS").Split('T')[0];
                    if (tgl.Length >= 10) tgl = tgl[5..10];
                    chart.Add(new ComboPointItem(tgl, omz, laba));
                }

                KpiOmzetText = $"Rp {sumOmzet.ToString("N0", IdCulture)}";
                KpiLabaText = $"Rp {sumLaba.ToString("N0", IdCulture)}";
                double margin = sumOmzet > 0 ? (double)(sumLaba / sumOmzet * 100m) : 0d;
                KpiMarginText = $"{margin:N1}%";
                KpiMarginPercent = Math.Clamp(margin, 0, 100);
                decimal avg = sumTx > 0 ? sumOmzet / sumTx : 0m;
                KpiAvgStrukText = $"Rp {avg.ToString("N0", IdCulture)}";
                KpiTransSubText = $"{sumTx:N0} transaksi";
            }
            ChartPoints = chart;

            // Populate Top Divisions
            TopDivisions.Clear();
            var divRes = await divTask;
            if (divRes.Success && divRes.Data is not null && divRes.Data.Count > 0)
            {
                decimal totalDiv = divRes.Data.Sum(x => x.GetDecimal("TOTAL"));
                if (totalDiv <= 0) totalDiv = 1m;

                int idx = 1;
                foreach (var d in divRes.Data.OrderByDescending(x => x.GetDecimal("TOTAL")).Take(6))
                {
                    var name = d.GetString("NAMA_DIVISI", d.GetString("KODE_DIVISI", "Lainnya"));
                    var amt = d.GetDecimal("TOTAL");
                    double pct = (double)(amt / totalDiv * 100m);
                    TopDivisions.Add(new DivisionRankItem($"{idx++}. {name}", $"Rp {amt.ToString("N0", IdCulture)}", $"{pct:N1}%", pct));
                }
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<string?> GetCsvContentAsync()
    {
        if (!CanExportCsv) return null;
        var from = FromDate.ToString("yyyy-MM-dd");
        var to = ToDate.ToString("yyyy-MM-dd");
        var ep = SelectedReportKey == "posisi-stok"
            ? "/api/reports/posisi-stok?format=csv"
            : $"/api/reports/profit-loss?from={from}&to={to}&format=csv";

        try
        {
            return await _apiClient.DownloadCsvAsync(ep);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            return null;
        }
    }
}
