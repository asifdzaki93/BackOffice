using System.Collections.ObjectModel;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;
using Windows.System;

namespace BackOffice.Views.Dialogs;

public sealed class BundleDraftRow(string kodeBarang, string namaBarang, string satuan, decimal jml, decimal hrgBeli, decimal stok)
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    public string KodeBarang { get; } = kodeBarang;
    public string NamaBarang { get; } = namaBarang;
    public string Satuan { get; } = satuan;
    public decimal Jml { get; set; } = jml;
    public double JmlDouble
    {
        get => (double)Jml;
        set { if (!double.IsNaN(value) && value > 0) Jml = (decimal)value; }
    }
    public decimal HrgBeli { get; } = hrgBeli;
    public decimal Stok { get; } = stok;
    public string MetaText => $"{KodeBarang} · Stok {Stok:N0} {Satuan} · Est. HPP Rp {Math.Round(Jml * HrgBeli, 2).ToString("N0", IdCulture)}";
}

public sealed partial class BundleEditorDialog : ContentDialog
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly ItemDto _parent;
    private readonly Func<string, Task<List<ItemDto>>> _searchFunc;

    public ObservableCollection<BundleDraftRow> DraftRows { get; } = [];
    public ObservableCollection<ItemDto> SearchHits { get; } = [];

    public bool SyncHpp => SyncHppCheck.IsChecked == true;
    public List<BundleComponentRequest> BuildComponentsRequest() =>
        DraftRows.Select(d => new BundleComponentRequest { KodeBarang = d.KodeBarang, Jml = d.Jml }).ToList();

    public BundleEditorDialog(
        ItemDto parent,
        IEnumerable<BundleComponentPreviewItem> existingComponents,
        Func<string, Task<List<ItemDto>>> searchFunc)
    {
        _parent = parent;
        _searchFunc = searchFunc;
        InitializeComponent();

        HeaderText.Text = $"Paket: {parent.NamaBarang} ({parent.KodeBarang}) · HPP Tersimpan: Rp {(parent.Hpp > 0 ? parent.Hpp : parent.HrgBeli).ToString("N0", IdCulture)}";
        foreach (var c in existingComponents)
            DraftRows.Add(new BundleDraftRow(c.KodeBarang, c.NamaBarang, c.Satuan, c.Jml, c.HrgBeli, c.Stok));

        RecalcSummary();
    }

    private void RecalcSummary()
    {
        EmptyHintText.Visibility = DraftRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        decimal totalHpp = 0m;
        int? minPkg = null;
        string? bottleneck = null;

        foreach (var row in DraftRows)
        {
            totalHpp += Math.Round(row.Jml * row.HrgBeli, 2);
            int maxPkg = row.Jml > 0 ? (int)Math.Floor(Math.Max(0m, row.Stok) / row.Jml) : 0;
            if (minPkg is null || maxPkg < minPkg.Value) { minPkg = maxPkg; bottleneck = row.NamaBarang; }
        }

        decimal estProfit = _parent.HrgJual - totalHpp;
        decimal estMargin = totalHpp > 0 ? Math.Round(estProfit / totalHpp * 100m, 1) : 0m;
        int effPkg = DraftRows.Count > 0 ? (minPkg ?? 0) : 0;
        SummaryText.Text = $"Total Est. HPP: Rp {totalHpp.ToString("N0", IdCulture)}  |  Harga Jual: Rp {_parent.HrgJual.ToString("N0", IdCulture)}\n" +
                           $"Est. Laba: Rp {estProfit.ToString("N0", IdCulture)} ({estMargin:0.#}%)  |  Kapasitas Rakit Maks.: {effPkg:N0} paket" +
                           (string.IsNullOrWhiteSpace(bottleneck) ? "" : $" (batas: {bottleneck})");
    }

    private void QtyBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (sender.Tag is BundleDraftRow row && !double.IsNaN(args.NewValue) && args.NewValue > 0)
        {
            row.Jml = (decimal)args.NewValue;
            RecalcSummary();
        }
    }

    private void RemoveRow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: BundleDraftRow row })
        {
            DraftRows.Remove(row);
            RecalcSummary();
        }
    }

    private async void SearchBtn_Click(object sender, RoutedEventArgs e)
    {
        try { await DoSearchAsync(); }
        catch (Exception ex) { Serilog.Log.Error(ex, "BundleEditorDialog.SearchBtn_Click failed"); }
    }

    private async void SearchBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            await DoSearchAsync();
        }
    }

    private async Task DoSearchAsync()
    {
        try
        {
            var q = SearchBox.Text?.Trim() ?? string.Empty;
            SearchHits.Clear();
            WarningBar.IsOpen = false;
            if (q.Length < 2)
            {
                SearchResultsList.Visibility = Visibility.Collapsed;
                return;
            }

            var hits = await _searchFunc(q);
            var existingCodes = DraftRows.Select(d => d.KodeBarang).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var it in hits)
            {
                if (string.Equals(it.KodeBarang, _parent.KodeBarang, StringComparison.OrdinalIgnoreCase)) continue;
                if (existingCodes.Contains(it.KodeBarang)) continue;
                SearchHits.Add(it);
            }
            SearchResultsList.Visibility = SearchHits.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "BundleEditorDialog.DoSearchAsync failed");
            WarningBar.Message = ex.Message;
            WarningBar.IsOpen = true;
        }
    }

    private void SearchResults_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not ItemDto it) return;
        bool isNestedBundle = !string.IsNullOrWhiteSpace(it.Jenis) && it.Jenis.Contains("Gabungan", StringComparison.OrdinalIgnoreCase);
        if (isNestedBundle)
        {
            WarningBar.Message = $"'{it.NamaBarang}' bertipe Barang Gabungan — tidak dapat dijadikan komponen paket lain (mencegah referensi melingkar).";
            WarningBar.IsOpen = true;
            return;
        }

        DraftRows.Add(new BundleDraftRow(
            it.KodeBarang,
            it.NamaBarang,
            string.IsNullOrWhiteSpace(it.Satuan) ? "PCS" : it.Satuan,
            1m,
            it.Hpp > 0 ? it.Hpp : it.HrgBeli,
            it.StokAkhir));
        SearchHits.Clear();
        SearchResultsList.Visibility = Visibility.Collapsed;
        SearchBox.Text = string.Empty;
        RecalcSummary();
    }
}
