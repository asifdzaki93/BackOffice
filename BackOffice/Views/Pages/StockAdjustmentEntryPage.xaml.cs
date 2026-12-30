using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using BackOffice.Contracts.Services;
using BackOffice.Helpers;
using BackOffice.ViewModels.Pages;
using BackOffice.Views.Dialogs;

namespace BackOffice.Views.Pages;

public sealed partial class StockAdjustmentEntryPage : Page
{
    public StockAdjustmentEntryPageViewModel ViewModel { get; }

    public StockAdjustmentEntryPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<StockAdjustmentEntryPageViewModel>();
        DataContext = ViewModel;
        InitializeComponent();
        ViewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(StockAdjustmentEntryPageViewModel.SelectedCount) or nameof(StockAdjustmentEntryPageViewModel.Lines))
                SyncSelectAllState();
        };
    }

    private void SyncSelectAllState()
    {
        if (ViewModel.Lines.Count == 0) { SelectAllChk.IsChecked = false; return; }
        int cnt = ViewModel.SelectedCount;
        SelectAllChk.IsChecked = cnt == 0 ? false : cnt == ViewModel.Lines.Count ? true : null;
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try { await ViewModel.InitializeAsync(); }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox cb)
            ViewModel.SetAllSelected(cb.IsChecked == true);
    }

    private async void DeactivateSelected_Click(object sender, RoutedEventArgs e)
    {
        var count = ViewModel.GetSelectedCodes().Count;
        if (count == 0) { ViewModel.ErrorMessage = "Pilih minimal 1 barang terlebih dahulu."; return; }
        if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Nonaktifkan Barang Massal", $"Nonaktifkan {count:N0} barang yang dipilih?", count, "Nonaktifkan"))
            return;
        await ViewModel.DeactivateSelectedAsync();
    }

    private async void DeleteSelected_Click(object sender, RoutedEventArgs e)
    {
        var count = ViewModel.GetSelectedCodes().Count;
        if (count == 0) { ViewModel.ErrorMessage = "Pilih minimal 1 barang terlebih dahulu."; return; }
        if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus Data Barang Massal", $"Hapus {count:N0} barang terpilih? Barang yang memiliki riwayat transaksi akan dinonaktifkan otomatis agar histori stok aman.", count, "Hapus"))
            return;
        await ViewModel.DeleteSelectedAsync();
    }

    private async void Print_Click(object sender, RoutedEventArgs e)
    {
        var path = await ViewModel.DownloadStockPdfAsync();
        if (!string.IsNullOrWhiteSpace(path))
        {
            await Ioc.Default.GetRequiredService<IPdfViewerService>()
                .OpenPdfFileAsync(path, "Lembar Stock Opname", PdfPrintProfile.DocumentA4, "so:lembar");
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e) => await ViewModel.SaveAsync();
    private void Back_Click(object sender, RoutedEventArgs e) => Ioc.Default.GetRequiredService<INavigationService>().NavigateTo(typeof(InventoryPageViewModel).FullName!);

    private async void SaveAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { args.Handled = true; await ViewModel.SaveAsync(); }
    private void PrintAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { args.Handled = true; Print_Click(sender, new RoutedEventArgs()); }
    private async void RefreshAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { args.Handled = true; await ViewModel.RefreshAsync(); }
    private void BackAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { args.Handled = true; Back_Click(sender, new RoutedEventArgs()); }
}

