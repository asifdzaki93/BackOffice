using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUI3Template.Infrastructure.Api.Models;
using WinUI3Template.ViewModels.Pages;

namespace WinUI3Template.Views.Pages;

public sealed partial class PurchasingPage : Page
{
    public PurchasingPageViewModel ViewModel { get; }

    public PurchasingPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<PurchasingPageViewModel>();
        InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await ViewModel.LoadCommand.ExecuteAsync(null);
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void SelectorBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (!IsLoaded) return;
        if (sender.SelectedItem?.Tag is string tag && int.TryParse(tag, out var idx))
            ViewModel.SelectedTabIndex = idx;
    }

    private void Header_SearchSubmitted(object? sender, EventArgs e) =>
        _ = ViewModel.LoadCommand.ExecuteAsync(null);

    private async void Retry_Click(object sender, RoutedEventArgs e) =>
        await ViewModel.LoadCommand.ExecuteAsync(null);

    private async void RowsList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is PurchasingRowModel row)
            await ViewModel.OpenDetailAsync(row);
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        switch (ViewModel.SelectedTabIndex)
        {
            case 0: await ShowPurchaseDialogAsync(); break;
            case 2: await ShowReturnDialogAsync(); break;
            case 3: await ShowGiroDialogAsync(); break;
        }
    }

    private async void ReceivePoDetail_Click(object sender, RoutedEventArgs e)
    {
        var row = ViewModel.GetSelectedRow();
        if (row is null) return;
        var gudang = new TextBox { Header = "Kode Gudang Tujuan", Text = "GD01" };
        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = $"Terima PO: {row.Nomor}", Content = gudang, PrimaryButtonText = "Terima", CloseButtonText = "Batal" };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(gudang.Text))
            await ViewModel.ReceiveOrderAsync(row.Nomor, gudang.Text.Trim());
    }

    private async void PayDebtDetail_Click(object sender, RoutedEventArgs e)
    {
        var row = ViewModel.GetSelectedRow();
        if (row is null) return;
        var ke = new NumberBox { Header = "Cicilan Ke", Value = 1, Minimum = 1 };
        var bayar = new NumberBox { Header = "Jumlah Bayar", Value = (double)row.Raw.GetDecimal("JML_SALDO") };
        var ket = new TextBox { Header = "Keterangan", PlaceholderText = "Opsional" };
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(ke); panel.Children.Add(bayar); panel.Children.Add(ket);

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = $"Bayar Hutang: {row.Nomor}", Content = panel, PrimaryButtonText = "Bayar", CloseButtonText = "Batal" };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            await ViewModel.PayPayableAsync(row.Nomor, new InstallmentPayRequest
            {
                SetoranKe = (int)ke.Value,
                JmlBayar = (decimal)bayar.Value,
                Keterangan = ket.Text.Trim()
            });
        }
    }

    private async Task ShowPurchaseDialogAsync()
    {
        var isPo = new CheckBox { Content = "Simpan sebagai Purchase Order (PO)" };
        var pemasok = new TextBox { Header = "Kode Pemasok", PlaceholderText = "SUP01" };
        var gudang = new TextBox { Header = "Kode Gudang", Text = "GD01" };
        var caraBayar = new ComboBox { Header = "Cara Bayar", SelectedIndex = 0 };
        caraBayar.Items.Add("Tunai");
        caraBayar.Items.Add("Kredit");
        var kodeBrg = new TextBox { Header = "Kode Barang", PlaceholderText = "BRG001" };
        var qty = new NumberBox { Header = "Qty", Value = 1, Minimum = 1 };
        var hrgBeli = new NumberBox { Header = "Harga Beli Satuan", Value = 0 };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(isPo); panel.Children.Add(pemasok); panel.Children.Add(gudang);
        panel.Children.Add(caraBayar); panel.Children.Add(kodeBrg); panel.Children.Add(qty); panel.Children.Add(hrgBeli);

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = "Pembelian / PO Baru", Content = new ScrollViewer { Content = panel, MaxHeight = 460 }, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(pemasok.Text) && !string.IsNullOrWhiteSpace(kodeBrg.Text))
        {
            var bayar = caraBayar.SelectedItem?.ToString() ?? "Tunai";
            var total = (decimal)qty.Value * (decimal)hrgBeli.Value;
            await ViewModel.CreatePurchaseAsync(new CreatePurchaseRequest
            {
                IsOrderOnly = isPo.IsChecked == true,
                KodePemasok = pemasok.Text.Trim(),
                KodeGudang = gudang.Text.Trim(),
                CaraBayar = bayar,
                JmlBayar = bayar == "Tunai" ? total : 0,
                JmlCicilan = bayar == "Kredit" ? 1 : 0,
                Items = [new PurchaseItemRequest { KodeBarang = kodeBrg.Text.Trim(), Qty = (decimal)qty.Value, HargaBeli = (decimal)hrgBeli.Value }]
            });
        }
    }

    private async Task ShowReturnDialogAsync()
    {
        var refNo = new TextBox { Header = "No. Pembelian Asal", PlaceholderText = "TB..." };
        var gudang = new TextBox { Header = "Kode Gudang", Text = "GD01" };
        var kodeBrg = new TextBox { Header = "Kode Barang", PlaceholderText = "BRG001" };
        var qty = new NumberBox { Header = "Qty Retur", Value = 1, Minimum = 1 };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(refNo); panel.Children.Add(gudang); panel.Children.Add(kodeBrg); panel.Children.Add(qty);

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = "Retur Pembelian", Content = panel, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(refNo.Text) && !string.IsNullOrWhiteSpace(kodeBrg.Text))
        {
            await ViewModel.CreateReturnAsync(new PurchaseReturnRequest
            {
                NoRefPembelian = refNo.Text.Trim(),
                KodeGudang = gudang.Text.Trim(),
                Items = [new QtyItemRequest { KodeBarang = kodeBrg.Text.Trim(), Qty = (decimal)qty.Value }]
            });
        }
    }

    private async Task ShowGiroDialogAsync()
    {
        var noBg = new TextBox { Header = "Nomor Giro / Cek" };
        var jml = new NumberBox { Header = "Nominal", Value = 0 };
        var noRef = new TextBox { Header = "No. Referensi (Opsional)" };
        var ket = new TextBox { Header = "Keterangan" };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(noBg); panel.Children.Add(jml); panel.Children.Add(noRef); panel.Children.Add(ket);

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = "Catat Bilyet Giro / Cek", Content = panel, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(noBg.Text))
        {
            await ViewModel.CreateGiroAsync(new GiroRequest { NoBg = noBg.Text.Trim(), JmlBg = (decimal)jml.Value, NoRef = noRef.Text.Trim(), Keterangan = ket.Text.Trim() });
        }
    }
}
