using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinUI3Template.Helpers;
using WinUI3Template.Infrastructure.Api.Models;
using WinUI3Template.ViewModels.Pages;

namespace WinUI3Template.Views.Pages;

public sealed partial class SalesPage : Page
{
    public SalesPageViewModel ViewModel { get; }

    public SalesPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<SalesPageViewModel>();
        DataContext = ViewModel;
        InitializeComponent();
        ViewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(SalesPageViewModel.SelectedCount) or nameof(SalesPageViewModel.Rows))
                SyncSelectAllState();
        };
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!await ViewModel.ApplyPendingNavigationIfAnyAsync())
                await ViewModel.LoadCommand.ExecuteAsync(null);
        }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private void SelectorBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (!IsLoaded) return;
        if (sender.SelectedItem?.Tag is string tag && int.TryParse(tag, out var idx))
            ViewModel.SelectedTabIndex = idx;
    }

    private void Header_SearchSubmitted(object? sender, EventArgs e) => _ = ViewModel.LoadCommand.ExecuteAsync(null);
    private async void Retry_Click(object sender, RoutedEventArgs e) => await ViewModel.LoadCommand.ExecuteAsync(null);

    private async void RowsList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is SalesRowModel row)
            await ViewModel.OpenDetailAsync(row);
    }

    private async void JumpToRef_Click(object sender, RoutedEventArgs e) => await ViewModel.JumpToRefSaleAsync();

    private async void PrintReceiptPdf_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ViewModel.DetailNotrans)) return;
        var path = await ViewModel.DownloadReceiptPdfAsync(ViewModel.DetailNotrans);
        if (!string.IsNullOrWhiteSpace(path)) PrinterPrintHelper.OpenPdf(path);
    }

    private async void ReturnSale_Click(object sender, RoutedEventArgs e)
    {
        var items = ViewModel.CurrentReturnableItems;
        if (items.Count == 0) { ViewModel.ErrorMessage = "Semua barang pada nota ini sudah diretur."; return; }

        var list = new StackPanel { Spacing = 8 };
        var controls = new List<(SaleReturnableItem Item, CheckBox Chk, NumberBox Qty)>();
        foreach (var it in items)
        {
            var chk = new CheckBox { Content = $"{it.NamaBarang} (maks {it.MaxQty:N0} {it.Satuan})", VerticalAlignment = VerticalAlignment.Center };
            var qty = new NumberBox { Width = 96, Minimum = 1, Maximum = (double)it.MaxQty, Value = 1 };
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(chk);
            Grid.SetColumn(qty, 1);
            row.Children.Add(qty);
            list.Children.Add(row);
            controls.Add((it, chk, qty));
        }

        var dlg = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Buat Retur — {ViewModel.DetailNotrans}",
            Content = new ScrollViewer { MaxHeight = 380, Content = list },
            PrimaryButtonText = "Simpan Retur",
            CloseButtonText = "Batal"
        };
        if (await dlg.ShowAsync() == ContentDialogResult.Primary)
        {
            var reqItems = controls.Where(c => c.Chk.IsChecked == true)
                .Select(c => new QtyItemRequest { KodeBarang = c.Item.KodeBarang, Qty = Math.Clamp((decimal)(double.IsNaN(c.Qty.Value) ? 1 : c.Qty.Value), 1, c.Item.MaxQty) })
                .ToList();
            if (reqItems.Count == 0) return;
            await ViewModel.CreateReturnFromSaleAsync(new SaleReturnRequest { NoRefPenjualan = ViewModel.DetailNotrans, Items = reqItems });
        }
    }

    private async void PayDetail_Click(object sender, RoutedEventArgs e)
    {
        var row = ViewModel.GetSelectedRow();
        if (row is null) return;
        var setoranKe = new NumberBox { Header = "Cicilan Ke", Value = 1, Minimum = 1 };
        var jmlBayar = new NumberBox { Header = "Jumlah Bayar", Value = (double)row.Raw.GetDecimal("JML_SALDO") };
        var potongan = new NumberBox { Header = "Potongan", Value = 0 };
        var ket = new TextBox { Header = "Keterangan", PlaceholderText = "Opsional" };
        var panel = new StackPanel { Spacing = 8, Children = { setoranKe, jmlBayar, potongan, ket } };

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = $"Bayar Piutang: {row.Notrans}", Content = panel, PrimaryButtonText = "Bayar", CloseButtonText = "Batal" };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            await ViewModel.PayReceivableAsync(row.Notrans, new InstallmentPayRequest
            {
                SetoranKe = (int)setoranKe.Value,
                JmlBayar = (decimal)jmlBayar.Value,
                Potongan = (decimal)potongan.Value,
                Keterangan = ket.Text.Trim()
            });
        }
    }

    // Multi-Select
    private void RowCheck_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox chk && chk.Tag is SalesRowModel r)
            chk.IsChecked = ViewModel.IsRowSelected(r.Notrans);
    }

    private void RowCheck_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox chk && chk.Tag is SalesRowModel r)
            ViewModel.SetRowSelected(r, chk.IsChecked == true);
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.SetAllLoadedSelected(SelectAllChk.IsChecked == true);
        RefreshRowCheckboxes();
    }

    private void ClearSelection_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ClearSelection();
        RefreshRowCheckboxes();
    }

    private void SyncSelectAllState()
    {
        if (ViewModel.Rows is null || ViewModel.Rows.Count == 0) { SelectAllChk.IsChecked = false; return; }
        int cnt = ViewModel.Rows.Count(r => ViewModel.IsRowSelected(r.Notrans));
        SelectAllChk.IsChecked = cnt == 0 ? false : cnt == ViewModel.Rows.Count ? true : null;
    }

    private void RefreshRowCheckboxes()
    {
        foreach (var item in RowsList.Items)
            if (RowsList.ContainerFromItem(item) is ListViewItem lvi && FindCheckBox(lvi) is { } cb && cb.Tag is SalesRowModel r)
                cb.IsChecked = ViewModel.IsRowSelected(r.Notrans);
    }

    private static CheckBox? FindCheckBox(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var c = VisualTreeHelper.GetChild(parent, i);
            if (c is CheckBox cb) return cb;
            var f = FindCheckBox(c);
            if (f is not null) return f;
        }
        return null;
    }

    private async void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        var path = await ViewModel.ExportSelectedCsvAsync();
        if (!string.IsNullOrWhiteSpace(path)) ViewModel.StatusMessage = $"CSV disimpan: {path}";
    }
}
