using System.Text;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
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

    private async void Header_SearchSubmitted(object? sender, EventArgs e)
    {
        try { await ViewModel.LoadCommand.ExecuteAsync(null); }
        catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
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

    private async void InventoryList_ItemClick(object sender, ItemClickEventArgs e)
    {
        try
        {
            if (e.ClickedItem is InventoryRowModel row)
                await ViewModel.OpenRowDetailAsync(row);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.InventoryList_ItemClick failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void RowCheck_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { Tag: InventoryRowModel row })
            ViewModel.ToggleSelectRow(row);
    }

    private async void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox cb) return;
        try
        {
            await ViewModel.SetAllFilteredSelectedAsync(cb.IsChecked == true);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.SelectAll_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void ClearSelection_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ClearSelection();
        SelectAllChk.IsChecked = false;
    }

    private async void BulkThresholds_Click(object sender, RoutedEventArgs e)
    {
        var selected = ViewModel.GetSelectedRows();
        if (selected.Count == 0) return;

        try
        {
            var chkMin = new CheckBox { Content = "Ubah Stok Minimum", IsChecked = true, VerticalAlignment = VerticalAlignment.Center };
            var numMin = new NumberBox { Header = "Stok Min", Minimum = 0, Value = (double)selected[0].RawStokMin, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
            chkMin.Checked += (_, _) => numMin.IsEnabled = true;
            chkMin.Unchecked += (_, _) => numMin.IsEnabled = false;

            var chkMax = new CheckBox { Content = "Ubah Stok Maksimum", IsChecked = false, VerticalAlignment = VerticalAlignment.Center };
            var numMax = new NumberBox { Header = "Stok Maks", Minimum = 0, Value = (double)selected[0].RawStokMaks, IsEnabled = false, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
            chkMax.Checked += (_, _) => numMax.IsEnabled = true;
            chkMax.Unchecked += (_, _) => numMax.IsEnabled = false;

            var chkReorder = new CheckBox { Content = "Ubah Jumlah Reorder", IsChecked = false, VerticalAlignment = VerticalAlignment.Center };
            var numReorder = new NumberBox { Header = "Jml Reorder", Minimum = 0, Value = (double)selected[0].RawJmlReorder, IsEnabled = false, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
            chkReorder.Checked += (_, _) => numReorder.IsEnabled = true;
            chkReorder.Unchecked += (_, _) => numReorder.IsEnabled = false;

            var panel = new StackPanel { Spacing = 10 };
            panel.Children.Add(new TextBlock
            {
                Text = $"Terapkan perubahan batas stok hanya pada kolom yang dicentang untuk {selected.Count} barang terpilih.",
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.8,
                FontSize = 12
            });
            panel.Children.Add(chkMin);
            panel.Children.Add(numMin);
            panel.Children.Add(chkMax);
            panel.Children.Add(numMax);
            panel.Children.Add(chkReorder);
            panel.Children.Add(numReorder);

            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Set Stok Min / Maks / Reorder Masal",
                Content = panel,
                PrimaryButtonText = "Terapkan",
                CloseButtonText = "Batal"
            };

            if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                    .ShowDialogAsync(App.MainWindow, dialog, 440) == ContentDialogResult.Primary)
            {
                decimal? minVal = chkMin.IsChecked == true && !double.IsNaN(numMin.Value) ? (decimal)Math.Max(0, numMin.Value) : null;
                decimal? maxVal = chkMax.IsChecked == true && !double.IsNaN(numMax.Value) ? (decimal)Math.Max(0, numMax.Value) : null;
                decimal? reorderVal = chkReorder.IsChecked == true && !double.IsNaN(numReorder.Value) ? (decimal)Math.Max(0, numReorder.Value) : null;
                if (!minVal.HasValue && !maxVal.HasValue && !reorderVal.HasValue)
                {
                    ViewModel.ErrorMessage = "Centang minimal 1 kolom untuk diperbarui.";
                    return;
                }
                var kodes = selected.Select(r => r.Col1).ToList();
                await ViewModel.BulkUpdateThresholdsAsync(kodes, minVal, maxVal, reorderVal);
                SelectAllChk.IsChecked = false;
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.BulkThresholds_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void BulkExpiry_Click(object sender, RoutedEventArgs e)
    {
        var selected = ViewModel.GetSelectedRows();
        if (selected.Count == 0) return;

        try
        {
            var datePicker = new CalendarDatePicker
            {
                Header = "Tanggal Expired Baru",
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Date = DateTimeOffset.Now.AddMonths(3)
            };
            var clearChk = new CheckBox { Content = "Kosongkan / hapus tanggal expired" };
            clearChk.Checked += (_, _) => datePicker.IsEnabled = false;
            clearChk.Unchecked += (_, _) => datePicker.IsEnabled = true;

            var panel = new StackPanel { Spacing = 10 };
            panel.Children.Add(new TextBlock
            {
                Text = $"Atur tanggal kadaluarsa sekaligus untuk {selected.Count} barang terpilih.",
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.8,
                FontSize = 12
            });
            panel.Children.Add(datePicker);
            panel.Children.Add(clearChk);

            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Set Tanggal Expired Masal",
                Content = panel,
                PrimaryButtonText = "Simpan",
                CloseButtonText = "Batal"
            };

            if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                    .ShowDialogAsync(App.MainWindow, dialog, 420) == ContentDialogResult.Primary)
            {
                bool clear = clearChk.IsChecked == true;
                if (!clear && !datePicker.Date.HasValue)
                {
                    ViewModel.ErrorMessage = "Pilih tanggal expired terlebih dahulu.";
                    return;
                }
                var kodes = selected.Select(r => r.Col1).ToList();
                await ViewModel.BulkUpdateExpiryAsync(kodes, clear ? null : datePicker.Date!.Value.DateTime, clear);
                SelectAllChk.IsChecked = false;
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.BulkExpiry_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void BulkWarehouseMut_Click(object sender, RoutedEventArgs e)
    {
        var selected = ViewModel.GetSelectedRows();
        if (selected.Count == 0) return;

        try
        {
            var asalCombo = new ComboBox { Header = "Gudang Asal", HorizontalAlignment = HorizontalAlignment.Stretch };
            var tujuanCombo = new ComboBox { Header = "Gudang Tujuan", HorizontalAlignment = HorizontalAlignment.Stretch };
            var whs = ViewModel.Warehouses.Where(w => !string.IsNullOrWhiteSpace(w.Kode)).ToList();
            if (whs.Count == 0)
            {
                whs.Add(new FilterOption("GD01", "GD01"));
                whs.Add(new FilterOption("GD02", "GD02"));
            }
            foreach (var w in whs)
            {
                asalCombo.Items.Add(w.Kode);
                tujuanCombo.Items.Add(w.Kode);
            }
            asalCombo.SelectedIndex = 0;
            tujuanCombo.SelectedIndex = whs.Count > 1 ? 1 : 0;

            var gridWh = new Grid { ColumnSpacing = 8 };
            gridWh.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            gridWh.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(asalCombo, 0);
            Grid.SetColumn(tujuanCombo, 1);
            gridWh.Children.Add(asalCombo);
            gridWh.Children.Add(tujuanCombo);

            var qtyInputs = new List<(string Kode, NumberBox Box)>();
            var listPanel = new StackPanel { Spacing = 6 };
            foreach (var r in selected)
            {
                var rowGrid = new Grid { ColumnSpacing = 8 };
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(105) });

                var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                label.Children.Add(new TextBlock { Text = r.Col2, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                label.Children.Add(new TextBlock { Text = $"{r.Col1} · Stok: {r.RawStok:N0}", FontSize = 10.5, Opacity = 0.7 });

                var qtyBox = new NumberBox { Minimum = 0, Value = 1, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
                Grid.SetColumn(label, 0);
                Grid.SetColumn(qtyBox, 1);
                rowGrid.Children.Add(label);
                rowGrid.Children.Add(qtyBox);
                listPanel.Children.Add(rowGrid);
                qtyInputs.Add((r.Col1, qtyBox));
            }

            var root = new StackPanel { Spacing = 10 };
            root.Children.Add(gridWh);
            root.Children.Add(new ScrollViewer { MaxHeight = 280, Content = listPanel });

            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"Mutasi Gudang Masal ({selected.Count} barang)",
                Content = root,
                PrimaryButtonText = "Proses Mutasi",
                CloseButtonText = "Batal"
            };

            if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                    .ShowDialogAsync(App.MainWindow, dialog, 520) == ContentDialogResult.Primary)
            {
                var asal = asalCombo.SelectedItem?.ToString() ?? "GD01";
                var tujuan = tujuanCombo.SelectedItem?.ToString() ?? "GD02";
                var items = qtyInputs
                    .Where(x => !double.IsNaN(x.Box.Value) && x.Box.Value > 0)
                    .Select(x => new QtyItemRequest { KodeBarang = x.Kode, Qty = (decimal)x.Box.Value })
                    .ToList();
                if (items.Count == 0)
                {
                    ViewModel.ErrorMessage = "Minimal 1 barang harus memiliki qty mutasi > 0.";
                    return;
                }
                if (await ViewModel.SaveWarehouseMutationAsync(new WarehouseMutationRequest
                {
                    GudangAsal = asal,
                    GudangTujuan = tujuan,
                    Items = items
                }))
                {
                    ViewModel.ClearSelection();
                    SelectAllChk.IsChecked = false;
                }
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.BulkWarehouseMut_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void BulkCreatePo_Click(object sender, RoutedEventArgs e)
    {
        var selected = ViewModel.GetSelectedRows();
        if (selected.Count == 0) return;

        var lines = selected.Select(r =>
        {
            int qty = r.RawJmlReorder > 0
                ? (int)Math.Ceiling(r.RawJmlReorder)
                : (r.RawStokMaks > r.RawStok ? (int)Math.Ceiling(r.RawStokMaks - r.RawStok) : 1);
            return new AiSuggestedPoLineNav(r.Col1, r.Col2, Math.Max(1, qty), r.RawSatuan, r.RawHrgBeli);
        }).ToList();

        var navArgs = new PurchaseEntryNavArgs(
            StartAsOrder: true,
            SuggestedWarehouse: string.IsNullOrWhiteSpace(ViewModel.WarehouseCode) ? null : ViewModel.WarehouseCode,
            DraftNotes: $"Restock masal dari Stok Gudang ({lines.Count} barang)",
            SuggestedLines: lines);

        Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.INavigationService>()
            .NavigateTo(typeof(PurchaseEntryPageViewModel).FullName!, navArgs);
    }

    private async void BulkOpname_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var prefill = ViewModel.GetSelectedRows()
                .Select(r => new BackOffice.Views.Dialogs.OpnameDraftRow(r.Col1, r.Col2, r.RawStok, r.RawStok))
                .ToList();
            var api = Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
            var dialog = new BackOffice.Views.Dialogs.BatchOpnameDialog(api, ViewModel.WarehouseCode, prefill);
            if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                    .ShowDialogAsync(App.MainWindow, dialog, 720) == ContentDialogResult.Primary && dialog.ResultRequest is not null)
            {
                await ViewModel.SaveOpnameAsync(dialog.ResultRequest);
                ViewModel.ClearSelection();
                SelectAllChk.IsChecked = false;
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.BulkOpname_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void BulkWriteOffExpired_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var selected = ViewModel.GetSelectedRows();
            if (selected.Count == 0) return;

            var prefill = selected
                .Select(r => new BackOffice.Views.Dialogs.OpnameDraftRow(r.Col1, r.Col2, r.RawStok, 0m))
                .ToList();
            var api = Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
            var dialog = new BackOffice.Views.Dialogs.BatchOpnameDialog(
                api, ViewModel.WarehouseCode, prefill, "Pemusnahan barang kadaluarsa");
            if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                    .ShowDialogAsync(App.MainWindow, dialog, 720) == ContentDialogResult.Primary && dialog.ResultRequest is not null)
            {
                await ViewModel.SaveOpnameAsync(dialog.ResultRequest);
                ViewModel.ClearSelection();
                SelectAllChk.IsChecked = false;
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.BulkWriteOffExpired_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void BulkPromoExpired_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var selected = ViewModel.GetSelectedRows();
            if (selected.Count == 0) return;

            var kodeBox = new TextBox { Header = "Kode Promo", Text = $"CLR{DateTime.Now:yyMMddHHmm}" };
            var persenBox = new NumberBox { Header = "Diskon (%)", Minimum = 1, Maximum = 99, Value = 25, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
            var sampaiPicker = new CalendarDatePicker { Header = "Berlaku Sampai", HorizontalAlignment = HorizontalAlignment.Stretch, Date = DateTimeOffset.Now.AddDays(30) };

            var panel = new StackPanel { Spacing = 10 };
            panel.Children.Add(new TextBlock
            {
                Text = $"Buat promo diskon cepat untuk {selected.Count} barang mendekati kadaluarsa.",
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.8,
                FontSize = 12
            });
            panel.Children.Add(kodeBox);
            panel.Children.Add(persenBox);
            panel.Children.Add(sampaiPicker);

            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Buat Promo Cuci Gudang",
                Content = panel,
                PrimaryButtonText = "Buat Promo",
                CloseButtonText = "Batal"
            };

            if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                    .ShowDialogAsync(App.MainWindow, dialog, 440) == ContentDialogResult.Primary)
            {
                var kdPromo = kodeBox.Text?.Trim() ?? string.Empty;
                if (string.IsNullOrEmpty(kdPromo))
                {
                    ViewModel.ErrorMessage = "Kode promo wajib diisi.";
                    return;
                }
                decimal persen = double.IsNaN(persenBox.Value) ? 0m : (decimal)persenBox.Value;
                if (persen <= 0m || persen >= 100m)
                {
                    ViewModel.ErrorMessage = "Persentase diskon harus antara 1% dan 99%.";
                    return;
                }

                var payload = new
                {
                    kodePromo = kdPromo,
                    jenisPeriode = "Per Tanggal",
                    dariTgl = DateTime.Today,
                    sampaiTgl = (sampaiPicker.Date?.DateTime ?? DateTime.Today.AddDays(30)).Date,
                    dariJam = "00:00:00",
                    sampaiJam = "23:59:59",
                    status = 1,
                    items = selected.Select(r => new
                    {
                        kodeBarang = r.Col1,
                        jenisDiskon = "PERSENTASE",
                        potonganPersen = persen,
                        potonganRp = 0m,
                        hargaSatuan = 0m
                    }).ToList()
                };

                if (await ViewModel.SavePromoPeriodAsync(payload))
                {
                    ViewModel.StatusMessage = $"Promo cuci gudang '{kdPromo}' ({persen:N0}%) dibuat untuk {selected.Count} barang.";
                    ViewModel.ClearSelection();
                    SelectAllChk.IsChecked = false;
                }
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.BulkPromoExpired_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ExportOpnameCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedRow is null || ViewModel.AllDocDetailLines.Count == 0) return;

            var picker = new FileSavePicker();
            picker.FileTypeChoices.Add("CSV", [".csv"]);
            picker.SuggestedFileName = $"opname_{ViewModel.SelectedRow.Key}_{DateTime.Now:yyyyMMdd}";
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
            var file = await picker.PickSaveFileAsync();
            if (file is null) return;

            var sb = new StringBuilder();
            sb.AppendLine("Kode;Nama Barang;Stok Sistem;Stok Fisik;Selisih;HPP;Nilai Selisih");
            foreach (var l in ViewModel.AllDocDetailLines)
            {
                sb.AppendLine($"\"{l.KodeBarang}\";\"{l.NamaBarang.Replace("\"", "\"\"")}\";{l.StokAsli};{l.StokFisik};{l.Selisih};{l.Hpp};{l.NilaiSelisih}");
            }
            await global::Windows.Storage.FileIO.WriteTextAsync(file, sb.ToString());
            ViewModel.StatusMessage = $"Berhasil export rincian opname {ViewModel.SelectedRow.Key} ke {file.Name}.";
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.ExportOpnameCsv_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var selected = ViewModel.GetSelectedRows();
            if (selected.Count == 0) return;

            var picker = new FileSavePicker();
            picker.FileTypeChoices.Add("CSV", [".csv"]);
            picker.SuggestedFileName = ViewModel.IsExpiringTab
                ? $"tarik_rak_expired_{DateTime.Now:yyyyMMdd_HHmm}"
                : $"stok_gudang_{DateTime.Now:yyyyMMdd_HHmm}";
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
            var file = await picker.PickSaveFileAsync();
            if (file is null) return;

            var sb = new StringBuilder();
            if (ViewModel.IsExpiringTab)
            {
                sb.AppendLine("Kode;Nama Barang;Tgl Expired;Sisa Hari;Stok Akhir;Nilai Risiko;Hrg Beli;Status");
                foreach (var r in selected)
                    sb.AppendLine($"\"{r.Col1}\";\"{r.Col2.Replace("\"", "\"\"")}\";\"{r.Col3}\";\"{r.Col4}\";\"{r.Col5}\";\"{r.Col6}\";\"{r.Col7}\";\"{r.StatusText}\"");
            }
            else
            {
                sb.AppendLine("Kode;Nama Barang;Gudang;Stok Akhir;Min/Maks;Nilai Stok;Expired;Status");
                foreach (var r in selected)
                    sb.AppendLine($"\"{r.Col1}\";\"{r.Col2.Replace("\"", "\"\"")}\";\"{r.Col3}\";\"{r.Col4}\";\"{r.Col5}\";\"{r.Col6}\";\"{r.Col7}\";\"{r.StatusText}\"");
            }
            await global::Windows.Storage.FileIO.WriteTextAsync(file, sb.ToString());
            ViewModel.StatusMessage = $"Berhasil export {selected.Count} barang ke {file.Name}.";
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.ExportCsv_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void QuickOpnameItem_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRow is null) return;
        try
        {
            var r = ViewModel.SelectedRow;
            var prefill = new[] { new BackOffice.Views.Dialogs.OpnameDraftRow(r.Col1, r.Col2, r.RawStok, r.RawStok) };
            var api = Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
            var dialog = new BackOffice.Views.Dialogs.BatchOpnameDialog(api, r.RawGudang, prefill);
            if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                    .ShowDialogAsync(App.MainWindow, dialog, 720) == ContentDialogResult.Primary && dialog.ResultRequest is not null)
            {
                await ViewModel.SaveOpnameAsync(dialog.ResultRequest);
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "InventoryPage.QuickOpnameItem_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void QuickMutateItem_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRow is null) return;
        await ShowWarehouseMutationDialogAsync(ViewModel.SelectedRow.Col1, ViewModel.SelectedRow.RawGudang);
    }

    private void OpenInMaster_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRow is null) return;
        Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.INavigationService>()
            .NavigateTo(typeof(MasterPageViewModel).FullName!, ViewModel.SelectedRow.Col1);
    }

    private async void WarehouseMut_Click(object sender, RoutedEventArgs e)
    {
        await ShowWarehouseMutationDialogAsync(ViewModel.SelectedRow?.Col1 ?? string.Empty, string.IsNullOrWhiteSpace(ViewModel.WarehouseCode) ? "GD01" : ViewModel.WarehouseCode);
    }

    private async Task ShowWarehouseMutationDialogAsync(string defaultKode, string defaultAsal)
    {
        try
        {
            var asal = new TextBox { Header = "Gudang Asal", Text = defaultAsal };
            var tujuan = new TextBox { Header = "Gudang Tujuan", Text = "GD02" };
            var kode = new TextBox { Header = "Kode Barang", PlaceholderText = "BRG001", Text = defaultKode };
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
            if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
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
            Serilog.Log.Error(ex, "InventoryPage.ShowWarehouseMutationDialogAsync failed");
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
            if (ViewModel.SelectedTabIndex == 4)
                await ShowBranchMutationDialogAsync();
            else if (ViewModel.SelectedTabIndex == 5)
            {
                if (ViewModel.PromoSubModeIndex == 1) await ShowVoucherDialogAsync();
                else await ShowPromoDialogAsync();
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
            if (ViewModel.SelectedTabIndex == 5)
            {
                if (ViewModel.PromoSubModeIndex == 1) await ShowVoucherDialogAsync(ViewModel.SelectedRow);
                else await ShowPromoDialogAsync(ViewModel.SelectedRow);
            }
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
            if (ViewModel.SelectedTabIndex == 5)
            {
                if (ViewModel.PromoSubModeIndex == 1) await ViewModel.DeleteVoucherAsync(ViewModel.SelectedRow.Col1);
                else await ViewModel.DeletePromoAsync(ViewModel.SelectedRow.Kind, ViewModel.SelectedRow.Key);
            }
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
        if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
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
        var api = Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
        var dialog = new BackOffice.Views.Dialogs.PromoTypeEditorDialog(async () =>
        {
            var r = await api.GetNextCodeAsync("/api/inventory/promos/next-code");
            return r.Success ? r.Data?.NextCode : null;
        });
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
        var initialCode = existing?.Col1 ?? "";
        if (!isEdit)
        {
            var api = Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
            var next = await api.GetNextCodeAsync("/api/inventory/vouchers/next-code");
            if (next.Success && !string.IsNullOrWhiteSpace(next.Data?.NextCode))
                initialCode = next.Data.NextCode;
        }
        var kode = new TextBox { Header = "Kode Voucher (VRyyyyMM#####)", PlaceholderText = "VR20261200001", Text = initialCode, IsReadOnly = isEdit };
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
        if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(kode.Text))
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
