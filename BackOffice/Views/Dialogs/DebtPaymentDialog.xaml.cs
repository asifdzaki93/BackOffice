using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using BackOffice.Infrastructure.Api;
using BackOffice.ViewModels.Pages;

namespace BackOffice.Views.Dialogs;

public sealed partial class DebtPaymentDialog : ContentDialog
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly string? _presetNotrans;
    private readonly List<DebtRow> _rows = [];

    private sealed class DebtRow
    {
        public string Notrans { get; set; } = string.Empty;
        public string TglTrans { get; set; } = string.Empty;
        public int SetoranKe { get; set; }
        public string TglJthTempo { get; set; } = string.Empty;
        public decimal JmlHutang { get; set; }
        public decimal Terbayar { get; set; }
        public decimal Kekurangan { get; set; }
        public decimal Bayar { get; set; }
        public NumberBox? PayBox { get; set; }
    }

    public bool SavedSuccessfully { get; private set; }
    public string? ResultMessage { get; private set; }

    public DebtPaymentDialog(
        IKasirApiClient apiClient,
        IEnumerable<FilterOption> suppliers,
        string kasirName,
        string? presetSupplierCode = null,
        string? presetNotrans = null)
    {
        _apiClient = apiClient;
        _presetNotrans = string.IsNullOrWhiteSpace(presetNotrans) ? null : presetNotrans.Trim();
        InitializeComponent();

        KasirBox.Text = kasirName;
        TglBayarPicker.Date = DateTimeOffset.Now;

        var supList = suppliers.Where(s => !string.IsNullOrWhiteSpace(s.Kode)).ToList();
        SupplierCombo.ItemsSource = supList;
        SupplierCombo.SelectedItem = supList.FirstOrDefault(s => string.Equals(s.Kode, presetSupplierCode, StringComparison.OrdinalIgnoreCase)) ?? supList.FirstOrDefault();

        PrimaryButtonClick += OnSaveClick;
        SecondaryButtonClick += OnResetClick;
        Loaded += async (_, _) => await LoadPayablesAsync();
    }

    private async void SupplierCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        await LoadPayablesAsync();
    }

    private async Task LoadPayablesAsync()
    {
        ErrorBar.IsOpen = false;
        _rows.Clear();
        RowsPanel.Children.Clear();

        if (SupplierCombo.SelectedItem is not FilterOption sup || string.IsNullOrWhiteSpace(sup.Kode))
        {
            RecalcTotals();
            return;
        }

        var res = await _apiClient.GetRowsAsync($"/api/purchasing/payables/by-supplier/{Uri.EscapeDataString(sup.Kode)}");
        if (!res.Success || res.Data is null)
        {
            ErrorBar.Message = res.Error ?? "Gagal memuat daftar hutang pemasok.";
            ErrorBar.IsOpen = true;
            RecalcTotals();
            return;
        }

        foreach (var r in res.Data)
        {
            var no = r.GetString("NOTRANS", "");
            if (string.IsNullOrWhiteSpace(no)) continue;
            var tgl = r.GetString("TGL_TRANS", "").Split('T')[0];
            var jth = r.GetString("TGLSETOR", "").Split('T')[0];
            var ke = r.GetInt("SETORANKE");
            var jml = r.GetDecimal("JMLBAYAR");
            var terbayar = r.GetDecimal("JMLTERBAYAR");
            var kurang = r.GetDecimal("KEKURANGAN");
            if (kurang <= 0m) kurang = Math.Max(0m, jml - terbayar);
            if (kurang <= 0m) continue;
            _rows.Add(new DebtRow
            {
                Notrans = no,
                TglTrans = tgl,
                SetoranKe = ke,
                TglJthTempo = jth,
                JmlHutang = jml,
                Terbayar = terbayar,
                Kekurangan = kurang,
                Bayar = _presetNotrans is not null && string.Equals(no, _presetNotrans, StringComparison.OrdinalIgnoreCase) ? kurang : 0m
            });
        }

        RebuildRows();
        RecalcTotals();
    }

    private void RebuildRows()
    {
        RowsPanel.Children.Clear();
        if (_rows.Count == 0)
        {
            RowsPanel.Children.Add(new TextBlock
            {
                Text = "Tidak ada hutang/cicilan yang belum lunas untuk pemasok ini.",
                Opacity = 0.7,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 24, 0, 0)
            });
            return;
        }

        for (int i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            var payBox = new NumberBox
            {
                Minimum = 0,
                Maximum = (double)row.Kekurangan,
                Value = (double)row.Bayar,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden
            };
            payBox.ValueChanged += (_, _) =>
            {
                row.Bayar = double.IsNaN(payBox.Value) ? 0m : Math.Clamp((decimal)payBox.Value, 0m, row.Kekurangan);
                RecalcTotals();
            };
            row.PayBox = payBox;

            var fullBtn = new Button { Content = "Lunas", Padding = new Thickness(6, 3, 6, 3), FontSize = 11 };
            fullBtn.Click += (_, _) =>
            {
                row.Bayar = row.Kekurangan;
                payBox.Value = (double)row.Kekurangan;
                RecalcTotals();
            };

            var grid = new Grid { ColumnSpacing = 6, Padding = new Thickness(6, 3, 6, 3) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(128) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });

            grid.Children.Add(new TextBlock { Text = (i + 1).ToString(), FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.7 });
            var c1 = new TextBlock { Text = row.Notrans, FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(c1, 1); grid.Children.Add(c1);
            var c2 = new TextBlock { Text = row.TglTrans, FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(c2, 2); grid.Children.Add(c2);
            var c3 = new TextBlock { Text = row.SetoranKe.ToString(), FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(c3, 3); grid.Children.Add(c3);
            var c4 = new TextBlock { Text = $"Rp {row.JmlHutang.ToString("N0", IdCulture)}", FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(c4, 4); grid.Children.Add(c4);
            var c5 = new TextBlock { Text = row.TglJthTempo, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(c5, 5); grid.Children.Add(c5);
            var c6 = new TextBlock { Text = $"Rp {row.Terbayar.ToString("N0", IdCulture)}", FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(c6, 6); grid.Children.Add(c6);
            var c7 = new TextBlock { Text = $"Rp {row.Kekurangan.ToString("N0", IdCulture)}", FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(c7, 7); grid.Children.Add(c7);
            Grid.SetColumn(payBox, 8); grid.Children.Add(payBox);
            Grid.SetColumn(fullBtn, 9); grid.Children.Add(fullBtn);

            RowsPanel.Children.Add(grid);
        }
    }

    private void PayAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in _rows)
        {
            r.Bayar = r.Kekurangan;
            if (r.PayBox is not null) r.PayBox.Value = (double)r.Kekurangan;
        }
        RecalcTotals();
    }

    private void OnResetClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        foreach (var r in _rows)
        {
            r.Bayar = 0m;
            if (r.PayBox is not null) r.PayBox.Value = 0;
        }
        RecalcTotals();
    }

    private void RecalcTotals()
    {
        decimal totHutang = _rows.Sum(r => r.Kekurangan);
        decimal totBayar = _rows.Sum(r => r.Bayar);
        decimal sisa = Math.Max(0m, totHutang - totBayar);
        TotalHutangText.Text = $"Rp {totHutang.ToString("N0", IdCulture)}";
        TotalBayarText.Text = $"Rp {totBayar.ToString("N0", IdCulture)}";
        SisaHutangText.Text = $"Rp {sisa.ToString("N0", IdCulture)}";
    }

    private async void OnSaveClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var def = args.GetDeferral();
        try
        {
            ErrorBar.IsOpen = false;
            var toPay = _rows.Where(r => r.Bayar > 0m).ToList();
            if (toPay.Count == 0)
            {
                ErrorBar.Message = "Isi minimal satu nominal pembayaran > 0.";
                ErrorBar.IsOpen = true;
                args.Cancel = true;
                return;
            }
            var cara = (CaraBayarCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Tunai";
            var res = await _apiClient.PostAsync("/api/purchasing/payables/batch-pay", new
            {
                items = toPay.Select(r => new
                {
                    notrans = r.Notrans,
                    setoranKe = r.SetoranKe,
                    jmlBayar = r.Bayar,
                    potongan = 0m,
                    keterangan = $"Pelunasan ({cara}) - {KasirBox.Text}"
                }).ToList()
            });
            if (!res.Success)
            {
                ErrorBar.Message = res.Error ?? "Gagal menyimpan pembayaran hutang.";
                ErrorBar.IsOpen = true;
                args.Cancel = true;
                return;
            }
            ResultMessage = $"Pembayaran {toPay.Count} cicilan/faktur (Rp {toPay.Sum(x => x.Bayar):N0}) berhasil disimpan.";
            SavedSuccessfully = true;
        }
        finally
        {
            def.Complete();
        }
    }
}

