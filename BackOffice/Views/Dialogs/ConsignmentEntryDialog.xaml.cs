using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;

namespace BackOffice.Views.Dialogs;

public sealed partial class ConsignmentEntryDialog : ContentDialog
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private static readonly Regex QtyPrefixRegex = new(@"^\s*(\d+(?:[.,]\d+)?)\s*\*\s*(.+)$", RegexOptions.Compiled);

    private readonly IKasirApiClient _apiClient;
    private readonly List<ConsignmentLine> _lines = [];

    private sealed class ConsignmentLine
    {
        public string KodeBarang { get; set; } = string.Empty;
        public string NamaBarang { get; set; } = string.Empty;
        public string Satuan { get; set; } = "PCS";
        public decimal HargaBeli { get; set; }
        public decimal? HargaJual { get; set; }
        public decimal Qty { get; set; } = 1m;
        public decimal Stok { get; set; }
        public NumberBox? PriceBox { get; set; }
        public NumberBox? QtyBox { get; set; }
        public TextBlock? SubtotalBlock { get; set; }
    }

    public bool IsReturnMode => ModeCombo.SelectedIndex == 1;
    public string? ResultMessage { get; private set; }
    public bool SavedSuccessfully { get; private set; }

    public ConsignmentEntryDialog(
        IKasirApiClient apiClient,
        IEnumerable<FilterOption> suppliers,
        IEnumerable<FilterOption> warehouses,
        bool startInReturnMode = false,
        string? presetSupplierCode = null,
        string? presetItemCode = null)
    {
        _apiClient = apiClient;
        InitializeComponent();

        TglPicker.Date = DateTimeOffset.Now;
        var supList = suppliers.Where(s => !string.IsNullOrWhiteSpace(s.Kode)).ToList();
        SupplierCombo.ItemsSource = supList;
        SupplierCombo.SelectedItem = supList.FirstOrDefault(s => string.Equals(s.Kode, presetSupplierCode, StringComparison.OrdinalIgnoreCase)) ?? supList.FirstOrDefault();

        var whList = warehouses.ToList();
        if (whList.Count == 0) whList.Add(new FilterOption("GD01", "Gudang Utama"));
        WarehouseCombo.ItemsSource = whList;
        WarehouseCombo.SelectedIndex = 0;

        ModeCombo.SelectedIndex = startInReturnMode ? 1 : 0;
        UpdateTitle();

        PrimaryButtonClick += OnPrimarySaveClick;
        SecondaryButtonClick += OnClearClick;
        if (!string.IsNullOrWhiteSpace(presetItemCode))
        {
            Loaded += async (_, _) =>
            {
                ScanBox.Text = presetItemCode;
                await AddByScanAsync();
            };
        }
    }

    private void ModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateTitle();

    private void UpdateTitle()
    {
        Title = IsReturnMode ? "Retur / Ambil Barang Konsinyasi" : "Penerimaan Barang Konsinyasi";
    }

    private async void ScanBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != global::Windows.System.VirtualKey.Enter) return;
        e.Handled = true;
        await AddByScanAsync();
    }

    private async Task AddByScanAsync()
    {
        ErrorBar.IsOpen = false;
        var raw = (ScanBox.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(raw)) return;

        decimal qty = 1m;
        string code = raw;
        var m = QtyPrefixRegex.Match(raw);
        if (m.Success && decimal.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedQty) && parsedQty > 0m)
        {
            qty = parsedQty;
            code = m.Groups[2].Value.Trim();
        }

        var res = await _apiClient.ScanItemAsync(code);
        if (!res.Success || res.Data is null)
        {
            ErrorBar.Message = res.Error ?? $"Barang '{code}' tidak ditemukan.";
            ErrorBar.IsOpen = true;
            return;
        }
        AddOrMerge(res.Data, qty);
        ScanBox.Text = string.Empty;
        ScanBox.Focus(FocusState.Programmatic);
    }

    private void AddOrMerge(ScannedItemDto item, decimal qty)
    {
        var existing = _lines.FirstOrDefault(x => string.Equals(x.KodeBarang, item.KodeBarang, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            existing.Qty += Math.Max(0.01m, qty);
            if (existing.QtyBox is not null) existing.QtyBox.Value = (double)existing.Qty;
            RecalcTotals();
            return;
        }

        _lines.Add(new ConsignmentLine
        {
            KodeBarang = item.KodeBarang,
            NamaBarang = item.NamaBarang,
            Satuan = string.IsNullOrWhiteSpace(item.SatuanDasar) ? "PCS" : item.SatuanDasar,
            HargaBeli = item.HrgBeli,
            HargaJual = item.HrgJualDasar > 0m ? item.HrgJualDasar : null,
            Qty = Math.Max(0.01m, qty),
            Stok = item.StokAkhir
        });
        RebuildRows();
        RecalcTotals();
    }

    private void RebuildRows()
    {
        ItemsPanel.Children.Clear();
        for (int i = 0; i < _lines.Count; i++)
        {
            var ln = _lines[i];
            var idxTxt = new TextBlock { Text = (i + 1).ToString(), FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.7 };
            var kdTxt = new TextBlock { Text = ln.KodeBarang, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            var nmTxt = new TextBlock { Text = ln.NamaBarang, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            var satTxt = new TextBlock { Text = ln.Satuan, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

            var priceBox = new NumberBox { Minimum = 0, Value = (double)ln.HargaBeli, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden, IsEnabled = !IsReturnMode };
            priceBox.ValueChanged += (_, _) =>
            {
                ln.HargaBeli = double.IsNaN(priceBox.Value) ? 0m : Math.Max(0m, (decimal)priceBox.Value);
                RecalcTotals();
            };

            var qtyBox = new NumberBox { Minimum = 0.01, Value = (double)ln.Qty, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden };
            qtyBox.ValueChanged += (_, _) =>
            {
                ln.Qty = double.IsNaN(qtyBox.Value) ? 1m : Math.Max(0.01m, (decimal)qtyBox.Value);
                RecalcTotals();
            };

            var subTxt = new TextBlock { FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var stokTxt = new TextBlock { Text = $"{ln.Stok:0.##}", FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.7 };

            var delBtn = new Button
            {
                Padding = new Thickness(5),
                Content = new FontIcon
                {
                    Glyph = "\uE74D",
                    FontSize = 12,
                    Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 229, 57, 53)),
                    FontFamily = Application.Current.Resources["SymbolThemeFontFamily"] as FontFamily
                }
            };
            delBtn.Click += (_, _) =>
            {
                _lines.Remove(ln);
                RebuildRows();
                RecalcTotals();
            };

            ln.PriceBox = priceBox;
            ln.QtyBox = qtyBox;
            ln.SubtotalBlock = subTxt;

            var grid = new Grid { ColumnSpacing = 8, Padding = new Thickness(6, 3, 6, 3) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(74) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });

            grid.Children.Add(idxTxt);
            Grid.SetColumn(kdTxt, 1); grid.Children.Add(kdTxt);
            Grid.SetColumn(nmTxt, 2); grid.Children.Add(nmTxt);
            Grid.SetColumn(satTxt, 3); grid.Children.Add(satTxt);
            Grid.SetColumn(priceBox, 4); grid.Children.Add(priceBox);
            Grid.SetColumn(qtyBox, 5); grid.Children.Add(qtyBox);
            Grid.SetColumn(subTxt, 6); grid.Children.Add(subTxt);
            Grid.SetColumn(stokTxt, 7); grid.Children.Add(stokTxt);
            Grid.SetColumn(delBtn, 8); grid.Children.Add(delBtn);

            ItemsPanel.Children.Add(grid);
        }
    }

    private void RecalcTotals()
    {
        decimal total = 0m;
        decimal qtySum = 0m;
        foreach (var ln in _lines)
        {
            var sub = ln.Qty * ln.HargaBeli;
            if (ln.SubtotalBlock is not null)
                ln.SubtotalBlock.Text = $"Rp {sub.ToString("N0", IdCulture)}";
            total += sub;
            qtySum += ln.Qty;
        }
        CountText.Text = $"{_lines.Count} Item · {qtySum:0.##} Qty";
        TotalText.Text = $"Rp {total.ToString("N0", IdCulture)}";
    }

    private async void SearchItem_Click(object sender, RoutedEventArgs e)
    {
        var q = ScanBox.Text?.Trim() ?? string.Empty;
        var res = await _apiClient.GetRowsAsync($"/api/master/items?limit=20&q={Uri.EscapeDataString(q)}");
        if (!res.Success || res.Data is null || res.Data.Count == 0)
        {
            ErrorBar.Message = "Tidak ada barang yang cocok dengan pencarian.";
            ErrorBar.IsOpen = true;
            return;
        }
        var first = res.Data[0];
        var kd = first.GetString("KODE_BARANG", "");
        if (string.IsNullOrWhiteSpace(kd)) kd = first.GetString("kodeBarang", "");
        if (string.IsNullOrWhiteSpace(kd)) return;
        var scan = await _apiClient.ScanItemAsync(kd);
        if (scan.Success && scan.Data is not null) AddOrMerge(scan.Data, 1m);
        ScanBox.Text = string.Empty;
    }

    private void OnClearClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        _lines.Clear();
        KetBox.Text = string.Empty;
        ScanBox.Text = string.Empty;
        ErrorBar.IsOpen = false;
        RebuildRows();
        RecalcTotals();
    }

    private async void OnPrimarySaveClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var def = args.GetDeferral();
        try
        {
            ErrorBar.IsOpen = false;
            var sup = SupplierCombo.SelectedItem as FilterOption;
            var wh = WarehouseCombo.SelectedItem as FilterOption;
            if (sup is null || string.IsNullOrWhiteSpace(sup.Kode))
            {
                ErrorBar.Message = "Pemasok wajib dipilih.";
                ErrorBar.IsOpen = true;
                args.Cancel = true;
                return;
            }
            if (_lines.Count == 0)
            {
                ErrorBar.Message = "Daftar barang konsinyasi masih kosong.";
                ErrorBar.IsOpen = true;
                args.Cancel = true;
                return;
            }

            if (IsReturnMode)
            {
                var r = await _apiClient.PostAsync("/api/purchasing/consignments/return", new
                {
                    kodePemasok = sup.Kode,
                    kodeGudang = wh?.Kode ?? "GD01",
                    keterangan = string.IsNullOrWhiteSpace(KetBox.Text) ? null : KetBox.Text.Trim(),
                    items = _lines.Select(l => new { kodeBarang = l.KodeBarang, qty = l.Qty }).ToList()
                });
                if (!r.Success)
                {
                    ErrorBar.Message = r.Error ?? "Gagal menyimpan retur/ambil konsinyasi.";
                    ErrorBar.IsOpen = true;
                    args.Cancel = true;
                    return;
                }
                ResultMessage = $"Retur/ambil konsinyasi {_lines.Count} item ke {sup.Nama} berhasil disimpan.";
            }
            else
            {
                var r = await _apiClient.PostAsync("/api/purchasing/consignments/receive", new
                {
                    kodePemasok = sup.Kode,
                    kodeGudang = wh?.Kode ?? "GD01",
                    keterangan = string.IsNullOrWhiteSpace(KetBox.Text) ? null : KetBox.Text.Trim(),
                    updateHarga = true,
                    items = _lines.Select(l => new { kodeBarang = l.KodeBarang, qty = l.Qty, hargaBeli = l.HargaBeli, hargaJual = l.HargaJual }).ToList()
                });
                if (!r.Success)
                {
                    ErrorBar.Message = r.Error ?? "Gagal menyimpan penerimaan konsinyasi.";
                    ErrorBar.IsOpen = true;
                    args.Cancel = true;
                    return;
                }
                ResultMessage = $"Penerimaan konsinyasi {_lines.Count} item dari {sup.Nama} berhasil disimpan.";
            }
            SavedSuccessfully = true;
        }
        finally
        {
            def.Complete();
        }
    }
}

