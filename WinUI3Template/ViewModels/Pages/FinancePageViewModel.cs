using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinUI3Template.Core.Contracts.Services;
using WinUI3Template.Infrastructure.Api;
using WinUI3Template.Infrastructure.Api.Models;
using WinUI3Template.Infrastructure.Helpers;

namespace WinUI3Template.ViewModels.Pages;

public sealed record FinanceRowModel(string Col1, string Col2, string Col3, string Col4, string Col5);

public partial class FinancePageViewModel : ObservableRecipient
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;

    [ObservableProperty]
    private int _selectedTabIndex;

    [ObservableProperty]
    private string _pettyGroup = "Kantor";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private ApiErrorKind _errorKind = ApiErrorKind.None;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private string? _errorMessage;

    public ObservableCollection<FinanceRowModel> Rows { get; } = [];

    [ObservableProperty] private string _sortColumn = "col1";
    [ObservableProperty] private bool _sortDescending = true;
    [ObservableProperty] private string _col1Header = "Tanggal";
    [ObservableProperty] private string _col2Header = "Jenis";
    [ObservableProperty] private string _col3Header = "Keterangan";
    [ObservableProperty] private string _col4Header = "Nominal";
    [ObservableProperty] private string _col5Header = "Saldo";

    public bool CanPettyCash => _sessionService.HasMenuAccess("MN0021");
    public bool CanTransferCash => _sessionService.HasMenuAccess("MN0024");
    public bool CanDeposits => _sessionService.HasMenuAccess("MN0101");
    public bool IsPettyCashTab => SelectedTabIndex == 0;
    public bool CanAddInTab => SelectedTabIndex is 0 or 2;

    public FinancePageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        ApplyTabHeaders(0);
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        OnPropertyChanged(nameof(IsPettyCashTab));
        OnPropertyChanged(nameof(CanAddInTab));
        SortColumn = "col1";
        SortDescending = true;
        ApplyTabHeaders(value);
        _ = LoadAsync();
    }

    private void ApplyTabHeaders(int tabIndex)
    {
        (Col1Header, Col2Header, Col3Header, Col4Header, Col5Header) = tabIndex switch
        {
            0 => ("Tanggal", "Jenis", "Keterangan", "Nominal", "Saldo"),
            1 => ("Tgl Buka", "Kasir", "Saldo Awal", "Tunai Aktual", "Status"),
            2 => ("Tgl Setor", "Kasir", "Catatan", "Jml Setor", "Status"),
            _ => ("Tanggal", "Jenis", "Keterangan", "Nominal", "Status")
        };
    }

    [RelayCommand]
    private void SortBy(string? columnKey)
    {
        if (string.IsNullOrWhiteSpace(columnKey)) return;
        if (string.Equals(SortColumn, columnKey, StringComparison.OrdinalIgnoreCase))
            SortDescending = !SortDescending;
        else
        {
            SortColumn = columnKey;
            SortDescending = columnKey is "col1" or "col4" or "col5";
        }
        ApplySortInPlace();
    }

    private void ApplySortInPlace()
    {
        Func<FinanceRowModel, string?> selector = SortColumn switch
        {
            "col1" => r => r.Col1,
            "col2" => r => r.Col2,
            "col3" => r => r.Col3,
            "col4" => r => r.Col4,
            "col5" => r => r.Col5,
            _ => r => r.Col1
        };
        var sorted = NaturalSortHelper.Sort(Rows.ToList(), selector, SortDescending);
        Rows.Clear();
        foreach (var item in sorted)
            Rows.Add(item);
    }

    partial void OnPettyGroupChanged(string value)
    {
        if (IsPettyCashTab) _ = LoadAsync();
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
            Rows.Clear();
            switch (SelectedTabIndex)
            {
                case 0: await LoadPettyCashAsync(); break;
                case 1: await LoadShiftsAsync(); break;
                case 2: await LoadDepositsAsync(); break;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadPettyCashAsync()
    {
        var res = await _apiClient.GetRowsAsync($"/api/cash/petty-cash/{Uri.EscapeDataString(PettyGroup)}");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat petty cash."; return; }

        foreach (var r in res.Data)
        {
            var nominal = r.GetDecimal("NOMINAL");
            if (nominal == 0)
            {
                var masuk = r.GetDecimal("kasMasuk");
                var keluar = r.GetDecimal("kasKeluar");
                nominal = masuk > 0 ? masuk : keluar;
            }
            var saldo = r.GetDecimal("SALDO");
            if (saldo == 0) saldo = r.GetDecimal("saldoBerjalan");

            Rows.Add(new FinanceRowModel(
                r.GetString("TGL").Split('T')[0],
                r.GetString("JENIS"),
                r.GetString("KETERANGAN"),
                $"Rp {nominal.ToString("N0", IdCulture)}",
                $"Saldo: Rp {saldo.ToString("N0", IdCulture)}"));
        }
        ApplySortInPlace();
    }

    private async Task LoadShiftsAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/cash/shifts");
        if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal memuat riwayat shift."; return; }

        foreach (var r in res.Data)
        {
            Rows.Add(new FinanceRowModel(
                r.GetString("TGL_BUKA").Split('T')[0],
                r.GetString("USR_ID"),
                $"Awal: Rp {r.GetDecimal("SALDO_AWAL").ToString("N0", IdCulture)}",
                $"Tunai: Rp {r.GetDecimal("TUNAI_AKTUAL").ToString("N0", IdCulture)}",
                r.GetInt("STATUS") == 0 ? "Terbuka" : "Ditutup"));
        }
        ApplySortInPlace();
    }

    private async Task LoadDepositsAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/cash/deposits");
        if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal memuat setoran kasir."; return; }

        foreach (var r in res.Data)
        {
            Rows.Add(new FinanceRowModel(
                r.GetString("TGL_SETOR").Split('T')[0],
                r.GetString("USR_ID"),
                r.GetString("CATATAN"),
                $"Rp {r.GetDecimal("JML_SETOR").ToString("N0", IdCulture)}",
                "Setor"));
        }
    }

    public async Task<bool> SavePettyCashAsync(PettyCashRequest req)
    {
        var res = await _apiClient.PostAsync("/api/cash/petty-cash", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal mencatat kas."; return false; }
        StatusMessage = "Transaksi kas berhasil dicatat.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> TransferCashAsync(string from, string to, decimal nominal, string ket)
    {
        var ep = $"/api/cash/transfers?fromKelompok={Uri.EscapeDataString(from)}&toKelompok={Uri.EscapeDataString(to)}&nominal={nominal}&keterangan={Uri.EscapeDataString(ket)}";
        var res = await _apiClient.PostAsync(ep);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal mutasi kas."; return false; }
        StatusMessage = $"Mutasi kas {from} -> {to} berhasil.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> SaveDepositAsync(SetoranKasirRequest req)
    {
        var res = await _apiClient.PostAsync("/api/cash/deposits", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan setoran."; return false; }
        StatusMessage = "Setoran kasir berhasil disimpan.";
        await LoadAsync();
        return true;
    }
}

