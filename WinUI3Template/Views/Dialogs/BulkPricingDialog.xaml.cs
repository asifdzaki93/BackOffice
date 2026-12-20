using System.Collections.ObjectModel;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUI3Template.Infrastructure.Api;
using WinUI3Template.Infrastructure.Api.Models;

namespace WinUI3Template.Views.Dialogs;

public sealed record BulkPricingDisplayRow(
    string KodeBarang,
    string NamaBarang,
    string HrgBeliText,
    string OldText,
    string NewText,
    string DeltaText,
    string MarginText,
    bool IsBelowCost);

public sealed partial class BulkPricingDialog : ContentDialog
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly List<string> _codes;
    private readonly ObservableCollection<BulkPricingDisplayRow> _rows = [];
    public BulkOperationResultDto? AppliedResult { get; private set; }

    public BulkPricingDialog(IKasirApiClient apiClient, List<string> codes)
    {
        _apiClient = apiClient;
        _codes = codes;
        InitializeComponent();

        PreviewList.ItemsSource = _rows;
        SubtitleText.Text = $"{codes.Count} barang dipilih · tidak mengubah Stok/HPP/Tgl Beli Akhir & tercatat di USR_LOG.";
        UpdateExample();
    }

    private string CurrentMode => (ModeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "pct_jual";
    private int CurrentRounding => int.TryParse((RoundingCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var r) ? r : 0;
    private decimal CurrentValue => double.IsNaN(ValueBox.Value) ? 0m : (decimal)ValueBox.Value;

    private bool _previewReady;
    private int _expectedConfirmCount;

    private void ConfirmCountBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (ApplyBtn is null) return;
        ApplyBtn.IsEnabled = _previewReady
            && _expectedConfirmCount > 0
            && string.Equals(ConfirmCountBox.Text?.Trim(), _expectedConfirmCount.ToString(), StringComparison.Ordinal);
    }

    private void ResetConfirmation()
    {
        _previewReady = false;
        _expectedConfirmCount = 0;
        if (ConfirmCountBox is not null)
        {
            ConfirmCountBox.Text = string.Empty;
            ConfirmCountBox.Visibility = Visibility.Collapsed;
        }
        if (ApplyBtn is not null) ApplyBtn.IsEnabled = false;
    }

    private void Formula_Changed(object sender, SelectionChangedEventArgs e)
    {
        ResetConfirmation();
        UpdateExample();
    }

    private void Value_Changed(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        ResetConfirmation();
        UpdateExample();
    }

    private void UpdateExample()
    {
        if (ExampleText is null) return;
        const decimal sampleBeli = 8000m;
        const decimal sampleJual = 10000m;
        var val = CurrentValue;
        decimal raw = CurrentMode switch
        {
            "pct_jual" => sampleJual * (1m + val / 100m),
            "rp_jual" => sampleJual + val,
            "pct_beli" or "set_margin" => sampleBeli * (1m + val / 100m),
            _ => sampleJual
        };
        int round = CurrentRounding;
        if (raw < 0) raw = 0;
        decimal rounded = round > 0 ? Math.Round(raw / round, MidpointRounding.AwayFromZero) * round : Math.Round(raw, 0, MidpointRounding.AwayFromZero);
        decimal delta = rounded - sampleJual;
        string sign = delta >= 0 ? "+" : "";
        ExampleText.Text = $"Simulasi contoh (Hrg Beli Rp 8.000, Hrg Jual Rp 10.000) → Rp {rounded.ToString("N0", IdCulture)} ({sign}Rp {delta.ToString("N0", IdCulture)})";
    }

    private async void Preview_Click(object sender, RoutedEventArgs e)
    {
        PreviewBtn.IsEnabled = false;
        ApplyBtn.IsEnabled = false;
        StatusText.Text = "Menghitung pratinjau...";
        try
        {
            var res = await _apiClient.BulkUpdateItemPricingAsync(new BulkItemPricingRequest
            {
                Codes = _codes,
                Mode = CurrentMode,
                Value = CurrentValue,
                RoundingStep = CurrentRounding,
                PreviewOnly = true
            });

            if (!res.Success || res.Data?.Preview is null)
            {
                StatusText.Text = res.Error ?? "Gagal menghitung pratinjau.";
                return;
            }

            _rows.Clear();
            int belowCost = 0;
            foreach (var p in res.Data.Preview)
            {
                if (p.IsBelowCost) belowCost++;
                string sign = p.DeltaRp >= 0 ? "+" : "";
                _rows.Add(new BulkPricingDisplayRow(
                    p.KodeBarang,
                    p.NamaBarang,
                    $"Rp {p.HrgBeli.ToString("N0", IdCulture)}",
                    $"Rp {p.OldHrgJual.ToString("N0", IdCulture)}",
                    $"Rp {p.NewHrgJual.ToString("N0", IdCulture)}",
                    $"{sign}Rp {p.DeltaRp.ToString("N0", IdCulture)}",
                    $"{p.NewMargin:0.#}%",
                    p.IsBelowCost));
            }

            if (belowCost > 0)
            {
                WarningBar.Title = $"Peringatan: {belowCost} barang akan dijual di bawah Harga Beli!";
                WarningBar.Message = "Baris bergaris bawah merah berisiko rugi. Periksa kembali nilai atau pembulatan sebelum menerapkan.";
                WarningBar.IsOpen = true;
            }
            else
            {
                WarningBar.IsOpen = false;
            }

            _previewReady = _rows.Count > 0;
            _expectedConfirmCount = _rows.Count;
            ConfirmCountBox.Text = string.Empty;
            ConfirmCountBox.PlaceholderText = $"Ketik {_expectedConfirmCount}";
            ConfirmCountBox.Visibility = _previewReady ? Visibility.Visible : Visibility.Collapsed;
            ApplyBtn.IsEnabled = false;
            StatusText.Text = _previewReady
                ? $"Pratinjau siap. Ketik {_expectedConfirmCount} di kotak kanan untuk mengaktifkan Terapkan Perubahan."
                : "Tidak ada barang yang cocok untuk diubah.";
        }
        finally
        {
            PreviewBtn.IsEnabled = true;
        }
    }

    private async void Apply_Click(object sender, RoutedEventArgs e)
    {
        ApplyBtn.IsEnabled = false;
        PreviewBtn.IsEnabled = false;
        StatusText.Text = "Menyimpan perubahan harga & mencatat USR_LOG...";
        try
        {
            var res = await _apiClient.BulkUpdateItemPricingAsync(new BulkItemPricingRequest
            {
                Codes = _codes,
                Mode = CurrentMode,
                Value = CurrentValue,
                RoundingStep = CurrentRounding,
                PreviewOnly = false
            });
            if (!res.Success || res.Data is null)
            {
                StatusText.Text = res.Error ?? "Gagal menyimpan perubahan harga.";
                ApplyBtn.IsEnabled = true;
                return;
            }
            AppliedResult = res.Data;
            Hide();
        }
        finally
        {
            PreviewBtn.IsEnabled = true;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Hide();
}

