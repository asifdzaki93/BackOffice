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
        MasterSelector.SelectedItem = TabBarang;
        ViewModel.SelectedTabIndex = 0;
        await Task.Delay(50);
        var match = ViewModel.Suppliers.FirstOrDefault(s => string.Equals(s.Kode, supplierCode, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
            ViewModel.SelectedPemasokOption = match;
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

    private async void Retry_Click(object sender, RoutedEventArgs e) =>
        await ViewModel.LoadCommand.ExecuteAsync(null);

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
        if (ViewModel.SelectedItem is not null)
            await OpenItemEditorAsync(ViewModel.SelectedItem.KodeBarang);
    }

    private async void AddButton_Click(object sender, RoutedEventArgs e) => await TriggerAddAsync();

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
        if (ViewModel.SelectedItem is not null)
            await OpenItemEditorAsync(ViewModel.SelectedItem.KodeBarang);
    }

    private async void ManageBundle_Click(object sender, RoutedEventArgs e)
    {
        var parent = ViewModel.SelectedItem;
        if (parent is null) return;

        var idCulture = System.Globalization.CultureInfo.GetCultureInfo("id-ID");
        var draft = ViewModel.PreviewBundleComponents
            .Select(c => new BundleDraftRow(c.KodeBarang, c.NamaBarang, c.Satuan, c.Jml, c.HrgBeli, c.Stok))
            .ToList();

        var warningBar = new InfoBar { IsOpen = false, IsClosable = true, Severity = InfoBarSeverity.Warning };
        var summaryText = new TextBlock { FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        var compListPanel = new StackPanel { Spacing = 6 };
        var searchResultsPanel = new StackPanel { Spacing = 4 };
        var syncHppChk = new CheckBox { Content = "Perbarui HRG_BELI & HPP paket induk mengikuti Total Estimasi HPP", IsChecked = false };

        void RebuildDraftUI()
        {
            compListPanel.Children.Clear();
            decimal totalHpp = 0m;
            int? minPkg = null;
            string? bottleneck = null;

            if (draft.Count == 0)
            {
                compListPanel.Children.Add(new TextBlock
                {
                    Text = "Belum ada komponen. Cari barang di bawah untuk menambahkan ke paket.",
                    FontSize = 12,
                    Opacity = 0.7
                });
            }

            foreach (var row in draft.ToList())
            {
                decimal sub = Math.Round(row.Jml * row.HrgBeli, 2);
                int maxPkg = row.Jml > 0 ? (int)Math.Floor(Math.Max(0m, row.Stok) / row.Jml) : 0;
                totalHpp += sub;
                if (minPkg is null || maxPkg < minPkg.Value) { minPkg = maxPkg; bottleneck = row.NamaBarang; }

                var grid = new Grid { ColumnSpacing = 8 };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var info = new StackPanel { Spacing = 1 };
                info.Children.Add(new TextBlock { Text = row.NamaBarang, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.Medium, TextTrimming = TextTrimming.CharacterEllipsis });
                info.Children.Add(new TextBlock { Text = $"{row.KodeBarang} · Stok {row.Stok:N0} {row.Satuan} · Est. HPP Rp {sub.ToString("N0", idCulture)}", FontSize = 11, Opacity = 0.75 });
                grid.Children.Add(info);

                var qtyBox = new NumberBox { Value = (double)row.Jml, Minimum = 0.01, Width = 104, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline };
                qtyBox.ValueChanged += (_, args) =>
                {
                    if (!double.IsNaN(args.NewValue) && args.NewValue > 0)
                    {
                        row.Jml = (decimal)args.NewValue;
                        RebuildDraftUI();
                    }
                };
                Grid.SetColumn(qtyBox, 1);
                grid.Children.Add(qtyBox);

                var delBtn = new Button { Content = "Hapus", Padding = new Thickness(8, 4, 8, 4) };
                delBtn.Click += (_, _) => { draft.Remove(row); RebuildDraftUI(); };
                Grid.SetColumn(delBtn, 2);
                grid.Children.Add(delBtn);

                compListPanel.Children.Add(new Border
                {
                    Padding = new Thickness(8, 6, 8, 6),
                    CornerRadius = new CornerRadius(6),
                    Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["CardSubtleBrush"],
                    Child = grid
                });
            }

            decimal estProfit = parent.HrgJual - totalHpp;
            decimal estMargin = totalHpp > 0 ? Math.Round(estProfit / totalHpp * 100m, 1) : 0m;
            int effPkg = draft.Count > 0 ? (minPkg ?? 0) : 0;
            summaryText.Text = $"Total Est. HPP: Rp {totalHpp.ToString("N0", idCulture)}  |  Harga Jual: Rp {parent.HrgJual.ToString("N0", idCulture)}\n" +
                               $"Est. Laba: Rp {estProfit.ToString("N0", idCulture)} ({estMargin:0.#}%)  |  Kapasitas Rakit Maks.: {effPkg:N0} paket" +
                               (string.IsNullOrWhiteSpace(bottleneck) ? "" : $" (batas: {bottleneck})");
        }

        var searchBox = new TextBox { Header = "Tambah Komponen (Cari Nama / Kode / Barcode)", PlaceholderText = "Ketik minimal 2 huruf lalu tekan Enter..." };
        var searchBtn = new Button { Content = "Cari", VerticalAlignment = VerticalAlignment.Bottom };
        var searchRow = new Grid { ColumnSpacing = 8 };
        searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        searchRow.Children.Add(searchBox);
        Grid.SetColumn(searchBtn, 1);
        searchRow.Children.Add(searchBtn);

        async Task DoSearchAsync()
        {
            var q = searchBox.Text.Trim();
            searchResultsPanel.Children.Clear();
            warningBar.IsOpen = false;
            if (q.Length < 2) return;

            var hits = await ViewModel.SearchItemsForBundleAsync(q);
            var existingCodes = draft.Select(d => d.KodeBarang).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var it in hits)
            {
                if (string.Equals(it.KodeBarang, parent.KodeBarang, StringComparison.OrdinalIgnoreCase)) continue;
                if (existingCodes.Contains(it.KodeBarang)) continue;

                bool isNestedBundle = !string.IsNullOrWhiteSpace(it.Jenis) && it.Jenis.Contains("Gabungan", StringComparison.OrdinalIgnoreCase);
                var addBtn = new Button
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(8, 5, 8, 5),
                    Content = $"{it.NamaBarang} ({it.KodeBarang}) — Stok {it.StokAkhir:N0} {it.Satuan} · HPP Rp {(it.Hpp > 0 ? it.Hpp : it.HrgBeli).ToString("N0", idCulture)}" + (isNestedBundle ? " [Barang Gabungan]" : "")
                };
                addBtn.Click += (_, _) =>
                {
                    if (isNestedBundle)
                    {
                        warningBar.Message = $"'{it.NamaBarang}' bertipe Barang Gabungan — tidak dapat dijadikan komponen paket lain (mencegah referensi melingkar).";
                        warningBar.IsOpen = true;
                        return;
                    }
                    draft.Add(new BundleDraftRow(it.KodeBarang, it.NamaBarang, string.IsNullOrWhiteSpace(it.Satuan) ? "PCS" : it.Satuan, 1m, it.Hpp > 0 ? it.Hpp : it.HrgBeli, it.StokAkhir));
                    searchResultsPanel.Children.Clear();
                    searchBox.Text = string.Empty;
                    RebuildDraftUI();
                };
                searchResultsPanel.Children.Add(addBtn);
            }
        }

        searchBtn.Click += async (_, _) => await DoSearchAsync();
        searchBox.KeyDown += async (_, args) => { if (args.Key == global::Windows.System.VirtualKey.Enter) await DoSearchAsync(); };

        RebuildDraftUI();

        var rootPanel = new StackPanel
        {
            Spacing = 10,
            MinWidth = 520,
            Children =
            {
                new TextBlock { Text = $"Paket: {parent.NamaBarang} ({parent.KodeBarang}) · HPP Tersimpan: Rp {(parent.Hpp > 0 ? parent.Hpp : parent.HrgBeli).ToString("N0", idCulture)}", FontSize = 12, Opacity = 0.85 },
                warningBar,
                compListPanel,
                searchRow,
                new ScrollViewer { MaxHeight = 140, Content = searchResultsPanel },
                summaryText,
                syncHppChk
            }
        };

        var dlg = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Editor Komponen Barang Gabungan",
            Content = new ScrollViewer { MaxHeight = 560, Content = rootPanel },
            PrimaryButtonText = "Simpan Komponen",
            CloseButtonText = "Batal",
            DefaultButton = ContentDialogButton.Primary
        };

        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
        {
            var req = draft.Select(d => new BundleComponentRequest { KodeBarang = d.KodeBarang, Jml = d.Jml }).ToList();
            await ViewModel.SaveBundleComponentsAsync(parent.KodeBarang, req, syncHppChk.IsChecked == true);
        }
    }

    private sealed class BundleDraftRow(string kodeBarang, string namaBarang, string satuan, decimal jml, decimal hrgBeli, decimal stok)
    {
        public string KodeBarang { get; } = kodeBarang;
        public string NamaBarang { get; } = namaBarang;
        public string Satuan { get; } = satuan;
        public decimal Jml { get; set; } = jml;
        public decimal HrgBeli { get; } = hrgBeli;
        public decimal Stok { get; } = stok;
    }

    private async void PromoPreview_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedItem is not null)
            await ShowPromoDialogAsync(ViewModel.SelectedItem.KodeBarang);
    }

    private async void BarcodePreview_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedItem is not null)
            await ShowBulkLabelDialogAsync([ViewModel.SelectedItem], "barcode_label");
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
        bool selectAll = SelectAllCheckBox.IsChecked == true;
        await ViewModel.SetAllFilteredSelectedAsync(selectAll);
        RefreshVisibleRowCheckboxes();
        SyncSelectAllHeaderState();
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
        var items = ViewModel.GetSelectedItems();
        if (items.Count > 0)
            await ShowBulkLabelDialogAsync(items, "pricetag");
    }

    private async void BulkBarcode_Click(object sender, RoutedEventArgs e)
    {
        var items = ViewModel.GetSelectedItems();
        if (items.Count > 0)
            await ShowBulkLabelDialogAsync(items, "barcode_label");
    }

    private async void BulkAttributes_Click(object sender, RoutedEventArgs e)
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

    private async void BulkPricing_Click(object sender, RoutedEventArgs e)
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

    private async void BulkActivate_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.BulkSetStatusAsync(true);
        SyncSelectAllHeaderState();
        RefreshVisibleRowCheckboxes();
    }

    private async void BulkDeactivate_Click(object sender, RoutedEventArgs e)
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

    private void BulkExportMenu_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout();
        var pdfItem = new MenuFlyoutItem { Text = "Ekspor ke PDF Siap Cetak" };
        pdfItem.Click += async (_, _) =>
        {
            var path = await ViewModel.ExportSelectedPdfAsync();
            if (!string.IsNullOrWhiteSpace(path))
            {
                BackOffice.Helpers.PrinterPrintHelper.OpenPdf(path);
                ViewModel.StatusMessage = $"PDF diekspor: {Path.GetFileName(path)}";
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

    private async void DeletePreview_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedItem is not null)
            await ConfirmDeleteItemAsync(ViewModel.SelectedItem);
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
        var listPanel = new StackPanel { Spacing = 6 };
        if (detail.Success && detail.Data is not null && detail.Data.ActivePromos.Count > 0)
        {
            foreach (var p in detail.Data.ActivePromos)
            {
                var op = p.TryGetValue("OPERATOR", out var ov) ? ov?.ToString() : ">=";
                var jml = p.TryGetValue("JUMLAH", out var jv) ? jv?.ToString() : "0";
                var jns = p.TryGetValue("JENIS_DISKON", out var dv) ? dv?.ToString() : "";
                var pct = p.TryGetValue("POTONGAN_PERSEN", out var pv) ? pv?.ToString() : "0";
                var rp = p.TryGetValue("POTONGAN_RP", out var rv) ? rv?.ToString() : "0";
                listPanel.Children.Add(new TextBlock
                {
                    FontSize = 12,
                    Text = $"• Qty {op} {jml} → {jns} (Pct: {pct}%, Rp: {rp})"
                });
            }
        }
        else
        {
            listPanel.Children.Add(new TextBlock { FontSize = 12, Text = "Belum ada promo qty aktif untuk barang ini." });
        }

        var opCombo = new ComboBox { Header = "Operator", SelectedIndex = 0, ItemsSource = new[] { ">=", ">", "=" } };
        var qtyBox = new NumberBox { Header = "Minimal Qty", Minimum = 1, Value = 12 };
        var jnsCombo = new ComboBox { Header = "Jenis Diskon", SelectedIndex = 0, ItemsSource = new[] { "Persentase", "Rupiah", "Harga Satuan" } };
        var valBox = new NumberBox { Header = "Nilai (% / Rp)", Minimum = 0, Value = 5 };
        var startPicker = new DatePicker { Header = "Dari Tanggal", Date = DateTimeOffset.Now };
        var endPicker = new DatePicker { Header = "Sampai Tanggal", Date = DateTimeOffset.Now.AddDays(30) };

        var body = new StackPanel { Spacing = 8, MinWidth = 380 };
        body.Children.Add(new TextBlock { FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Text = "Promo Qty Terdaftar" });
        body.Children.Add(listPanel);
        body.Children.Add(new MenuFlyoutSeparator());
        body.Children.Add(new TextBlock { FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Text = "Tambah Promo Qty Baru" });
        body.Children.Add(opCombo);
        body.Children.Add(qtyBox);
        body.Children.Add(jnsCombo);
        body.Children.Add(valBox);
        body.Children.Add(startPicker);
        body.Children.Add(endPicker);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Promo Barang — {kode}",
            Content = new ScrollViewer { Content = body, MaxHeight = 460 },
            PrimaryButtonText = "Simpan Promo",
            CloseButtonText = "Tutup"
        };

        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary)
        {
            var jns = jnsCombo.SelectedItem?.ToString() ?? "Persentase";
            var val = double.IsNaN(valBox.Value) ? 0m : (decimal)valBox.Value;
            var res = await ViewModel.SavePromoQtyAsync(new PromoQtyRequest
            {
                KodeBarang = kode,
                Operator = opCombo.SelectedItem?.ToString() ?? ">=",
                Jumlah = double.IsNaN(qtyBox.Value) ? 1m : (decimal)qtyBox.Value,
                JenisDiskon = jns,
                PotonganPersen = jns == "Persentase" ? val.ToString("0.##") : "0",
                PotonganRp = jns == "Rupiah" ? val : 0m,
                HargaSatuan = jns == "Harga Satuan" ? val : 0m,
                DariTgl = startPicker.Date.Date,
                SampaiTgl = endPicker.Date.Date
            });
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
            ViewModel.NavigateToPdfReportsCommand.Execute(null);
        }
    }

    // Keyboard Accelerators
    private async void AddAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await TriggerAddAsync();
    }

    private async void EditAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ViewModel.IsItemsTab && ViewModel.SelectedItem is not null)
        {
            args.Handled = true;
            await OpenItemEditorAsync(ViewModel.SelectedItem.KodeBarang);
        }
    }

    private async void RefreshAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await ViewModel.RefreshCommand.ExecuteAsync(null);
    }

    private void SearchAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        HeaderBar.Focus(FocusState.Programmatic);
    }

    private async void DeleteAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ViewModel.IsItemsTab && ViewModel.SelectedItem is not null)
        {
            args.Handled = true;
            await ConfirmDeleteItemAsync(ViewModel.SelectedItem);
        }
    }

    // CRUD Entitas Lain
    private async void EditGeneric_Click(object sender, RoutedEventArgs e)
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

    private async void DeleteGeneric_Click(object sender, RoutedEventArgs e)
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

    private async Task ShowSupplierDialogAsync(MasterRowModel? row)
    {
        var kode = new TextBox { Header = "Kode Pemasok", Text = row?.Kode ?? string.Empty, IsReadOnly = row is not null };
        var nama = new TextBox { Header = "Nama Pemasok", Text = row?.Nama ?? string.Empty };
        var alamat = new TextBox { Header = "Alamat", Text = row?.Raw?.GetString("ALAMAT", "") ?? string.Empty };
        var kota = new TextBox { Header = "Kota", Text = row?.Raw?.GetString("KOTA", "") ?? string.Empty };
        var noHp = new TextBox { Header = "No. HP", Text = row?.Raw?.GetString("NO_HP", "") ?? string.Empty };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(kode); panel.Children.Add(nama); panel.Children.Add(alamat); panel.Children.Add(kota); panel.Children.Add(noHp);

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = row is null ? "Tambah Pemasok" : "Ubah Pemasok", Content = panel, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
            await ViewModel.SaveGenericAsync("/api/master/suppliers", new { kodePemasok = kode.Text.Trim(), namaPemasok = nama.Text.Trim(), alamat = alamat.Text.Trim(), kota = kota.Text.Trim(), noHp = noHp.Text.Trim() }, "Pemasok");
    }

    private async Task ShowCustomerDialogAsync(MasterRowModel? row)
    {
        var kode = new TextBox { Header = "Kode Pelanggan", Text = row?.Kode ?? string.Empty, IsReadOnly = row is not null };
        var nama = new TextBox { Header = "Nama Pelanggan", Text = row?.Nama ?? string.Empty };
        var alamat = new TextBox { Header = "Alamat", Text = row?.Raw?.GetString("ALAMAT", "") ?? string.Empty };
        var noHp = new TextBox { Header = "No. HP", Text = row?.Raw?.GetString("NO_HP", "") ?? string.Empty };
        var plevel = new NumberBox { Header = "Level Harga (1-5)", Value = row?.Raw?.GetInt("PLEVEL") ?? 1, Minimum = 1, Maximum = 5 };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(kode); panel.Children.Add(nama); panel.Children.Add(alamat); panel.Children.Add(noHp); panel.Children.Add(plevel);

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = row is null ? "Tambah Pelanggan" : "Ubah Pelanggan", Content = panel, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
            await ViewModel.SaveGenericAsync("/api/master/customers", new { kodePelanggan = kode.Text.Trim(), namaPelanggan = nama.Text.Trim(), alamat = alamat.Text.Trim(), noHp = noHp.Text.Trim(), plevel = (int)plevel.Value }, "Pelanggan");
    }

    private async Task ShowEmployeeDialogAsync(MasterRowModel? row)
    {
        var kode = new TextBox { Header = "Kode Karyawan", Text = row?.Kode ?? string.Empty, IsReadOnly = row is not null };
        var nama = new TextBox { Header = "Nama Karyawan", Text = row?.Nama ?? string.Empty };
        var jabatan = new TextBox { Header = "Jabatan", Text = row?.Raw?.GetString("JABATAN", "") ?? string.Empty };
        var noHp = new TextBox { Header = "No. HP", Text = row?.Raw?.GetString("NO_HP", "") ?? string.Empty };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(kode); panel.Children.Add(nama); panel.Children.Add(jabatan); panel.Children.Add(noHp);

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = row is null ? "Tambah Karyawan" : "Ubah Karyawan", Content = panel, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
            await ViewModel.SaveGenericAsync("/api/master/employees", new { kodeKaryawan = kode.Text.Trim(), namaKaryawan = nama.Text.Trim(), jabatan = jabatan.Text.Trim(), noHp = noHp.Text.Trim() }, "Karyawan");
    }

    private async Task ShowServiceDialogAsync(MasterRowModel? row)
    {
        var dialog = new ServiceItemEditorDialog(row?.Kode, row?.Nama, row?.Raw?.GetDecimal("BIAYA") ?? 0, row is not null);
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
        var dialog = new SimpleLookupEditorDialog(
            row is null ? "Tambah Referensi" : "Ubah Referensi",
            "Kode",
            "Nama",
            row?.Kode,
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
