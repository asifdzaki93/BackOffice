using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;
using BackOffice.Views.Dialogs;

namespace BackOffice.Views.Pages;

public sealed partial class MasterPage : Page
{
    public MasterPageViewModel ViewModel { get; }

    public MasterPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<MasterPageViewModel>();
        DataContext = ViewModel;
        InitializeComponent();
        SyncContextualComboVisibility();
        ViewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(MasterPageViewModel.SelectedCount) or nameof(MasterPageViewModel.IsAllFilteredSelected) or nameof(MasterPageViewModel.Items))
                SyncSelectAllHeaderState();
        };
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            if (MasterSelector.SelectedItem is null || MasterSelector.SelectedItem.Visibility != Visibility.Visible)
            {
                var firstVisible = MasterSelector.Items.FirstOrDefault(i => i.Visibility == Visibility.Visible);
                if (firstVisible is not null)
                    MasterSelector.SelectedItem = firstVisible;
            }
            SyncContextualComboVisibility();
            await ViewModel.LoadCommand.ExecuteAsync(null);
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        ViewModel.CancelPendingOperations();
    }

    private void SyncContextualComboVisibility()
    {
        EmployeeModeCombo.Visibility = Visibility.Collapsed;
        RefEntityCombo.Visibility = ViewModel.IsReferencesTab ? Visibility.Visible : Visibility.Collapsed;
    }

    private void MasterSelector_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (!IsLoaded) return;
        if (sender.SelectedItem?.Tag is string tag && int.TryParse(tag, out var idx))
        {
            ViewModel.SelectedTabIndex = idx;
            SyncContextualComboVisibility();
            if (idx == 1) _ = SuppliersView.LoadAsync(ViewModel.ApiClient, ViewModel.SearchQuery);
            else if (idx == 2) _ = CustomersView.LoadAsync(ViewModel.ApiClient, ViewModel.SearchQuery);
            else if (idx == 3) _ = EmployeesView.LoadAsync(ViewModel.ApiClient, ViewModel.SearchQuery);
        }
    }

    private void Header_SearchSubmitted(object? sender, EventArgs e)
    {
        if (ViewModel.SelectedTabIndex == 1)
        {
            _ = SuppliersView.LoadAsync(ViewModel.ApiClient, ViewModel.SearchQuery);
            return;
        }
        if (ViewModel.SelectedTabIndex == 2)
        {
            _ = CustomersView.LoadAsync(ViewModel.ApiClient, ViewModel.SearchQuery);
            return;
        }
        if (ViewModel.SelectedTabIndex == 3)
        {
            _ = EmployeesView.LoadAsync(ViewModel.ApiClient, ViewModel.SearchQuery);
            return;
        }
        ViewModel.CurrentPage = 1;
        _ = ViewModel.LoadCommand.ExecuteAsync(null);
    }

    private void ChildView_StatusChanged(string msg) => ViewModel.StatusMessage = msg;
    private void ChildView_ErrorOccurred(string err) => ViewModel.ErrorMessage = err;

    private async void SuppliersView_ViewItemsRequested(string supplierCode)
    {
        try
        {
            MasterSelector.SelectedItem = TabBarang;
            ViewModel.SelectedTabIndex = 0;
            await Task.Delay(50);
            var match = ViewModel.Suppliers.FirstOrDefault(s => string.Equals(s.Kode, supplierCode, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                ViewModel.SelectedPemasokOption = match;
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.SuppliersView_ViewItemsRequested failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void SuppliersView_OpenPurchaseRequested(string supplierCode, string? noTrans) =>
        ViewModel.NavigateToPurchasing(supplierCode, noTrans);

    private void CustomersView_OpenSalesRequested(string customerCode, string? noTrans) =>
        ViewModel.NavigateToSales(customerCode: customerCode, noTrans: noTrans);

    private void EmployeesView_OpenSalesForCashierRequested(string cashierCode) =>
        ViewModel.NavigateToSales(cashierCode: cashierCode);

    private void KartuStokPreview_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedItem is not null && !string.IsNullOrWhiteSpace(ViewModel.SelectedItem.KodeBarang))
            ViewModel.NavigateToInventoryKartuStok(ViewModel.SelectedItem.KodeBarang);
    }

    private async void Retry_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.LoadCommand.ExecuteAsync(null); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.Retry_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void EmployeeModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (EmployeeModeCombo.SelectedItem is ComboBoxItem item && item.Tag is string mode)
            ViewModel.IsKaryawanMode = mode == "employees";
    }

    private void RefEntityCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RefEntityCombo.SelectedItem is ComboBoxItem item && item.Tag is string entity)
            ViewModel.SelectedRefEntity = entity;
    }

    private void PrintPdfShortcut_Click(object sender, RoutedEventArgs e) =>
        ViewModel.NavigateToPdfReportsCommand.Execute(null);

    private void ItemsList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is ItemDto item)
            ViewModel.SelectItemForPreview(item);
    }

    private async void ItemsList_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedItem is not null)
                await OpenItemEditorAsync(ViewModel.SelectedItem.KodeBarang);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.ItemsList_DoubleTapped failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void AddButton_Click(object sender, RoutedEventArgs e) 
    {
        try { await TriggerAddAsync(); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.AddButton_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async Task TriggerAddAsync()
    {
        switch (ViewModel.SelectedTabIndex)
        {
            case 0: await OpenItemEditorAsync(null); break;
            case 1: await SuppliersView.OpenEditorAsync(null); break;
            case 2: await CustomersView.OpenEditorAsync(null); break;
            case 3: await EmployeesView.OpenEditorAsync(null); break;
            case 4:
                if (ViewModel.SelectedRefEntity == "services") await ShowServiceDialogAsync(null);
                else await ShowReferenceDialogAsync(null);
                break;
        }
    }

    private async Task OpenItemEditorAsync(string? kode)
    {
        string? promoKodeToOpen = null;
        var dialog = new ItemEditorDialog { XamlRoot = XamlRoot };
        dialog.OpenPromoRequested = k =>
        {
            promoKodeToOpen = k;
            dialog.Hide();
        };
        await dialog.InitializeAsync(kode);
        await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog);

        if (dialog.ViewModel.SavedAtLeastOnce)
            await ViewModel.ReloadAfterEditorAsync(dialog.ViewModel.LastSavedKode);

        if (!string.IsNullOrWhiteSpace(promoKodeToOpen))
            await ShowPromoDialogAsync(promoKodeToOpen);
    }

    private async void EditPreview_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedItem is not null)
                await OpenItemEditorAsync(ViewModel.SelectedItem.KodeBarang);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.EditPreview_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ManageBundle_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var parent = ViewModel.SelectedItem;
            if (parent is null) return;
            try
            {
                var dialog = new BundleEditorDialog(
                    parent,
                    ViewModel.PreviewBundleComponents,
                    q => ViewModel.SearchItemsForBundleAsync(q));

                if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                        .GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                        .ShowDialogAsync(App.MainWindow, dialog, 660) == ContentDialogResult.Primary)
                {
                    await ViewModel.SaveBundleComponentsAsync(parent.KodeBarang, dialog.BuildComponentsRequest(), dialog.SyncHpp);
                }
            }
            catch (Exception ex)
            {
                Serilog.Log.Error(ex, "MasterPage.ManageBundle_Click failed");
                ViewModel.ErrorMessage = ex.Message;
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.ManageBundle_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void PromoPreview_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedItem is not null)
                await ShowPromoDialogAsync(ViewModel.SelectedItem.KodeBarang);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.PromoPreview_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void BarcodePreview_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedItem is not null)
                await ShowBulkLabelDialogAsync([ViewModel.SelectedItem], "barcode_label");
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.BarcodePreview_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void RowSelectCheckBox_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox chk && chk.Tag is ItemDto item)
            chk.IsChecked = ViewModel.IsItemSelected(item.KodeBarang);
    }

    private void RowSelectCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox chk && chk.Tag is ItemDto item)
        {
            ViewModel.SetItemSelected(item, chk.IsChecked == true);
            SyncSelectAllHeaderState();
        }
    }

    private async void SelectAllCheckBox_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            bool selectAll = SelectAllCheckBox.IsChecked == true;
            await ViewModel.SetAllFilteredSelectedAsync(selectAll);
            RefreshVisibleRowCheckboxes();
            SyncSelectAllHeaderState();
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.SelectAllCheckBox_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void ClearSelection_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ClearSelection();
        SelectAllCheckBox.IsChecked = false;
        RefreshVisibleRowCheckboxes();
    }

    private void SyncSelectAllHeaderState()
    {
        if (ViewModel.Items is null || ViewModel.Items.Count == 0)
        {
            SelectAllCheckBox.IsChecked = false;
            return;
        }
        if (ViewModel.IsAllFilteredSelected)
        {
            SelectAllCheckBox.IsChecked = true;
            return;
        }
        if (ViewModel.SelectedCount == 0)
        {
            SelectAllCheckBox.IsChecked = false;
            return;
        }
        bool allFilteredCountMatched = ViewModel.TotalItems > 0 && ViewModel.SelectedCount >= ViewModel.TotalItems;
        SelectAllCheckBox.IsChecked = allFilteredCountMatched ? true : null;
    }

    private void RefreshVisibleRowCheckboxes()
    {
        foreach (var item in ItemsList.Items)
        {
            if (ItemsList.ContainerFromItem(item) is ListViewItem container)
            {
                var chk = FindChildCheckBox(container);
                if (chk is not null && chk.Tag is ItemDto dto)
                    chk.IsChecked = ViewModel.IsItemSelected(dto.KodeBarang);
            }
        }
    }

    private static CheckBox? FindChildCheckBox(DependencyObject parent)
    {
        int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is CheckBox cb) return cb;
            var found = FindChildCheckBox(child);
            if (found is not null) return found;
        }
        return null;
    }

    private async Task ShowBulkLabelDialogAsync(IEnumerable<ItemDto> items, string template)
    {
        try
        {
            var dialog = new BulkBarcodeDialog(ViewModel.ApiClient, items, template) { XamlRoot = XamlRoot };
            await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog);
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = $"Gagal membuka dialog cetak: {ex.Message}";
        }
    }

    private async void BulkPriceTag_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var items = ViewModel.GetSelectedItems();
            if (items.Count > 0)
                await ShowBulkLabelDialogAsync(items, "pricetag");
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.BulkPriceTag_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void BulkBarcode_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var items = ViewModel.GetSelectedItems();
            if (items.Count > 0)
                await ShowBulkLabelDialogAsync(items, "barcode_label");
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.BulkBarcode_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void BulkAttributes_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var codes = ViewModel.GetSelectedCodes();
            if (codes.Count == 0) return;
            var dialog = new BulkAttributesDialog(
                codes,
                ViewModel.Divisions,
                ViewModel.AllGroups.Count > 0 ? ViewModel.AllGroups : ViewModel.FilteredGroups,
                ViewModel.Racks,
                ViewModel.Suppliers,
                ViewModel.Units)
            { XamlRoot = XamlRoot };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && dialog.ResultRequest is not null)
            {
                await ViewModel.BulkApplyAttributesAsync(dialog.ResultRequest);
                SyncSelectAllHeaderState();
                RefreshVisibleRowCheckboxes();
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.BulkAttributes_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void BulkPricing_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var codes = ViewModel.GetSelectedCodes();
            if (codes.Count == 0) return;
            var dialog = new BulkPricingDialog(ViewModel.ApiClient, codes) { XamlRoot = XamlRoot };
            await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog);
            if (dialog.AppliedResult is not null)
            {
                ViewModel.StatusMessage = $"{dialog.AppliedResult.Affected} barang berhasil diubah harganya (tercatat di USR_LOG).";
                ViewModel.ClearSelection();
                await ViewModel.RefreshAsync();
                SyncSelectAllHeaderState();
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.BulkPricing_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void BulkActivate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await ViewModel.BulkSetStatusAsync(true);
            SyncSelectAllHeaderState();
            RefreshVisibleRowCheckboxes();
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.BulkActivate_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void BulkDeactivate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var count = ViewModel.SelectedCount;
            if (count == 0) return;
            bool confirmed = await TypedConfirmDialog.ConfirmCountAsync(
                XamlRoot,
                "Konfirmasi Nonaktifkan Massal",
                $"Apakah Anda yakin ingin menonaktifkan {count:N0} barang terpilih? Barang nonaktif tidak akan muncul di kasir sampai diaktifkan kembali.",
                count,
                "Nonaktifkan Sekarang",
                "Perubahan akan langsung tercatat di USR_LOG.");
            if (!confirmed) return;

            await ViewModel.BulkSetStatusAsync(false);
            SyncSelectAllHeaderState();
            RefreshVisibleRowCheckboxes();
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.BulkDeactivate_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void BulkExportMenu_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout();
        var pdfItem = new MenuFlyoutItem { Text = "Ekspor ke PDF Siap Cetak" };
        pdfItem.Click += async (_, _) =>
        {
            var path = await ViewModel.ExportSelectedPdfAsync();
            if (!string.IsNullOrWhiteSpace(path))
            {
                await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                    .GetRequiredService<BackOffice.Contracts.Services.IPdfViewerService>()
                    .OpenPdfFileAsync(path, "Katalog Barang Terpilih", BackOffice.Contracts.Services.PdfPrintProfile.DocumentA4);
                ViewModel.StatusMessage = $"PDF dibuka di penampil: {Path.GetFileName(path)}";
            }
        };
        var csvItem = new MenuFlyoutItem { Text = "Ekspor ke CSV (Excel)" };
        csvItem.Click += async (_, _) =>
        {
            var path = await ViewModel.ExportSelectedCsvAsync();
            if (!string.IsNullOrWhiteSpace(path))
                ViewModel.StatusMessage = $"CSV disimpan di: {path}";
        };
        menu.Items.Add(pdfItem);
        menu.Items.Add(csvItem);
        if (sender is FrameworkElement fe)
            menu.ShowAt(fe);
    }

    private async void BulkDelete_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var count = ViewModel.SelectedCount;
            if (count == 0) return;
            bool confirmed = await TypedConfirmDialog.ConfirmCountAsync(
                XamlRoot,
                "Konfirmasi Hapus / Nonaktifkan Massal",
                $"Apakah Anda yakin ingin memproses hapus / nonaktifkan {count:N0} barang terpilih?\n\nBarang yang sudah memiliki riwayat transaksi akan dinonaktifkan (AKTIF = 0), yang belum pernah transaksi akan dihapus fisik.",
                count,
                "Proses Sekarang",
                "Tindakan ini tidak dapat dibatalkan otomatis. Semua tercatat di USR_LOG.");
            if (!confirmed) return;

            await ViewModel.BulkDeleteSelectedAsync();
            SyncSelectAllHeaderState();
            RefreshVisibleRowCheckboxes();
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.BulkDelete_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void DeletePreview_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedItem is not null)
                await ConfirmDeleteItemAsync(ViewModel.SelectedItem);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.DeletePreview_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async Task ConfirmDeleteItemAsync(ItemDto item)
    {
        var confirm = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Hapus Produk",
            Content = $"Hapus atau nonaktifkan {item.NamaBarang} ({item.KodeBarang})?\n\nJika sudah memiliki transaksi, produk akan dinonaktifkan agar riwayat tetap aman.",
            PrimaryButtonText = "Hapus",
            CloseButtonText = "Batal"
        };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, confirm) == ContentDialogResult.Primary)
            await ViewModel.DeleteItemAsync(item.KodeBarang);
    }

    private async Task ShowPromoDialogAsync(string kode)
    {
        var detail = await ViewModel.GetItemDetailAsync(kode);
        var lines = new List<string>();
        if (detail.Success && detail.Data is not null && detail.Data.ActivePromos.Count > 0)
        {
            foreach (var p in detail.Data.ActivePromos)
            {
                var op = p.TryGetValue("OPERATOR", out var ov) ? ov?.ToString() : ">=";
                var jml = p.TryGetValue("JUMLAH", out var jv) ? jv?.ToString() : "0";
                var jns = p.TryGetValue("JENIS_DISKON", out var dv) ? dv?.ToString() : "";
                var pct = p.TryGetValue("POTONGAN_PERSEN", out var pv) ? pv?.ToString() : "0";
                var rp = p.TryGetValue("POTONGAN_RP", out var rv) ? rv?.ToString() : "0";
                lines.Add($"• Qty {op} {jml} → {jns} (Pct: {pct}%, Rp: {rp})");
            }
        }

        var dialog = new ItemPromoEditorDialog(kode, lines);
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                .GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                .ShowDialogAsync(App.MainWindow, dialog, 480) == ContentDialogResult.Primary)
        {
            var res = await ViewModel.SavePromoQtyAsync(dialog.BuildRequest());
            if (res.Success) ViewModel.StatusMessage = $"Promo qty untuk {kode} tersimpan.";
            else ViewModel.ErrorMessage = res.Error ?? "Gagal menyimpan promo.";
        }
    }

    private async Task ShowBarcodeDialogAsync(ItemDto item)
    {
        var barcodeValue = string.IsNullOrWhiteSpace(item.Barcode2) ? (item.Barcode ?? string.Empty) : item.Barcode2;
        var dialog = new ItemBarcodeEditorDialog(item.NamaBarang, item.KodeBarang, barcodeValue, item.HrgJualText);
        var result = await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
            .GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
            .ShowDialogAsync(App.MainWindow, dialog, 420);
        if (result == ContentDialogResult.Primary)
        {
            var res = await ViewModel.GetBarcodePayloadAsync(item.KodeBarang, dialog.Copies);
            if (res.Success) ViewModel.StatusMessage = $"Payload barcode {dialog.Copies} label untuk {item.KodeBarang} siap dicetak.";
            else ViewModel.ErrorMessage = res.Error ?? "Gagal menyiapkan payload barcode.";
        }
        else if (result == ContentDialogResult.Secondary)
        {
            var api = CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                .GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
            var bcSettings = BackOffice.Infrastructure.Models.BarcodePrinterSettings.Load();
            var pdfRes = await api.DownloadBarcodePdfAsync(new BackOffice.Infrastructure.Api.Models.BarcodePdfRequest
            {
                Items = [new BackOffice.Infrastructure.Api.Models.BarcodePdfItemRequest { KodeBarang = item.KodeBarang, Copies = dialog.Copies }],
                PaperMode = "roll",
                Preset = "thermal_33x15_2col",
                Template = "barcode",
                LabelWidthMm = 33f,
                LabelHeightMm = 15f,
                Columns = 2,
                HorizontalGapMm = 2f,
                VerticalGapMm = 2f,
                PageMarginLeftMm = 1.5f,
                PageMarginTopMm = 0f,
                StoreName = bcSettings.StoreName,
                ShowStoreName = true,
                ShowName = true,
                ShowPrice = true,
                ShowUnit = true
            });
            if (pdfRes.Success && pdfRes.Data is { Length: > 0 })
            {
                CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                    .GetRequiredService<BackOffice.Contracts.Services.IPdfViewerService>()
                    .OpenPdfBytes(pdfRes.Data, $"Barcode · {item.KodeBarang}", $"barcode_{item.KodeBarang}.pdf", BackOffice.Contracts.Services.PdfPrintProfile.BarcodeLabel, $"bc:{item.KodeBarang}");
            }
            else
            {
                ViewModel.ErrorMessage = pdfRes.Error ?? "Gagal membuat PDF label barcode.";
            }
        }
    }

    // Keyboard Accelerators
    private async void AddAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        try
        {
            args.Handled = true;
            await TriggerAddAsync();
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.AddAccelerator_Invoked failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void EditAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        try
        {
            if (ViewModel.IsItemsTab && ViewModel.SelectedItem is not null)
            {
                args.Handled = true;
                await OpenItemEditorAsync(ViewModel.SelectedItem.KodeBarang);
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.EditAccelerator_Invoked failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void RefreshAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        try
        {
            args.Handled = true;
            await ViewModel.RefreshCommand.ExecuteAsync(null);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.RefreshAccelerator_Invoked failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void SearchAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        HeaderBar.Focus(FocusState.Programmatic);
    }

    private async void DeleteAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        try
        {
            if (ViewModel.IsItemsTab && ViewModel.SelectedItem is not null)
            {
                args.Handled = true;
                await ConfirmDeleteItemAsync(ViewModel.SelectedItem);
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.DeleteAccelerator_Invoked failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    // CRUD Entitas Lain
    private async void EditGeneric_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if ((sender as FrameworkElement)?.Tag is not MasterRowModel row) return;
            switch (ViewModel.SelectedTabIndex)
            {
                case 1: await ShowSupplierDialogAsync(row); break;
                case 2: await ShowCustomerDialogAsync(row); break;
                case 3:
                    if (ViewModel.IsKaryawanMode) await ShowEmployeeDialogAsync(row);
                    else await ShowServiceDialogAsync(row);
                    break;
                case 4: await ShowReferenceDialogAsync(row); break;
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.EditGeneric_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void DeleteGeneric_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if ((sender as FrameworkElement)?.Tag is not MasterRowModel row) return;
            string? endpoint = ViewModel.SelectedTabIndex switch
            {
                1 => $"/api/master/suppliers/{Uri.EscapeDataString(row.Kode)}",
                2 => $"/api/master/customers/{Uri.EscapeDataString(row.Kode)}",
                4 when ViewModel.SelectedRefEntity is "divisions" or "groups" or "units" or "racks" or "warehouses" or "banks" or "branches" or "services"
                    => $"/api/master/{ViewModel.SelectedRefEntity}/{Uri.EscapeDataString(row.Kode)}",
                _ => null
            };
            if (endpoint is null) return;

            var confirm = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Konfirmasi Hapus",
                Content = $"Hapus / nonaktifkan {row.Nama} ({row.Kode})?",
                PrimaryButtonText = "Hapus",
                CloseButtonText = "Batal"
            };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, confirm) == ContentDialogResult.Primary)
                await ViewModel.DeleteGenericAsync(endpoint, row.Nama);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "MasterPage.DeleteGeneric_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async Task ShowSupplierDialogAsync(MasterRowModel? row)
    {
        SupplierListItemDto? existing = row is null ? null : new SupplierListItemDto
        {
            KodePemasok = row.Kode,
            NamaPemasok = row.Nama,
            Alamat = row.Raw?.GetString("ALAMAT", "") ?? string.Empty,
            Kota = row.Raw?.GetString("KOTA", "") ?? string.Empty,
            NoHp = row.Raw?.GetString("NO_HP", "") ?? string.Empty,
            NoTlp = row.Raw?.GetString("NO_TLP", "") ?? string.Empty,
            Email = row.Raw?.GetString("EMAIL", "") ?? string.Empty,
            Aktif = row.Raw?.GetInt("AKTIF") ?? 1
        };

        var dialog = new SupplierEditorDialog(ViewModel.ApiClient);
        await dialog.InitializeAsync(existing);
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                .GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                .ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && dialog.ResultRequest is not null)
        {
            await ViewModel.SaveGenericAsync("/api/master/suppliers", dialog.ResultRequest, "Pemasok");
        }
    }

    private async Task ShowCustomerDialogAsync(MasterRowModel? row)
    {
        CustomerListItemDto? existing = row is null ? null : new CustomerListItemDto
        {
            KodePelanggan = row.Kode,
            NamaPelanggan = row.Nama,
            Alamat = row.Raw?.GetString("ALAMAT", "") ?? string.Empty,
            Kota = row.Raw?.GetString("KOTA", "") ?? string.Empty,
            NoHp = row.Raw?.GetString("NO_HP", "") ?? string.Empty,
            NoTlp = row.Raw?.GetString("NO_TLP", "") ?? string.Empty,
            Email = row.Raw?.GetString("EMAIL", "") ?? string.Empty,
            Plevel = row.Raw?.GetString("PLEVEL", "Level 1") ?? "Level 1",
            Aktif = row.Raw?.GetInt("AKTIF") ?? 1
        };

        var dialog = new CustomerEditorDialog(ViewModel.ApiClient);
        await dialog.InitializeAsync(existing);
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                .GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                .ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && dialog.ResultRequest is not null)
        {
            await ViewModel.SaveGenericAsync("/api/master/customers", dialog.ResultRequest, "Pelanggan");
        }
    }

    private async Task ShowEmployeeDialogAsync(MasterRowModel? row)
    {
        EmployeeListItemDto? existing = row is null ? null : new EmployeeListItemDto
        {
            KodeKaryawan = row.Kode,
            NamaKaryawan = row.Nama,
            Jabatan = row.Raw?.GetString("JABATAN", "") ?? string.Empty,
            Alamat = row.Raw?.GetString("ALAMAT", "") ?? string.Empty,
            Kota = row.Raw?.GetString("KOTA", "") ?? string.Empty,
            NoHp = row.Raw?.GetString("NO_HP", "") ?? string.Empty,
            NoTlp = row.Raw?.GetString("NO_TLP", "") ?? string.Empty,
            Email = row.Raw?.GetString("EMAIL", "") ?? string.Empty,
            Aktif = row.Raw?.GetInt("AKTIF") ?? 1
        };

        var dialog = new EmployeeEditorDialog(ViewModel.ApiClient);
        await dialog.InitializeAsync(existing);
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                .GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                .ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && dialog.ResultRequest is not null)
        {
            await ViewModel.SaveGenericAsync("/api/master/employees", dialog.ResultRequest, "Karyawan");
        }
    }

    private async Task ShowServiceDialogAsync(MasterRowModel? row)
    {
        string? initialCode = row?.Kode;
        if (row is null)
        {
            var next = await ViewModel.ApiClient.GetNextCodeAsync("/api/master/services/next-code");
            if (next.Success && !string.IsNullOrWhiteSpace(next.Data?.NextCode))
                initialCode = next.Data.NextCode;
        }
        var dialog = new ServiceItemEditorDialog(initialCode, row?.Nama, row?.Raw?.GetDecimal("BIAYA") ?? 0, row is not null);
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                .GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                .ShowDialogAsync(App.MainWindow, dialog, 440) == ContentDialogResult.Primary &&
            !string.IsNullOrWhiteSpace(dialog.CodeValue))
        {
            await ViewModel.SaveGenericAsync("/api/master/services", new { kodeService = dialog.CodeValue, namaService = dialog.NameValue, biaya = dialog.FeeValue }, "Jasa");
        }
    }

    private async Task ShowReferenceDialogAsync(MasterRowModel? row)
    {
        string? initialCode = row?.Kode;
        if (row is null && ViewModel.SelectedRefEntity is "divisions" or "groups" or "racks" or "branches" or "warehouses")
        {
            var next = await ViewModel.ApiClient.GetNextCodeAsync($"/api/master/{ViewModel.SelectedRefEntity}/next-code");
            if (next.Success && !string.IsNullOrWhiteSpace(next.Data?.NextCode))
                initialCode = next.Data.NextCode;
        }
        var dialog = new SimpleLookupEditorDialog(
            row is null ? "Tambah Referensi" : "Ubah Referensi",
            "Kode",
            "Nama",
            initialCode,
            row?.Nama,
            isEdit: row is not null,
            extraLabel: ViewModel.SelectedRefEntity == "groups" ? "Kode Divisi" : null,
            initialExtra: row?.Raw?.GetString("KODE_DIVISI", ""));

        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
                .GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                .ShowDialogAsync(App.MainWindow, dialog, 440) == ContentDialogResult.Primary &&
            !string.IsNullOrWhiteSpace(dialog.CodeValue))
        {
            object payload = ViewModel.SelectedRefEntity switch
            {
                "divisions" => new { kodeDivisi = dialog.CodeValue, namaDivisi = dialog.NameValue },
                "groups" => new { kodeKelompok = dialog.CodeValue, namaKelompok = dialog.NameValue, kodeDivisi = dialog.ExtraValue },
                "units" => new { kodeSatuan = dialog.CodeValue, namaSatuan = dialog.NameValue },
                "warehouses" => new { kodeGudang = dialog.CodeValue, namaGudang = dialog.NameValue },
                "racks" => new { kodeRak = dialog.CodeValue, namaRak = dialog.NameValue },
                "banks" => new { kodeBank = dialog.CodeValue, namaBank = dialog.NameValue },
                _ => new { kodeCabang = dialog.CodeValue, namaCabang = dialog.NameValue }
            };
            await ViewModel.SaveGenericAsync($"/api/master/{ViewModel.SelectedRefEntity}", payload, "Referensi");
        }
    }
}
