using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using BackOffice.Contracts.Services;
using BackOffice.Core.Contracts.Services;
using BackOffice.ViewModels.Pages;

namespace BackOffice.Views.Pages;

public sealed partial class SalesReturnEntryPage : Page
{
    public SalesReturnEntryPageViewModel ViewModel { get; }

    public SalesReturnEntryPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<SalesReturnEntryPageViewModel>();
        DataContext = ViewModel;
        InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try { await ViewModel.InitializeAsync(); }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
    }

    private async void PickInvoice_Click(object sender, RoutedEventArgs e)
    {
        var list = new ListView { Height = 320, SelectionMode = ListViewSelectionMode.Single };
        var codes = new List<string>();
        var res = await ViewModel.ApiClient.GetRowsAsync("/api/pos/sales?limit=60");
        if (res.Success && res.Data is not null)
        {
            var labels = new List<string>();
            foreach (var r in res.Data)
            {
                var no = r.GetString("NOTRANS", "");
                if (string.IsNullOrWhiteSpace(no)) no = r.GetString("notrans", "");
                if (string.IsNullOrWhiteSpace(no)) continue;
                var pel = r.GetString("NAMA_PELANGGAN", "");
                if (string.IsNullOrWhiteSpace(pel)) pel = "Tunai";
                var tgl = r.GetString("TGL_TRANS", "").Split('T')[0];
                var tot = r.GetDecimal("TOTAL_TRANS");
                codes.Add(no);
                labels.Add($"{no} · {tgl} · {pel} · Rp {tot:N0}");
            }
            list.ItemsSource = labels;
            if (labels.Count > 0) list.SelectedIndex = 0;
        }
        var dlg = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Pilih Struk Penjualan Asal",
            Content = codes.Count == 0 ? new TextBlock { Text = "Tidak ada transaksi penjualan." } : list,
            PrimaryButtonText = codes.Count == 0 ? null : "Muat Struk",
            CloseButtonText = "Tutup"
        };
        if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg, 600) == ContentDialogResult.Primary
            && list.SelectedIndex >= 0 && list.SelectedIndex < codes.Count)
        {
            await ViewModel.LoadSaleInvoiceAsync(codes[list.SelectedIndex]);
        }
    }

    private void Clear_Click(object sender, RoutedEventArgs e) => ViewModel.Clear();
    private async void Save_Click(object sender, RoutedEventArgs e) => await SaveAndReturnAsync();
    private void Back_Click(object sender, RoutedEventArgs e) => Ioc.Default.GetRequiredService<INavigationService>().NavigateTo(typeof(SalesPageViewModel).FullName!);

    private async void SaveAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { args.Handled = true; await SaveAndReturnAsync(); }
    private void ClearAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { args.Handled = true; ViewModel.Clear(); }
    private void BackAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) { args.Handled = true; Back_Click(sender, new RoutedEventArgs()); }

    private async Task SaveAndReturnAsync()
    {
        var (ok, notrans, _) = await ViewModel.SaveAsync();
        if (!ok) return;
        var dlg = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Retur Penjualan Tersimpan",
            Content = $"No. Retur: {notrans ?? "-"}\nRef Nota: {ViewModel.RefNotrans} ({ViewModel.TotalReturText})",
            PrimaryButtonText = "Lihat / Cetak PDF",
            SecondaryButtonText = "Retur Baru",
            CloseButtonText = "Kembali ke Penjualan"
        };
        var choice = await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg);
        if (choice == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(notrans))
        {
            var pdfRes = await ViewModel.ApiClient.DownloadSaleReturnPdfAsync(notrans, "a4");
            if (pdfRes.Success && pdfRes.Data is { Length: > 0 })
            {
                Ioc.Default.GetRequiredService<IPdfViewerService>()
                    .OpenPdfBytes(pdfRes.Data, $"Retur Jual · {notrans}", $"ReturJual_{notrans}.pdf", PdfPrintProfile.DocumentA4, $"rj:{notrans}");
            }
            ViewModel.Clear();
        }
        else if (choice == ContentDialogResult.Secondary)
        {
            ViewModel.Clear();
        }
        else
        {
            Ioc.Default.GetRequiredService<INavigationService>().NavigateTo(typeof(SalesPageViewModel).FullName!);
        }
    }
}

