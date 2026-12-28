using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using BackOffice.Core.Contracts.Services;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;
using BackOffice.Views.Dialogs;
using global::Windows.Data.Pdf;
using global::Windows.Storage;
using global::Windows.Storage.Pickers;
using global::Windows.Storage.Streams;

namespace BackOffice.Views.Pages;

public sealed partial class PurchaseEntryPage : Page
{
    public PurchaseEntryPageViewModel ViewModel { get; }

    public PurchaseEntryPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<PurchaseEntryPageViewModel>();
        DataContext = ViewModel;
        InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await ViewModel.EnsureLookupsLoadedAsync();
            if (await ViewModel.ApplyPendingNavigationIfAnyAsync())
                ModeCombo.SelectedIndex = 0;
            ScanTextBox.Focus(FocusState.Programmatic);
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void ModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        ViewModel.IsOrderOnly = ModeCombo.SelectedIndex == 1;
        if (ViewModel.IsOrderOnly) ViewModel.LinkedPoNotrans = null;
        ViewModel.RecalcTotals();
    }

    private async void ScanTextBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != global::Windows.System.VirtualKey.Enter) return;
        e.Handled = true;
        await ViewModel.AddByScanAsync();
        ScanTextBox.Focus(FocusState.Programmatic);
    }

    private void DeleteRow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: PurchaseLineVm line })
        {
            ViewModel.RemoveLine(line);
            ScanTextBox.Focus(FocusState.Programmatic);
        }
    }

    private async void SearchItem_Click(object sender, RoutedEventArgs e) => await ShowItemSearchDialogAsync();
    private async void SearchOrder_Click(object sender, RoutedEventArgs e) => await ShowPendingOrderDialogAsync();
    private async void ScanInvoice_Click(object sender, RoutedEventArgs e) => await ScanInvoiceFlowAsync();
    private async void Clear_Click(object sender, RoutedEventArgs e) => await ConfirmClearAsync();
    private async void Save_Click(object sender, RoutedEventArgs e) => await SaveAndNotifyAsync();
    private async void Back_Click(object sender, RoutedEventArgs e) => await NavigateBackAsync();

    private async void SaveAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await SaveAndNotifyAsync();
    }

    private async void ClearAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await ConfirmClearAsync();
    }

    private async void SearchOrderAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await ShowPendingOrderDialogAsync();
    }

    private async void SearchItemAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await ShowItemSearchDialogAsync();
    }

    private async void BackAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await NavigateBackAsync();
    }

    private async Task ConfirmClearAsync()
    {
        if (!ViewModel.HasLines) { ViewModel.Clear(); return; }
        var dlg = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Kosongkan Form Pembelian?",
            Content = "Semua item di daftar saat ini akan dihapus.",
            PrimaryButtonText = "Kosongkan",
            CloseButtonText = "Batal"
        };
        if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
        {
            ViewModel.Clear();
            ModeCombo.SelectedIndex = 0;
            ScanTextBox.Focus(FocusState.Programmatic);
        }
    }

    private async Task NavigateBackAsync()
    {
        if (ViewModel.HasLines)
        {
            var dlg = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Keluar dari Input Pembelian?",
                Content = "Ada barang yang belum disimpan. Keluar dan buang perubahan?",
                PrimaryButtonText = "Keluar",
                CloseButtonText = "Tetap di Sini"
            };
            if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg) != ContentDialogResult.Primary)
                return;
        }
        Ioc.Default.GetRequiredService<INavigationService>().NavigateTo(typeof(PurchasingPageViewModel).FullName!);
    }

    private async Task SaveAndNotifyAsync()
    {
        var negCount = ViewModel.Lines.Count(l => l.IsMarginNegative);
        var zeroCost = ViewModel.Lines.Count(l => l.HrgBeli <= 0m);
        if (negCount > 0 || zeroCost > 0)
        {
            var warn = new List<string>();
            if (zeroCost > 0) warn.Add($"{zeroCost} barang memiliki Harga Beli Rp 0");
            if (negCount > 0) warn.Add($"{negCount} barang memiliki Harga Jual < Harga Beli (margin negatif)");
            var confirm = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Konfirmasi Simpan",
                Content = $"Perhatian: {string.Join(" dan ", warn)}. Lanjutkan simpan?",
                PrimaryButtonText = "Tetap Simpan",
                CloseButtonText = "Periksa Lagi"
            };
            if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, confirm) != ContentDialogResult.Primary)
                return;
        }

        var (ok, notrans, err) = await ViewModel.SaveAsync();
        if (!ok) return;

        var doneDlg = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Transaksi Pembelian Tersimpan",
            Content = $"No. Transaksi: {notrans ?? "-"}\nGrand Total: {ViewModel.GrandTotalText}",
            PrimaryButtonText = "Cetak PDF",
            SecondaryButtonText = "Transaksi Baru",
            CloseButtonText = "Kembali ke Daftar"
        };
        var choice = await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, doneDlg);
        if (choice == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(notrans))
        {
            var pdfRes = await ViewModel.ApiClient.DownloadBytesAsync($"/api/purchasing/receipts/{Uri.EscapeDataString(notrans)}/pdf");
            if (pdfRes.Success && pdfRes.Data is not null)
            {
                var dir = Path.Combine(Path.GetTempPath(), "SIMPOSBackOffice");
                Directory.CreateDirectory(dir);
                var path = Path.Combine(dir, $"pembelian_{notrans}_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
                await File.WriteAllBytesAsync(path, pdfRes.Data);
                PrinterPrintHelper.OpenPdf(path);
            }
            ViewModel.Clear();
            ModeCombo.SelectedIndex = 0;
            ScanTextBox.Focus(FocusState.Programmatic);
        }
        else if (choice == ContentDialogResult.Secondary)
        {
            ViewModel.Clear();
            ModeCombo.SelectedIndex = 0;
            ScanTextBox.Focus(FocusState.Programmatic);
        }
        else
        {
            ViewModel.Clear();
            Ioc.Default.GetRequiredService<INavigationService>().NavigateTo(typeof(PurchasingPageViewModel).FullName!);
        }
    }

    private async Task ShowItemSearchDialogAsync()
    {
        var queryBox = new TextBox { PlaceholderText = "Cari nama, kode, atau barcode barang..." };
        var list = new ListView { Height = 320, SelectionMode = ListViewSelectionMode.Single };
        var results = new List<ScannedItemDto>();

        async Task RunSearchAsync()
        {
            var q = queryBox.Text?.Trim() ?? string.Empty;
            var res = await ViewModel.ApiClient.GetRowsAsync($"/api/master/items?limit=40&q={Uri.EscapeDataString(q)}");
            results.Clear();
            var labels = new List<string>();
            if (res.Success && res.Data is not null)
            {
                foreach (var r in res.Data)
                {
                    var kd = r.GetString("KODE_BARANG", "");
                    if (string.IsNullOrWhiteSpace(kd)) kd = r.GetString("kodeBarang", "");
                    if (string.IsNullOrWhiteSpace(kd)) continue;
                    var nm = r.GetString("NAMA_BARANG", "");
                    if (string.IsNullOrWhiteSpace(nm)) nm = r.GetString("namaBarang", kd);
                    var sat = r.GetString("SATUAN", "");
                    if (string.IsNullOrWhiteSpace(sat)) sat = r.GetString("satuan", "PCS");
                    var item = new ScannedItemDto
                    {
                        KodeBarang = kd,
                        NamaBarang = nm,
                        SatuanDasar = sat,
                        HrgBeli = r.GetDecimal("HRG_BELI") != 0m ? r.GetDecimal("HRG_BELI") : r.GetDecimal("hrgBeli"),
                        HrgJualDasar = r.GetDecimal("HRG_JUAL") != 0m ? r.GetDecimal("HRG_JUAL") : r.GetDecimal("hrgJual"),
                        StokAkhir = r.GetDecimal("STOK_AKHIR") != 0m ? r.GetDecimal("STOK_AKHIR") : r.GetDecimal("stokAkhir")
                    };
                    results.Add(item);
                    labels.Add($"{item.KodeBarang} · {item.NamaBarang}  (Stok: {item.StokAkhir:0.##} · Beli: Rp {item.HrgBeli:N0})");
                }
            }
            list.ItemsSource = labels;
            if (labels.Count > 0) list.SelectedIndex = 0;
        }

        queryBox.KeyDown += async (_, e) =>
        {
            if (e.Key == global::Windows.System.VirtualKey.Enter)
            {
                e.Handled = true;
                await RunSearchAsync();
            }
        };
        var searchBtn = new Button { Content = "Cari" };
        searchBtn.Click += async (_, _) => await RunSearchAsync();

        var topBar = new Grid { ColumnSpacing = 8 };
        topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        topBar.Children.Add(queryBox);
        Grid.SetColumn(searchBtn, 1);
        topBar.Children.Add(searchBtn);

        var panel = new StackPanel { Spacing = 8, Children = { topBar, list } };
        var dlg = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Cari Barang (F10)",
            Content = panel,
            PrimaryButtonText = "Pilih Barang",
            CloseButtonText = "Batal"
        };
        await RunSearchAsync();
        if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg, 600) == ContentDialogResult.Primary
            && list.SelectedIndex >= 0 && list.SelectedIndex < results.Count)
        {
            var picked = results[list.SelectedIndex];
            var scan = await ViewModel.ApiClient.ScanItemAsync(picked.KodeBarang);
            ViewModel.AddOrMergeItem(scan.Success && scan.Data is not null ? scan.Data : picked, 1m);
        }
        ScanTextBox.Focus(FocusState.Programmatic);
    }

    private async Task ShowPendingOrderDialogAsync()
    {
        var list = new ListView { Height = 280, SelectionMode = ListViewSelectionMode.Single };
        var codes = new List<string>();
        var res = await ViewModel.ApiClient.GetRowsAsync("/api/purchasing/orders?status=0&limit=60");
        if (res.Success && res.Data is not null)
        {
            var labels = new List<string>();
            foreach (var r in res.Data)
            {
                var no = r.GetString("NOTRANS", "");
                if (string.IsNullOrWhiteSpace(no)) no = r.GetString("notrans", "");
                if (string.IsNullOrWhiteSpace(no)) continue;
                var sup = r.GetString("NAMA_PEMASOK", "");
                if (string.IsNullOrWhiteSpace(sup)) sup = r.GetString("namaPemasok", r.GetString("KODE_PEMASOK", ""));
                var tglRaw = r.GetString("TGL_TRANS", "");
                if (string.IsNullOrWhiteSpace(tglRaw)) tglRaw = r.GetString("tglTrans", "");
                var tgl = tglRaw.Split('T')[0];
                codes.Add(no);
                labels.Add($"{no} · {tgl} · {sup}");
            }
            list.ItemsSource = labels;
            if (labels.Count > 0) list.SelectedIndex = 0;
        }

        var dlg = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Cari Order Pembelian (PO) Menunggu",
            Content = codes.Count == 0
                ? new TextBlock { Text = "Tidak ada PO menunggu saat ini." }
                : list,
            PrimaryButtonText = codes.Count == 0 ? null : "Muat PO",
            CloseButtonText = "Tutup"
        };
        if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg, 520) == ContentDialogResult.Primary
            && list.SelectedIndex >= 0 && list.SelectedIndex < codes.Count)
        {
            ModeCombo.SelectedIndex = 0;
            await ViewModel.LoadPendingOrderAsync(codes[list.SelectedIndex]);
        }
        ScanTextBox.Focus(FocusState.Programmatic);
    }

    private async Task ScanInvoiceFlowAsync()
    {
        try
        {
            var picker = new FileOpenPicker
            {
                ViewMode = PickerViewMode.Thumbnail,
                SuggestedStartLocation = PickerLocationId.PicturesLibrary
            };
            picker.FileTypeFilter.Add(".jpg");
            picker.FileTypeFilter.Add(".jpeg");
            picker.FileTypeFilter.Add(".png");
            picker.FileTypeFilter.Add(".webp");
            picker.FileTypeFilter.Add(".pdf");

            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

            var picked = await picker.PickMultipleFilesAsync();
            if (picked is null || picked.Count == 0) return;

            ViewModel.IsBusy = true;
            ViewModel.ErrorMessage = null;
            ViewModel.StatusMessage = "Menganalisis faktur dengan AI Vision...";

            var imagePaths = new List<string>();
            var tempFiles = new List<string>();
            try
            {
                var tempDir = Path.Combine(Path.GetTempPath(), "SIMPOSBackOffice", "scan_faktur");
                Directory.CreateDirectory(tempDir);

                foreach (var file in picked)
                {
                    if (imagePaths.Count >= 5) break;
                    if (file.FileType.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                    {
                        var pdfDoc = await PdfDocument.LoadFromFileAsync(file);
                        uint pageCount = Math.Min(pdfDoc.PageCount, (uint)(5 - imagePaths.Count));
                        for (uint i = 0; i < pageCount; i++)
                        {
                            using var page = pdfDoc.GetPage(i);
                            var outPath = Path.Combine(tempDir, $"pdf_{Guid.NewGuid():N}_p{i + 1}.png");
                            var storageOut = await StorageFile.GetFileFromPathAsync(outPath).AsTask().ContinueWith(async t =>
                            {
                                if (t.IsCompletedSuccessfully) return t.Result;
                                var folder = await StorageFolder.GetFolderFromPathAsync(tempDir);
                                return await folder.CreateFileAsync(Path.GetFileName(outPath), CreationCollisionOption.ReplaceExisting);
                            }).Unwrap();

                            using (IRandomAccessStream stream = await storageOut.OpenAsync(FileAccessMode.ReadWrite))
                            {
                                var opts = new PdfPageRenderOptions { DestinationWidth = 1800 };
                                await page.RenderToStreamAsync(stream, opts);
                                await stream.FlushAsync();
                            }
                            imagePaths.Add(outPath);
                            tempFiles.Add(outPath);
                        }
                    }
                    else
                    {
                        imagePaths.Add(file.Path);
                    }
                }

                if (imagePaths.Count == 0)
                {
                    ViewModel.ErrorMessage = "Tidak ada halaman faktur yang dapat diproses.";
                    return;
                }

                var parseRes = await ViewModel.ApiClient.ParseReceiptImagesAsync(imagePaths);
                if (!parseRes.Success || parseRes.Data is null)
                {
                    ViewModel.ErrorMessage = parseRes.Error ?? "AI gagal membaca faktur.";
                    ViewModel.StatusMessage = null;
                    return;
                }

                ViewModel.StatusMessage = null;
                ViewModel.IsBusy = false;

                var reviewDlg = new ReceiptScanReviewDialog(parseRes.Data) { XamlRoot = XamlRoot };
                if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, reviewDlg, 860) != ContentDialogResult.Primary)
                    return;

                var review = reviewDlg.BuildResult();
                ViewModel.IsBusy = true;
                ViewModel.StatusMessage = "Menerapkan hasil scan faktur...";

                // Ensure new supplier & new products only after user clicks Apply
                var newItemReqs = new List<EnsureReceiptNewItemRequestDto>();
                var itemMap = new Dictionary<string, ReceiptReviewItemChoice>();
                for (int i = 0; i < review.Items.Count; i++)
                {
                    var ch = review.Items[i];
                    var tempId = $"tmp_{i}";
                    itemMap[tempId] = ch;
                    if (ch.CreateNew)
                    {
                        newItemReqs.Add(new EnsureReceiptNewItemRequestDto
                        {
                            TempId = tempId,
                            NamaBarang = ch.Source.RawName,
                            Barcode = ch.Source.Barcode,
                            Satuan = ch.Source.Unit,
                            HrgBeli = ch.Source.UnitPrice
                        });
                    }
                }

                string? resolvedSupKode = review.ExistingKodePemasok;
                Dictionary<string, EnsureReceiptCreatedItemDto> createdMap = new(StringComparer.OrdinalIgnoreCase);

                if (review.CreateNewSupplier || newItemReqs.Count > 0)
                {
                    var ensureRes = await ViewModel.ApiClient.EnsureReceiptMastersAsync(new EnsureReceiptMastersRequestDto
                    {
                        CreateSupplier = review.CreateNewSupplier,
                        SupplierName = review.SupplierName,
                        SupplierAddress = review.SupplierAddress,
                        SupplierPhone = review.SupplierPhone,
                        ExistingKodePemasok = review.ExistingKodePemasok,
                        NewItems = newItemReqs
                    });
                    if (!ensureRes.Success || ensureRes.Data is null)
                    {
                        ViewModel.StatusMessage = null;
                        ViewModel.ErrorMessage = ensureRes.Error ?? "Gagal membuat master pemasok/produk baru.";
                        return;
                    }
                    if (!string.IsNullOrWhiteSpace(ensureRes.Data.KodePemasok))
                    {
                        resolvedSupKode = ensureRes.Data.KodePemasok;
                        if (ensureRes.Data.SupplierCreated && !ViewModel.Suppliers.Any(s => string.Equals(s.Kode, resolvedSupKode, StringComparison.OrdinalIgnoreCase)))
                        {
                            ViewModel.Suppliers.Add(new FilterOption(resolvedSupKode, ensureRes.Data.NamaPemasok ?? resolvedSupKode));
                        }
                    }
                    foreach (var ci in ensureRes.Data.CreatedItems)
                        createdMap[ci.TempId] = ci;
                }

                // Switch to receipt mode & populate header
                ModeCombo.SelectedIndex = 0;
                ViewModel.IsOrderOnly = false;
                if (!string.IsNullOrWhiteSpace(resolvedSupKode))
                    ViewModel.SelectedSupplier = ViewModel.Suppliers.FirstOrDefault(s => string.Equals(s.Kode, resolvedSupKode, StringComparison.OrdinalIgnoreCase)) ?? ViewModel.SelectedSupplier;
                if (!string.IsNullOrWhiteSpace(review.InvoiceNumber))
                    ViewModel.NoFaktur = review.InvoiceNumber;
                ViewModel.CaraBayar = review.CaraBayar;
                if (DateTime.TryParse(review.JatuhTempo, out var jth))
                    ViewModel.TglJatuhTempo = new DateTimeOffset(jth);

                ViewModel.Potongan = review.DiscountTotal;
                ViewModel.BiayaLain = review.BiayaLain;

                foreach (var kv in itemMap)
                {
                    var ch = kv.Value;
                    string kd;
                    string nm;
                    string sat = string.IsNullOrWhiteSpace(ch.Source.Unit) ? "PCS" : ch.Source.Unit;
                    decimal hj = ch.Source.CurrentHrgJual ?? Math.Round(ch.Source.UnitPrice * 1.15m, 0);

                    if (ch.CreateNew && createdMap.TryGetValue(kv.Key, out var created))
                    {
                        kd = created.KodeBarang;
                        nm = created.NamaBarang;
                        sat = created.Satuan;
                        hj = created.HrgJual;
                    }
                    else
                    {
                        kd = ch.SelectedKodeBarang ?? string.Empty;
                        var cand = ch.Source.Candidates?.FirstOrDefault(c => string.Equals(c.KodeBarang, kd, StringComparison.OrdinalIgnoreCase));
                        nm = cand?.NamaBarang ?? ch.Source.MatchedNamaBarang ?? ch.Source.RawName;
                        if (cand is not null)
                        {
                            if (!string.IsNullOrWhiteSpace(cand.Satuan)) sat = cand.Satuan;
                            if (cand.HrgJual > 0m) hj = cand.HrgJual;
                        }
                    }
                    if (string.IsNullOrWhiteSpace(kd)) continue;

                    var line = ViewModel.AddOrMergeItem(new ScannedItemDto
                    {
                        KodeBarang = kd,
                        NamaBarang = nm,
                        SatuanDasar = sat,
                        HrgBeli = ch.Source.UnitPrice,
                        HrgJualDasar = hj
                    }, ch.Source.Qty > 0 ? ch.Source.Qty : 1m);
                    line.DiscPercent = ch.Source.DiscPercent;
                }

                if (review.Bayar > 0m) ViewModel.Bayar = review.Bayar;
                ViewModel.RecalcTotals();
                ViewModel.StatusMessage = $"Berhasil menerapkan {itemMap.Count} item dari faktur (baru: {createdMap.Count} produk).";
            }
            finally
            {
                ViewModel.IsBusy = false;
                foreach (var tf in tempFiles)
                {
                    try { if (File.Exists(tf)) File.Delete(tf); } catch { }
                }
            }
        }
        catch (Exception ex)
        {
            ViewModel.IsBusy = false;
            ViewModel.ErrorMessage = $"Gagal memindai faktur: {ex.Message}";
        }
        ScanTextBox.Focus(FocusState.Programmatic);
    }
}

