using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.Views.Dialogs;

public sealed class DepositDenomRow(string jenis, decimal nominal) : INotifyPropertyChanged
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    public string Jenis { get; } = jenis;
    public decimal Nominal { get; } = nominal;
    public string Label => $"{(Jenis == "LOGAM" ? "Koin" : "Kertas")} Rp {Nominal.ToString("N0", IdCulture)}";

    private int _count;
    public int Count
    {
        get => _count;
        set
        {
            if (_count != value)
            {
                _count = Math.Max(0, value);
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Count)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CountDouble)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SubtotalText)));
            }
        }
    }

    public double CountDouble
    {
        get => _count;
        set => Count = double.IsNaN(value) ? 0 : (int)Math.Max(0, value);
    }

    public decimal Subtotal => Nominal * Count;
    public string SubtotalText => $"Rp {Subtotal.ToString("N0", IdCulture)}";
    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed partial class FinanceDepositDialog : ContentDialog
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly string? _activeNotrans;

    public ObservableCollection<DepositDenomRow> DenomRows { get; } =
    [
        new("KERTAS", 100000m),
        new("KERTAS", 50000m),
        new("KERTAS", 20000m),
        new("KERTAS", 10000m),
        new("KERTAS", 5000m),
        new("KERTAS", 2000m),
        new("KERTAS", 1000m),
        new("LOGAM", 500m)
    ];

    public SetoranKasirRequest? ResultRequest { get; private set; }

    public FinanceDepositDialog(
        string? activeNotrans = null,
        decimal saldoAwal = 0m,
        decimal transTunai = 0m,
        decimal serverKeluar = 0m)
    {
        _activeNotrans = activeNotrans;
        InitializeComponent();

        ShiftMetaText.Text = string.IsNullOrWhiteSpace(activeNotrans)
            ? "Setoran Kasir Baru (Manual)"
            : $"Tutup Shift Aktif: {activeNotrans}";
        Title = string.IsNullOrWhiteSpace(activeNotrans)
            ? "Setoran Kasir Baru"
            : $"Tutup Shift — {activeNotrans}";

        SaldoAwalBox.Value = (double)saldoAwal;
        TransTunaiBox.Value = (double)transTunai;
        TotalKeluarBox.Value = (double)serverKeluar;
        RecalcTotals();
    }

    private void Denom_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (sender.Tag is DepositDenomRow row && !double.IsNaN(args.NewValue))
            row.Count = (int)Math.Max(0, args.NewValue);
        RecalcTotals();
    }

    private void Summary_Changed(NumberBox sender, NumberBoxValueChangedEventArgs args) => RecalcTotals();

    private void RecalcTotals()
    {
        if (DenomTotalText is null || ExpectedText is null || NetSetorText is null || SelisihText is null) return;
        decimal denomTotal = DenomRows.Sum(r => r.Subtotal);
        decimal saldoAwal = double.IsNaN(SaldoAwalBox.Value) ? 0m : (decimal)SaldoAwalBox.Value;
        decimal transTunai = double.IsNaN(TransTunaiBox.Value) ? 0m : (decimal)TransTunaiBox.Value;
        decimal keluar = double.IsNaN(TotalKeluarBox.Value) ? 0m : (decimal)TotalKeluarBox.Value;
        decimal extraTunai = double.IsNaN(ExtraTunaiBox.Value) ? 0m : (decimal)ExtraTunaiBox.Value;

        // Rumus Tunggal Setoran Kasir:
        // Target Kas Laci = Saldo Awal + Penjualan Tunai Sistem - Pengeluaran Kasir
        // Uang Fisik Disetor (JML_SETOR) = Total Pecahan + Tambahan Tunai Lain
        // Selisih = Uang Fisik Disetor - Target Kas Laci
        decimal fisikTotal = denomTotal + extraTunai;
        decimal expected = saldoAwal + transTunai - keluar;
        decimal selisih = fisikTotal - expected;

        DenomTotalText.Text = $"Rp {denomTotal.ToString("N0", IdCulture)}";
        ExpectedText.Text = $"Rp {expected.ToString("N0", IdCulture)}";
        NetSetorText.Text = $"Rp {fisikTotal.ToString("N0", IdCulture)}";
        SelisihText.Text = selisih == 0m
            ? "Pas (Rp 0)"
            : selisih > 0m
                ? $"Lebih +Rp {selisih.ToString("N0", IdCulture)}"
                : $"Kurang -Rp {Math.Abs(selisih).ToString("N0", IdCulture)}";
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        decimal denomTotal = DenomRows.Sum(r => r.Subtotal);
        decimal extraTunai = double.IsNaN(ExtraTunaiBox.Value) ? 0m : (decimal)ExtraTunaiBox.Value;
        decimal keluar = double.IsNaN(TotalKeluarBox.Value) ? 0m : (decimal)TotalKeluarBox.Value;
        var catatan = CatatanBox.Text?.Trim() ?? string.Empty;

        if ((extraTunai > 0m || keluar > 0m) && string.IsNullOrWhiteSpace(catatan))
        {
            ErrorText.Text = "Catatan wajib diisi bila terdapat Tambahan Tunai Lain atau Pengeluaran Kasir.";
            ErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
            return;
        }
        ErrorText.Visibility = Visibility.Collapsed;

        var denoms = DenomRows
            .Where(r => r.Count > 0)
            .Select(r => new SetoranDenomItem { Jenis = r.Jenis, Nominal = r.Nominal, Jml = r.Count })
            .ToList();
        if (extraTunai > 0m)
            denoms.Add(new SetoranDenomItem { Jenis = "Tunai", Nominal = extraTunai, Jml = 1, Keterangan = catatan });
        if (keluar > 0m)
            denoms.Add(new SetoranDenomItem { Jenis = "Keluar", Nominal = keluar, Jml = 1, Keterangan = catatan });

        ResultRequest = new SetoranKasirRequest
        {
            Notrans = _activeNotrans,
            SaldoAwal = double.IsNaN(SaldoAwalBox.Value) ? 0m : (decimal)SaldoAwalBox.Value,
            JmlTransTunai = double.IsNaN(TransTunaiBox.Value) ? 0m : (decimal)TransTunaiBox.Value,
            JmlSetor = denomTotal + extraTunai,
            Catatan = catatan,
            Keterangan = catatan,
            Denominations = denoms
        };
    }
}

