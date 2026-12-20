using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using WinUI3Template.Infrastructure.Api.Models;
using WinUI3Template.ViewModels.Pages;

namespace WinUI3Template.Views.Pages;

public sealed partial class InventoryPage : Page
{
    public InventoryPageViewModel ViewModel { get; }

    public InventoryPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<InventoryPageViewModel>();
        DataContext = ViewModel;
        InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!await ViewModel.ApplyPendingNavigationIfAnyAsync())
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

    private void SearchBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
            _ = ViewModel.LoadCommand.ExecuteAsync(null);
    }

    private async void Retry_Click(object sender, RoutedEventArgs e) =>
        await ViewModel.LoadCommand.ExecuteAsync(null);

    private async void Opname_Click(object sender, RoutedEventArgs e)
    {
        var gudang = new TextBox { Header = "Kode Gudang", Text = ViewModel.WarehouseCode };
        var kode = new TextBox { Header = "Kode Barang", PlaceholderText = "BRG001" };
        var fisik = new NumberBox { Header = "Stok Fisik", Value = 0 };
        var ket = new TextBox { Header = "Keterangan", Text = "Stok Opname" };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(gudang);
        panel.Children.Add(kode);
        panel.Children.Add(fisik);
        panel.Children.Add(ket);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Stok Opname",
            Content = panel,
            PrimaryButtonText = "Simpan",
            CloseButtonText = "Batal"
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
        {
            await ViewModel.SaveOpnameAsync(new StockAdjustmentRequest
            {
                KodeGudang = gudang.Text.Trim(),
                Keterangan = ket.Text.Trim(),
                Items = [new StockAdjustmentItem { KodeBarang = kode.Text.Trim(), StokFisik = (decimal)fisik.Value }]
            });
        }
    }

    private async void WarehouseMut_Click(object sender, RoutedEventArgs e)
    {
        var asal = new TextBox { Header = "Gudang Asal", Text = "GD01" };
        var tujuan = new TextBox { Header = "Gudang Tujuan", Text = "GD02" };
        var kode = new TextBox { Header = "Kode Barang", PlaceholderText = "BRG001" };
        var qty = new NumberBox { Header = "Qty", Value = 1, Minimum = 1 };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(asal);
        panel.Children.Add(tujuan);
        panel.Children.Add(kode);
        panel.Children.Add(qty);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Mutasi Antar Gudang",
            Content = panel,
            PrimaryButtonText = "Proses",
            CloseButtonText = "Batal"
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
        {
            await ViewModel.SaveWarehouseMutationAsync(new WarehouseMutationRequest
            {
                GudangAsal = asal.Text.Trim(),
                GudangTujuan = tujuan.Text.Trim(),
                Items = [new QtyItemRequest { KodeBarang = kode.Text.Trim(), Qty = (decimal)qty.Value }]
            });
        }
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        switch (ViewModel.SelectedTabIndex)
        {
            case 2: await ShowBranchMutationDialogAsync(); break;
            case 3: await ShowPromoDialogAsync(); break;
            case 4: await ShowVoucherDialogAsync(); break;
        }
    }

    private async Task ShowBranchMutationDialogAsync()
    {
        var jenis = new ComboBox { Header = "Jenis", SelectedIndex = 0 };
        jenis.Items.Add("Mutasi Keluar");
        jenis.Items.Add("Mutasi Masuk");
        var asal = new TextBox { Header = "Cabang Asal", PlaceholderText = "CB01" };
        var tujuan = new TextBox { Header = "Cabang Tujuan", PlaceholderText = "CB02" };
        var kode = new TextBox { Header = "Kode Barang", PlaceholderText = "BRG001" };
        var qty = new NumberBox { Header = "Qty", Value = 1, Minimum = 1 };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(jenis);
        panel.Children.Add(asal);
        panel.Children.Add(tujuan);
        panel.Children.Add(kode);
        panel.Children.Add(qty);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Mutasi Cabang",
            Content = panel,
            PrimaryButtonText = "Simpan",
            CloseButtonText = "Batal"
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
        {
            await ViewModel.SaveBranchMutationAsync(new BranchMutationRequest
            {
                Jenis = jenis.SelectedItem?.ToString() ?? "Mutasi Keluar",
                KodeGudang = ViewModel.WarehouseCode,
                CabangAsal = asal.Text.Trim(),
                CabangTujuan = tujuan.Text.Trim(),
                Items = [new QtyItemRequest { KodeBarang = kode.Text.Trim(), Qty = (decimal)qty.Value }]
            });
        }
    }

    private async Task ShowPromoDialogAsync()
    {
        var kode = new TextBox { Header = "Kode Barang", PlaceholderText = "BRG001" };
        var qty = new NumberBox { Header = "Qty Minimum", Value = 2, Minimum = 1 };
        var persen = new TextBox { Header = "Diskon (%)", Text = "10" };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(kode);
        panel.Children.Add(qty);
        panel.Children.Add(persen);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Tambah Promo Diskon Jumlah",
            Content = panel,
            PrimaryButtonText = "Simpan",
            CloseButtonText = "Batal"
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
        {
            await ViewModel.SavePromoQtyAsync(new PromoQtyRequest
            {
                KodeBarang = kode.Text.Trim(),
                Jumlah = (decimal)qty.Value,
                PotonganPersen = persen.Text.Trim()
            });
        }
    }

    private async Task ShowVoucherDialogAsync()
    {
        var kode = new TextBox { Header = "Kode Voucher", PlaceholderText = "VCR50" };
        var nilai = new NumberBox { Header = "Nilai (Rp)", Value = 50000 };
        var jml = new NumberBox { Header = "Kuota", Value = 10, Minimum = 1 };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(kode);
        panel.Children.Add(nilai);
        panel.Children.Add(jml);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Tambah Voucher",
            Content = panel,
            PrimaryButtonText = "Simpan",
            CloseButtonText = "Batal"
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
        {
            await ViewModel.SaveVoucherAsync(new VoucherRequest
            {
                KodeVoucher = kode.Text.Trim(),
                Nilai = (decimal)nilai.Value,
                Jml = (int)jml.Value
            });
        }
    }
}

