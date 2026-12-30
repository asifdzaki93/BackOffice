using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.Views.Dialogs;

public sealed partial class PromoTypeEditorDialog : ContentDialog
{
    public string PromoKind { get; private set; } = "qty";
    public PromoQtyRequest? QtyRequest { get; private set; }
    public object? PayloadObject { get; private set; }

    private readonly Func<Task<string?>>? _fetchNextPromoCode;
    private string? _cachedNextPromoCode;

    public PromoTypeEditorDialog(Func<Task<string?>>? fetchNextPromoCode = null)
    {
        _fetchNextPromoCode = fetchNextPromoCode;
        InitializeComponent();
        StartDatePicker.Date = DateTimeOffset.Now;
        EndDatePicker.Date = DateTimeOffset.Now.AddDays(30);
    }

    private async void TypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SecondaryKeyBox is null || KeyBox is null || ThresholdBox is null) return;
        PromoKind = (TypeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "qty";
        SecondaryKeyBox.IsEnabled = PromoKind == "bonus";
        KeyBox.Header = PromoKind is "promo" or "total" ? "Kode Promo (otomatis PRyyyyMM#####)" : "Kode Barang *";
        ThresholdBox.Header = PromoKind == "total" ? "Min. Total Belanja (Rp)" : "Min. Qty";

        if (PromoKind is "promo" or "total" && _fetchNextPromoCode is not null && string.IsNullOrWhiteSpace(KeyBox.Text))
        {
            if (string.IsNullOrWhiteSpace(_cachedNextPromoCode))
            {
                try { _cachedNextPromoCode = await _fetchNextPromoCode(); } catch { }
            }
            if (!string.IsNullOrWhiteSpace(_cachedNextPromoCode) && string.IsNullOrWhiteSpace(KeyBox.Text))
                KeyBox.Text = _cachedNextPromoCode;
        }
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var key = KeyBox.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(key))
        {
            ErrorText.Text = "Kode barang / nama promo wajib diisi.";
            ErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
            return;
        }
        ErrorText.Visibility = Visibility.Collapsed;

        var op = (OperatorCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? ">=";
        var jenis = (DiscountTypeCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "PERSENTASE";
        var thr = double.IsNaN(ThresholdBox.Value) ? 0m : (decimal)ThresholdBox.Value;
        var val = double.IsNaN(ValueBox.Value) ? 0m : (decimal)ValueBox.Value;
        var dari = (StartDatePicker.Date ?? DateTimeOffset.Now).Date;
        var sampai = (EndDatePicker.Date ?? DateTimeOffset.Now.AddDays(30)).Date;
        if (sampai < dari)
        {
            ErrorText.Text = "Tanggal berakhir tidak boleh lebih awal dari tanggal mulai.";
            ErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
            return;
        }
        var jamDari = string.IsNullOrWhiteSpace(StartTimeBox.Text) ? "00:00:00" : StartTimeBox.Text.Trim();
        var jamSampai = string.IsNullOrWhiteSpace(EndTimeBox.Text) ? "23:59:59" : EndTimeBox.Text.Trim();

        if (PromoKind == "qty")
        {
            QtyRequest = new PromoQtyRequest
            {
                KodeBarang = key,
                Operator = op,
                Jumlah = Math.Max(1m, thr),
                JenisDiskon = jenis,
                PotonganPersen = jenis == "PERSENTASE" ? val.ToString("0.##") : "0",
                PotonganRp = jenis == "POTONGAN_RP" ? val : 0m,
                HargaSatuan = jenis == "HARGA_SATUAN" ? val : 0m,
                JenisPeriode = "Per Tanggal",
                DariTgl = dari,
                SampaiTgl = sampai,
                DariJam = jamDari,
                SampaiJam = jamSampai,
                Status = 1
            };
            PayloadObject = QtyRequest;
        }
        else if (PromoKind == "bonus")
        {
            var bonusCode = SecondaryKeyBox.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(bonusCode))
            {
                ErrorText.Text = "Kode barang bonus wajib diisi.";
                ErrorText.Visibility = Visibility.Visible;
                args.Cancel = true;
                return;
            }
            PayloadObject = new
            {
                kodeBarang = key,
                jumlah = Math.Max(1m, thr),
                kodeBonus = bonusCode,
                jmlBonus = Math.Max(1m, val),
                jenisPeriode = "SELALU",
                dariTgl = dari,
                sampaiTgl = sampai,
                status = 1
            };
        }
        else
        {
            PayloadObject = new
            {
                namaPromo = key,
                minTotal = thr,
                jenisDiskon = jenis,
                potonganPersen = jenis == "PERSENTASE" ? val : (decimal?)null,
                potonganRp = jenis == "POTONGAN_RP" ? val : 0m,
                hargaSatuan = jenis == "HARGA_SATUAN" ? val : 0m,
                jenisPeriode = "SELALU",
                dariTgl = dari,
                sampaiTgl = sampai,
                dariJam = jamDari,
                sampaiJam = jamSampai,
                status = 1
            };
        }
    }
}

