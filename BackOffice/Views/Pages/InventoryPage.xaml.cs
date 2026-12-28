using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;

namespace BackOffice.Views.Pages;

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

    private async void Retry_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.LoadCommand.ExecuteAsync(null); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.Retry_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void Opname_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var api = Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
            var dialog = new BackOffice.Views.Dialogs.BatchOpnameDialog(api, ViewModel.WarehouseCode);
            if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                    .ShowDialogAsync(App.MainWindow, dialog, 720) == ContentDialogResult.Primary && dialog.ResultRequest is not null)
            {
                await ViewModel.SaveOpnameAsync(dialog.ResultRequest);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.Opname_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void WarehouseMut_Click(object sender, RoutedEventArgs e)
    {
        try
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
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
            {
                await ViewModel.SaveWarehouseMutationAsync(new WarehouseMutationRequest
                {
                    GudangAsal = asal.Text.Trim(),
                    GudangTujuan = tujuan.Text.Trim(),
                    Items = [new QtyItemRequest { KodeBarang = kode.Text.Trim(), Qty = (decimal)qty.Value }]
                });
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.WarehouseMut_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void OpenStockAdjustment_Click(object sender, RoutedEventArgs e)
    {
        Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.INavigationService>()
            .NavigateTo(typeof(StockAdjustmentEntryPageViewModel).FullName!);
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            switch (ViewModel.SelectedTabIndex)
            {
                case 2: await ShowBranchMutationDialogAsync(); break;
                case 3: await ShowPromoDialogAsync(); break;
                case 4: await ShowVoucherDialogAsync(); break;
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.Add_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ReceiveBranch_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedRow is null) return;
            await ViewModel.ReceiveBranchMutationAsync(ViewModel.SelectedRow.Key);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.ReceiveBranch_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void EditSelected_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedRow is null) return;
            if (ViewModel.SelectedTabIndex == 3)
                await ShowPromoDialogAsync(ViewModel.SelectedRow);
            else if (ViewModel.SelectedTabIndex == 4)
                await ShowVoucherDialogAsync(ViewModel.SelectedRow);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.EditSelected_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void DeleteSelected_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedRow is null) return;
            if (ViewModel.SelectedTabIndex == 3)
                await ViewModel.DeletePromoAsync(ViewModel.SelectedRow.Kind, ViewModel.SelectedRow.Key);
            else if (ViewModel.SelectedTabIndex == 4)
                await ViewModel.DeleteVoucherAsync(ViewModel.SelectedRow.Col1);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.DeleteSelected_Click failed");
            ViewModel.ErrorMessage = ex.Message;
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
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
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

    private async Task ShowPromoDialogAsync(InventoryRowModel? existing = null)
    {
        var dialog = new BackOffice.Views.Dialogs.PromoTypeEditorDialog();
        if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                .ShowDialogAsync(App.MainWindow, dialog, 540) == ContentDialogResult.Primary)
        {
            switch (dialog.PromoKind)
            {
                case "qty" when dialog.QtyRequest is not null:
                    await ViewModel.SavePromoQtyAsync(dialog.QtyRequest, existing is not null);
                    break;
                case "promo" when dialog.PayloadObject is not null:
                    await ViewModel.SavePromoPeriodAsync(dialog.PayloadObject);
                    break;
                case "total" when dialog.PayloadObject is not null:
                    await ViewModel.SavePromoTotalAsync(dialog.PayloadObject);
                    break;
                case "bonus" when dialog.PayloadObject is not null:
                    await ViewModel.SavePromoBonusAsync(dialog.PayloadObject);
                    break;
            }
        }
    }

    private async Task ShowVoucherDialogAsync(InventoryRowModel? existing = null)
    {
        bool isEdit = existing is not null;
        var kode = new TextBox { Header = "Kode Voucher", PlaceholderText = "VCR50", Text = existing?.Col1 ?? "", IsReadOnly = isEdit };
        var nilai = new NumberBox { Header = "Nilai (Rp)", Value = 50000 };
        var jml = new NumberBox { Header = "Kuota", Value = 10, Minimum = 1 };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(kode);
        panel.Children.Add(nilai);
        panel.Children.Add(jml);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = isEdit ? $"Edit Voucher — {existing!.Col1}" : "Tambah Voucher",
            Content = panel,
            PrimaryButtonText = "Simpan",
            CloseButtonText = "Batal"
        };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
        {
            await ViewModel.SaveVoucherAsync(new VoucherRequest
            {
                KodeVoucher = kode.Text.Trim(),
                Nilai = (decimal)nilai.Value,
                Jml = (int)jml.Value
            }, isEdit);
        }
    }
}

