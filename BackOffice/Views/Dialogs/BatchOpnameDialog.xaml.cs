using System.Collections.ObjectModel;
using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using Windows.System;

namespace BackOffice.Views.Dialogs;

public sealed class OpnameDraftRow(string kodeBarang, string namaBarang, decimal stokSistem, decimal stokFisik) : INotifyPropertyChanged
{
    public string KodeBarang { get; } = kodeBarang;
    public string NamaBarang { get; } = namaBarang;
    public decimal StokSistem { get; } = stokSistem;
    public string StokSistemText => $"{StokSistem:N0}";

    private decimal _stokFisik = stokFisik;
    public decimal StokFisik
    {
        get => _stokFisik;
        set
        {
            if (_stokFisik != value)
            {
                _stokFisik = Math.Max(0m, value);
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StokFisik)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StokFisikDouble)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelisihText)));
            }
        }
    }

    public double StokFisikDouble
    {
        get => (double)_stokFisik;
        set => StokFisik = double.IsNaN(value) ? 0m : (decimal)Math.Max(0, value);
    }

    public string SelisihText
    {
        get
        {
            var diff = StokFisik - StokSistem;
            return diff == 0 ? "0" : diff > 0 ? $"+{diff:N0}" : $"{diff:N0}";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed partial class BatchOpnameDialog : ContentDialog
{
    private readonly IKasirApiClient _apiClient;
    public ObservableCollection<OpnameDraftRow> Rows { get; } = [];
    public StockAdjustmentRequest? ResultRequest { get; private set; }

    public BatchOpnameDialog(IKasirApiClient apiClient, string defaultGudang = "GD01", IEnumerable<OpnameDraftRow>? prefillRows = null, string? defaultKeterangan = null)
    {
        _apiClient = apiClient;
        InitializeComponent();
        GudangBox.Text = string.IsNullOrWhiteSpace(defaultGudang) ? "GD01" : defaultGudang;
        if (!string.IsNullOrWhiteSpace(defaultKeterangan))
            KeteranganBox.Text = defaultKeterangan.Trim();

        if (prefillRows is not null)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in prefillRows)
            {
                if (string.IsNullOrWhiteSpace(row.KodeBarang) || !seen.Add(row.KodeBarang.Trim()))
                    continue;
                Rows.Add(row);
            }
            UpdateSummary();
        }

        Opened += (_, _) => BarcodeBox.Focus(FocusState.Programmatic);
    }

    private async void ScanAdd_Click(object sender, RoutedEventArgs e) => await AddByCodeAsync();

    private async void BarcodeBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            await AddByCodeAsync();
        }
    }

    private async Task AddByCodeAsync()
    {
        try
        {
            ErrorText.Visibility = Visibility.Collapsed;
            var code = BarcodeBox.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(code)) return;

            var res = await _apiClient.ScanItemAsync(code);
            if (!res.Success || res.Data is null)
            {
                ErrorText.Text = res.Error ?? $"Barang '{code}' tidak ditemukan.";
                ErrorText.Visibility = Visibility.Visible;
                BarcodeBox.SelectAll();
                return;
            }

            var item = res.Data;
            var existing = Rows.FirstOrDefault(r => string.Equals(r.KodeBarang, item.KodeBarang, StringComparison.OrdinalIgnoreCase));
            bool quickPlusOne = ScanModeCombo.SelectedIndex == 0;
            if (existing is not null)
            {
                if (quickPlusOne) existing.StokFisik += 1m;
            }
            else
            {
                Rows.Insert(0, new OpnameDraftRow(item.KodeBarang, item.NamaBarang, item.StokAkhir, quickPlusOne ? 1m : item.StokAkhir));
            }
            BarcodeBox.Text = string.Empty;
            BarcodeBox.Focus(FocusState.Programmatic);
            UpdateSummary();
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "BatchOpnameDialog.AddByCodeAsync failed");
            ErrorText.Text = ex.Message;
            ErrorText.Visibility = Visibility.Visible;
        }
    }

    private void FisikBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (sender.Tag is OpnameDraftRow row && !double.IsNaN(args.NewValue))
            row.StokFisik = (decimal)Math.Max(0, args.NewValue);
        UpdateSummary();
    }

    private void RemoveRow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: OpnameDraftRow row })
        {
            Rows.Remove(row);
            UpdateSummary();
        }
    }

    private void UpdateSummary()
    {
        int changed = Rows.Count(r => r.StokFisik != r.StokSistem);
        SummaryText.Text = $"{Rows.Count} barang dalam daftar opname · {changed} barang memiliki selisih stok.";
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (Rows.Count == 0)
        {
            ErrorText.Text = "Tambahkan minimal 1 barang sebelum menyimpan opname.";
            ErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
            return;
        }

        ResultRequest = new StockAdjustmentRequest
        {
            KodeGudang = string.IsNullOrWhiteSpace(GudangBox.Text) ? "GD01" : GudangBox.Text.Trim(),
            Keterangan = string.IsNullOrWhiteSpace(KeteranganBox.Text) ? "Stok Opname Batch" : KeteranganBox.Text.Trim(),
            Items = Rows.Select(r => new StockAdjustmentItem { KodeBarang = r.KodeBarang, StokFisik = r.StokFisik }).ToList()
        };
    }
}

