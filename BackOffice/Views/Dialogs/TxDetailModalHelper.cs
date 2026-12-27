using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using BackOffice.Infrastructure.Api;

namespace BackOffice.Views.Dialogs;

/// <summary>
/// Dialog ringkas untuk membuka rincian PO/Pembelian (/api/purchasing/receipts/{notrans})
/// atau Struk Penjualan (/api/pos/sales/{notrans}) langsung dari panel Preview Pemasok/Pelanggan.
/// </summary>
public static class TxDetailModalHelper
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");

    public static async Task ShowPurchaseDetailAsync(XamlRoot xamlRoot, IKasirApiClient api, string noTrans)
    {
        var res = await api.GetRowAsync($"/api/purchasing/receipts/{Uri.EscapeDataString(noTrans.Trim())}");
        if (!res.Success || res.Data is null)
        {
            await ShowSimpleMessageAsync(xamlRoot, $"PO / Pembelian {noTrans}", res.Error ?? "Rincian transaksi pembelian tidak ditemukan.");
            return;
        }

        var d = res.Data;
        var root = new StackPanel { Spacing = 8, MinWidth = 520 };
        var header = d.Fields.TryGetValue("header", out var hEl) ? hEl : default;
        if (header.ValueKind == System.Text.Json.JsonValueKind.Object)
        {
            string sup = GetStr(header, "NAMA_PEMASOK", GetStr(header, "KODE_PEMASOK"));
            string tgl = GetDateStr(header, "TGL_TRANS");
            string cb = GetStr(header, "CARA_BAYAR", "-");
            string ket = GetStr(header, "KETERANGAN");
            root.Children.Add(new TextBlock { Text = $"Pemasok: {sup}  ·  Tgl: {tgl}  ·  Bayar: {cb}", FontSize = 12, Opacity = 0.85 });
            if (!string.IsNullOrWhiteSpace(ket))
                root.Children.Add(new TextBlock { Text = $"Ket: {ket}", FontSize = 11, Opacity = 0.7, TextWrapping = TextWrapping.Wrap });
        }

        var itemsPanel = new StackPanel { Spacing = 4 };
        decimal grandTotal = 0m;
        if (d.Fields.TryGetValue("items", out var iEl) && iEl.ValueKind == System.Text.Json.JsonValueKind.Array)
        {
            foreach (var row in iEl.EnumerateArray())
            {
                string nm = GetStr(row, "NAMA_BARANG", GetStr(row, "KODE_BARANG"));
                decimal qty = GetDec(row, "QTY");
                if (qty == 0m) qty = GetDec(row, "JUMLAH");
                string sat = GetStr(row, "SATUAN", "PCS");
                decimal hrg = GetDec(row, "HRG_BELI");
                decimal sub = qty * hrg;
                if (sub == 0m) sub = GetDec(row, "SUBTOTAL");
                grandTotal += sub;

                var g = new Grid { ColumnSpacing = 8 };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(105) });

                var tName = new TextBlock { Text = nm, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
                var tQty = new TextBlock { Text = $"{qty:N0} {sat}", FontSize = 11, Opacity = 0.75, VerticalAlignment = VerticalAlignment.Center };
                var tSub = new TextBlock { Text = $"Rp {sub.ToString("N0", IdCulture)}", FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right };
                Grid.SetColumn(tQty, 1);
                Grid.SetColumn(tSub, 2);
                g.Children.Add(tName);
                g.Children.Add(tQty);
                g.Children.Add(tSub);
                itemsPanel.Children.Add(g);
            }
        }

        if (itemsPanel.Children.Count == 0)
            itemsPanel.Children.Add(new TextBlock { Text = "Tidak ada rincian baris barang.", FontSize = 11, Opacity = 0.65 });

        root.Children.Add(new Border
        {
            Padding = new Thickness(10),
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            Child = new ScrollViewer { Content = itemsPanel, MaxHeight = 320 }
        });

        root.Children.Add(new TextBlock
        {
            Text = $"Total Rincian: Rp {grandTotal.ToString("N0", IdCulture)}",
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Right
        });

        var dlg = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Title = $"Rincian PO / Pembelian — {noTrans}",
            Content = root,
            CloseButtonText = "Tutup"
        };
        await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg);
    }

    public static async Task ShowSaleDetailAsync(XamlRoot xamlRoot, IKasirApiClient api, string noTrans)
    {
        var res = await api.GetRowAsync($"/api/pos/sales/{Uri.EscapeDataString(noTrans.Trim())}");
        if (!res.Success || res.Data is null)
        {
            await ShowSimpleMessageAsync(xamlRoot, $"Struk {noTrans}", res.Error ?? "Rincian transaksi penjualan tidak ditemukan.");
            return;
        }

        var d = res.Data;
        var root = new StackPanel { Spacing = 8, MinWidth = 520 };
        var header = d.Fields.TryGetValue("header", out var hEl) ? hEl : default;
        if (header.ValueKind == System.Text.Json.JsonValueKind.Object)
        {
            string plg = GetStr(header, "NAMA_PELANGGAN", "Umum");
            string tgl = GetDateStr(header, "TGL_TRANS");
            string cb = GetStr(header, "CARA_BAYAR", "-");
            root.Children.Add(new TextBlock { Text = $"Pelanggan: {plg}  ·  Tgl: {tgl}  ·  Bayar: {cb}", FontSize = 12, Opacity = 0.85 });
        }

        var itemsPanel = new StackPanel { Spacing = 4 };
        decimal grandTotal = 0m;
        if (d.Fields.TryGetValue("items", out var iEl) && iEl.ValueKind == System.Text.Json.JsonValueKind.Array)
        {
            foreach (var row in iEl.EnumerateArray())
            {
                string nm = GetStr(row, "NAMA_BARANG", GetStr(row, "KODE_BARANG"));
                decimal qty = GetDec(row, "QTY");
                if (qty == 0m) qty = GetDec(row, "JUMLAH");
                string sat = GetStr(row, "SATUAN", "PCS");
                decimal hrg = GetDec(row, "HRG_JUAL");
                decimal sub = qty * hrg;
                if (sub == 0m) sub = GetDec(row, "SUBTOTAL");
                grandTotal += sub;

                var g = new Grid { ColumnSpacing = 8 };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(105) });

                var tName = new TextBlock { Text = nm, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
                var tQty = new TextBlock { Text = $"{qty:N0} {sat}", FontSize = 11, Opacity = 0.75, VerticalAlignment = VerticalAlignment.Center };
                var tSub = new TextBlock { Text = $"Rp {sub.ToString("N0", IdCulture)}", FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right };
                Grid.SetColumn(tQty, 1);
                Grid.SetColumn(tSub, 2);
                g.Children.Add(tName);
                g.Children.Add(tQty);
                g.Children.Add(tSub);
                itemsPanel.Children.Add(g);
            }
        }

        root.Children.Add(new Border
        {
            Padding = new Thickness(10),
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            Child = new ScrollViewer { Content = itemsPanel, MaxHeight = 320 }
        });

        root.Children.Add(new TextBlock
        {
            Text = $"Total Rincian: Rp {grandTotal.ToString("N0", IdCulture)}",
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Right
        });

        var dlg = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Title = $"Rincian Struk Penjualan — {noTrans}",
            Content = root,
            CloseButtonText = "Tutup"
        };
        await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg);
    }

    private static async Task ShowSimpleMessageAsync(XamlRoot xamlRoot, string title, string message)
    {
        var dlg = new ContentDialog { XamlRoot = xamlRoot, Title = title, Content = message, CloseButtonText = "Tutup" };
        await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg);
    }

    private static string GetStr(System.Text.Json.JsonElement obj, string key, string fallback = "")
    {
        foreach (var prop in obj.EnumerateObject())
            if (string.Equals(prop.Name, key, StringComparison.OrdinalIgnoreCase))
                return prop.Value.ValueKind == System.Text.Json.JsonValueKind.Null ? fallback : (prop.Value.ToString().Trim() is { Length: > 0 } s ? s : fallback);
        return fallback;
    }

    private static decimal GetDec(System.Text.Json.JsonElement obj, string key)
    {
        foreach (var prop in obj.EnumerateObject())
            if (string.Equals(prop.Name, key, StringComparison.OrdinalIgnoreCase))
                return prop.Value.ValueKind == System.Text.Json.JsonValueKind.Number && prop.Value.TryGetDecimal(out var d) ? d : (decimal.TryParse(prop.Value.ToString(), out var p) ? p : 0m);
        return 0m;
    }

    private static string GetDateStr(System.Text.Json.JsonElement obj, string key)
    {
        var raw = GetStr(obj, key);
        return DateTime.TryParse(raw, out var dt) ? dt.ToString("dd MMM yyyy", IdCulture) : (string.IsNullOrEmpty(raw) ? "-" : raw);
    }
}

