using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;
using BackOffice.Views.Dialogs;

namespace BackOffice.Views.Pages;

public sealed partial class PurchasingPage : Page
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    public PurchasingPageViewModel ViewModel { get; }

    public PurchasingPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<PurchasingPageViewModel>();
        DataContext = ViewModel;
        InitializeComponent();
        ViewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(PurchasingPageViewModel.SelectedCount) or nameof(PurchasingPageViewModel.Rows))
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
    private async void Retry_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.LoadCommand.ExecuteAsync(null); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.Retry_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }
    private async void JumpToRef_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.JumpToRefPurchaseAsync(); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.JumpToRef_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void RowsList_ItemClick(object sender, ItemClickEventArgs e)
    {
        try
        {
            if (e.ClickedItem is PurchasingRowModel row)
                await ViewModel.OpenDetailAsync(row);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.RowsList_ItemClick failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void PrintPurchasePdf_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ViewModel.DetailNomor)) return;
            var no = ViewModel.DetailNomor;
            var path = await ViewModel.DownloadPurchasePdfAsync(no);
            if (!string.IsNullOrWhiteSpace(path))
            {
                await Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.IPdfViewerService>()
                    .OpenPdfFileAsync(path, $"Pembelian · {no}", BackOffice.Contracts.Services.PdfPrintProfile.DocumentA4, $"beli:{no}");
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.PrintPurchasePdf_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void PrintConsignmentPdf_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.INavigationService>()
                .NavigateTo(
                    typeof(PdfReportsPageViewModel).FullName!,
                    new PdfReportNavigationRequest(
                        "consignment-sales",
                        "custom",
                        ViewModel.FromDate,
                        ViewModel.ToDate,
                        "",
                        "",
                        "30",
                        "",
                        false));
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.PrintConsignmentPdf_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ConsignmentHistory_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var from = ViewModel.FromDate.ToString("yyyy-MM-dd");
            var to = ViewModel.ToDate.ToString("yyyy-MM-dd");
            var sup = ViewModel.SelectedSupplierOption?.Kode ?? string.Empty;
            var qs = $"/api/purchasing/consignments/documents?from={Uri.EscapeDataString(from)}&to={Uri.EscapeDataString(to)}";
            if (!string.IsNullOrWhiteSpace(sup))
                qs += $"&supplier={Uri.EscapeDataString(sup)}";

            var res = await ViewModel.ApiClient.GetRowsAsync(qs);
            if (!res.Success)
            {
                ViewModel.ErrorMessage = res.Error ?? "Gagal memuat riwayat bukti konsinyasi.";
                return;
            }

            var rows = res.Data ?? [];
            UIElement body;
            if (rows.Count == 0)
            {
                body = new TextBlock
                {
                    Text = "Belum ada dokumen penerimaan (KN) atau retur (KR) konsinyasi pada periode ini.",
                    Opacity = 0.75,
                    Margin = new Thickness(0, 12, 0, 12)
                };
            }
            else
            {
                var panel = new StackPanel { Spacing = 6 };
                var idCulture = System.Globalization.CultureInfo.GetCultureInfo("id-ID");
                foreach (var r in rows)
                {
                    var no = r.GetString("NOTRANS", "");
                    if (string.IsNullOrWhiteSpace(no)) continue;
                    var jenis = r.GetString("JENIS", "Penerimaan");
                    var isRet = string.Equals(r.GetString("KODE", ""), "KR", StringComparison.OrdinalIgnoreCase) || no.StartsWith("KR", StringComparison.OrdinalIgnoreCase);
                    var tgl = r.GetString("TGL_TRANS", "").Split('T')[0];
                    var ket = r.GetString("KETERANGAN", "-");
                    var itemCnt = r.GetInt("ITEM_COUNT");
                    var totalNilai = r.GetDecimal("TOTAL_NILAI");

                    var card = new Border
                    {
                        Padding = new Thickness(12, 8, 12, 8),
                        CornerRadius = new CornerRadius(8),
                        Background = Application.Current.Resources["CardSubtleBrush"] as Microsoft.UI.Xaml.Media.Brush,
                        BorderBrush = Application.Current.Resources["CardBorderBrush"] as Microsoft.UI.Xaml.Media.Brush,
                        BorderThickness = new Thickness(1)
                    };
                    var grid = new Grid { ColumnSpacing = 12 };
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    var info = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
                    var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                    titleRow.Children.Add(new TextBlock { Text = no, FontWeight = Microsoft.UI.Text.FontWeights.Bold, FontSize = 13 });
                    var badge = new Border
                    {
                        Padding = new Thickness(6, 1, 6, 1),
                        CornerRadius = new CornerRadius(4),
                        Background = Application.Current.Resources[isRet ? "StatusWarningBgBrush" : "StatusInfoBgBrush"] as Microsoft.UI.Xaml.Media.Brush
                    };
                    badge.Child = new TextBlock
                    {
                        Text = jenis,
                        FontSize = 10.5,
                        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                        Foreground = Application.Current.Resources[isRet ? "StatusWarningFgBrush" : "StatusInfoFgBrush"] as Microsoft.UI.Xaml.Media.Brush
                    };
                    titleRow.Children.Add(badge);
                    info.Children.Add(titleRow);
                    info.Children.Add(new TextBlock
                    {
                        Text = $"{tgl} · {itemCnt} item · {ket}",
                        FontSize = 11.5,
                        Opacity = 0.78,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });

                    var amt = new TextBlock
                    {
                        Text = $"Rp {totalNilai.ToString("N0", idCulture)}",
                        FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                        FontSize = 13,
                        VerticalAlignment = VerticalAlignment.Center
                    };

                    var btn = new Button
                    {
                        Content = "Lihat / Cetak PDF",
                        Padding = new Thickness(10, 5, 10, 5),
                        Tag = (no, isRet)
                    };
                    btn.Click += async (s, _) =>
                    {
                        if ((s as FrameworkElement)?.Tag is not ValueTuple<string, bool> tagVal) return;
                        var pdfRes = await ViewModel.ApiClient.DownloadBytesAsync($"/api/purchasing/consignments/documents/{Uri.EscapeDataString(tagVal.Item1)}/pdf");
                        if (!pdfRes.Success || pdfRes.Data is null)
                        {
                            ViewModel.ErrorMessage = pdfRes.Error ?? "Gagal mengunduh PDF bukti konsinyasi.";
                            return;
                        }
                        var prefix = tagVal.Item2 ? "retur_konsinyasi" : "terima_konsinyasi";
                        var tabTitle = $"{(tagVal.Item2 ? "Retur Konsinyasi" : "Terima Konsinyasi")} · {tagVal.Item1}";
                        Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.IPdfViewerService>()
                            .OpenPdfBytes(pdfRes.Data, tabTitle, $"{prefix}_{tagVal.Item1}.pdf", BackOffice.Contracts.Services.PdfPrintProfile.DocumentA4, $"konsi:{tagVal.Item1}");
                    };

                    grid.Children.Add(info);
                    Grid.SetColumn(amt, 1);
                    grid.Children.Add(amt);
                    Grid.SetColumn(btn, 2);
                    grid.Children.Add(btn);
                    card.Child = grid;
                    panel.Children.Add(card);
                }

                body = new ScrollViewer
                {
                    MaxHeight = 420,
                    HorizontalScrollMode = ScrollMode.Disabled,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = panel
                };
            }

            var dlg = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"Riwayat Bukti Konsinyasi ({from} s/d {to})",
                Content = body,
                CloseButtonText = "Tutup"
            };
            await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg, 780);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.ConsignmentHistory_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void ReceiveConsignment_Click(object sender, RoutedEventArgs e)
    {
        Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.INavigationService>()
            .NavigateTo(typeof(ConsignmentEntryPageViewModel).FullName!, new ConsignmentEntryNavArgs(StartInReturnMode: false));
    }

    private void ReturnConsignment_Click(object sender, RoutedEventArgs e)
    {
        ShowReturnConsignmentDialogAsync(ViewModel.GetSelectedRow());
    }

    private void ReturnConsignmentDetail_Click(object sender, RoutedEventArgs e)
    {
        ShowReturnConsignmentDialogAsync(ViewModel.GetSelectedRow());
    }

    private void ShowReturnConsignmentDialogAsync(PurchasingRowModel? row)
    {
        var presetSup = row?.Raw.GetString("KODE_PEMASOK", "");
        var presetItem = row?.Nomor;
        Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.INavigationService>()
            .NavigateTo(typeof(ConsignmentEntryPageViewModel).FullName!,
                new ConsignmentEntryNavArgs(
                    StartInReturnMode: true,
                    PresetSupplierCode: string.IsNullOrWhiteSpace(presetSup) ? null : presetSup,
                    PresetItemCode: string.IsNullOrWhiteSpace(presetItem) ? null : presetItem));
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            switch (ViewModel.SelectedTabIndex)
            {
                case 0:
                    Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.INavigationService>()
                        .NavigateTo(typeof(PurchaseEntryPageViewModel).FullName!);
                    break;
                case 2:
                    Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.INavigationService>()
                        .NavigateTo(typeof(PurchaseReturnEntryPageViewModel).FullName!);
                    break;
                case 3: await ShowGiroDialogAsync(); break;
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.Add_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void ReceivePoDetail_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var row = ViewModel.GetSelectedRow();
            if (row is null) return;
            Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.INavigationService>()
                .NavigateTo(typeof(PurchaseEntryPageViewModel).FullName!, new PurchaseEntryNavArgs(row.Nomor));
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.ReceivePoDetail_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void DeletePoDetail_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var row = ViewModel.GetSelectedRow();
            if (row is null) return;
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus PO Menunggu", $"Yakin menghapus PO {row.Nomor} (belum diterima ke stok)?", 1, "Hapus PO")) return;
            await ViewModel.DeletePendingOrderAsync(row.Nomor);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.DeletePoDetail_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void DeleteGiroDetail_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var row = ViewModel.GetSelectedRow();
            if (row is null) return;
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus Bilyet Giro", $"Yakin menghapus Bilyet Giro {row.Nomor}?", 1, "Hapus Giro")) return;
            await ViewModel.DeleteGiroAsync(row.Nomor);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.DeleteGiroDetail_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void EditGiroDetail_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var row = ViewModel.GetSelectedRow();
            if (row is null) return;
            var jmlBox = new NumberBox { Header = "Nominal Giro (Rp)", Minimum = 0, Value = (double)row.Raw.GetDecimal("JML_BG") };
            var jtPicker = new CalendarDatePicker { Header = "Tanggal Jatuh Tempo", HorizontalAlignment = HorizontalAlignment.Stretch };
            if (DateTime.TryParse(row.Tanggal, out var dt)) jtPicker.Date = new DateTimeOffset(dt);
            var refBox = new TextBox { Header = "No. Referensi", Text = row.Pihak };
            var ketBox = new TextBox { Header = "Keterangan / Status (Cair/Tolak/Pending)", Text = row.Info };
            var panel = new StackPanel { Spacing = 8, Children = { jmlBox, jtPicker, refBox, ketBox } };

            var dlg = new ContentDialog { XamlRoot = XamlRoot, Title = $"Edit Bilyet Giro — {row.Nomor}", Content = panel, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
            {
                await ViewModel.UpdateGiroAsync(
                    row.Nomor,
                    double.IsNaN(jmlBox.Value) ? null : (decimal)jmlBox.Value,
                    jtPicker.Date?.Date,
                    refBox.Text?.Trim(),
                    ketBox.Text?.Trim());
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.EditGiroDetail_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void SettleConsignmentDetail_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var row = ViewModel.GetSelectedRow();
            if (row is null) return;
            string kdPemasok = row.Raw.GetString("KODE_PEMASOK");
            if (string.IsNullOrWhiteSpace(kdPemasok)) kdPemasok = row.Pihak;

            decimal hakPemasok = row.Raw.GetDecimal("HAK_PEMASOK");
            decimal sudahDibayar = row.Raw.GetDecimal("SUDAH_DIBAYAR");
            decimal defaultNom = hakPemasok > 0m
                ? Math.Max(0m, hakPemasok - sudahDibayar)
                : Math.Max(0m, row.Raw.GetDecimal("QTY_TERJUAL") * row.Raw.GetDecimal("HRG_BELI"));
            var infoTxt = new TextBlock
            {
                Text = $"Hak Item: Rp {hakPemasok:N0} · Sudah Dibayar (Pemasok): Rp {sudahDibayar:N0}",
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.8,
                FontSize = 12
            };
            var nomBox = new NumberBox { Header = "Nominal Settlement (Rp)", Minimum = 1, Value = (double)(defaultNom > 0m ? defaultNom : 0m) };
            var kasBox = new ComboBox { Header = "Kelompok Kas", HorizontalAlignment = HorizontalAlignment.Stretch };
            kasBox.Items.Add("Kantor"); kasBox.Items.Add("Bank"); kasBox.SelectedIndex = 0;
            var ketBox = new TextBox { Header = "Keterangan", PlaceholderText = $"Settlement konsinyasi {row.Nomor}" };
            var panel = new StackPanel { Spacing = 8, Children = { infoTxt, nomBox, kasBox, ketBox } };

            var dlg = new ContentDialog { XamlRoot = XamlRoot, Title = $"Settlement Konsinyasi — {kdPemasok}", Content = panel, PrimaryButtonText = "Catat Settlement", CloseButtonText = "Batal" };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
            {
                decimal nom = double.IsNaN(nomBox.Value) ? 0m : (decimal)nomBox.Value;
                await ViewModel.SettleConsignmentAsync(kdPemasok, nom, kasBox.SelectedItem?.ToString() ?? "Kantor", ketBox.Text?.Trim());
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.SettleConsignmentDetail_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void ReturnPurchase_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ViewModel.DetailNomor)) return;
            Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.INavigationService>()
                .NavigateTo(typeof(PurchaseReturnEntryPageViewModel).FullName!, new PurchaseReturnEntryNavArgs(ViewModel.DetailNomor));
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.ReturnPurchase_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void PrintPayableReceiptPdf_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ViewModel.DetailNomor)) return;
            var no = ViewModel.DetailNomor;
            var res = await ViewModel.ApiClient.DownloadBytesAsync($"/api/purchasing/payables/{Uri.EscapeDataString(no)}/receipt-pdf");
            if (!res.Success || res.Data is null || res.Data.Length < 4)
            {
                ViewModel.ErrorMessage = res.Error ?? "Gagal membuat PDF Kartu Hutang.";
                return;
            }
            Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.IPdfViewerService>()
                .OpenPdfBytes(res.Data, $"Kartu Hutang · {no}", $"kartu_hutang_{no}.pdf", BackOffice.Contracts.Services.PdfPrintProfile.DocumentA4, $"hutang:{no}");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.PrintPayableReceiptPdf_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void PayDebtDetail_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var row = ViewModel.GetSelectedRow();
            if (row is null) return;
            await ViewModel.EnsureSuppliersLoadedAsync();
            var presetSup = row.Raw.GetString("KODE_PEMASOK", "");
            if (string.IsNullOrWhiteSpace(presetSup))
            {
                var match = ViewModel.Suppliers.FirstOrDefault(s => !string.IsNullOrWhiteSpace(s.Kode) && string.Equals(s.Nama, row.Pihak, StringComparison.OrdinalIgnoreCase));
                presetSup = match?.Kode;
            }
            var dlg = new DebtPaymentDialog(ViewModel.ApiClient, ViewModel.Suppliers, ViewModel.UserLabel, presetSup, row.Nomor) { XamlRoot = XamlRoot };
            await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg, 960);
            if (dlg.SavedSuccessfully)
            {
                ViewModel.StatusMessage = dlg.ResultMessage;
                ViewModel.IsDetailOpen = false;
                await ViewModel.LoadAsync();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.PayDebtDetail_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void PayApInstallment_Click(object sender, RoutedEventArgs e) => PayDebtDetail_Click(sender, e);

    private async void BatchPaySupplier_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await ViewModel.EnsureSuppliersLoadedAsync();
            var presetSup = ViewModel.SelectedSupplierOption?.Kode;
            var dlg = new DebtPaymentDialog(ViewModel.ApiClient, ViewModel.Suppliers, ViewModel.UserLabel, presetSup) { XamlRoot = XamlRoot };
            await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg, 960);
            if (dlg.SavedSuccessfully)
            {
                ViewModel.StatusMessage = dlg.ResultMessage;
                await ViewModel.LoadAsync();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.BatchPaySupplier_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async Task ShowPurchaseDialogAsync()
    {
        await ViewModel.EnsureSuppliersLoadedAsync();
        var supList = ViewModel.Suppliers.Where(s => !string.IsNullOrEmpty(s.Kode)).ToList();

        var modeCombo = new ComboBox { Header = "Jenis Transaksi", SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        modeCombo.Items.Add("Order Pembelian (PO — Belum Tambah Stok)");
        modeCombo.Items.Add("Penerimaan Barang / Pembelian (Tambah Stok)");

        var pemasok = new ComboBox { Header = "Pemasok", ItemsSource = supList, DisplayMemberPath = "Nama", HorizontalAlignment = HorizontalAlignment.Stretch };
        if (supList.Count > 0) pemasok.SelectedIndex = 0;
        var gudang = new ComboBox { Header = "Gudang", ItemsSource = ViewModel.Warehouses, DisplayMemberPath = "Nama", SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };

        var noFakturBox = new TextBox { Header = "No. Faktur Supplier", PlaceholderText = "Opsional", Visibility = Visibility.Collapsed };
        var caraBayar = new ComboBox { Header = "Cara Bayar", SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch, Visibility = Visibility.Collapsed };
        caraBayar.Items.Add("Tunai"); caraBayar.Items.Add("Kredit"); caraBayar.Items.Add("Transfer");

        var potonganBox = new NumberBox { Header = "Potongan (Rp)", Minimum = 0, Value = 0 };
        var biayaLainBox = new NumberBox { Header = "Biaya Lain (Rp)", Minimum = 0, Value = 0 };
        var ketBox = new TextBox { Header = "Keterangan / Catatan", PlaceholderText = "Opsional..." };

        var pullPoCombo = new ComboBox { Header = "Tarik Order (PO) Menunggu (Opsional)", PlaceholderText = "Pilih PO untuk diterima...", HorizontalAlignment = HorizontalAlignment.Stretch, Visibility = Visibility.Collapsed };
        string? linkedPoNotrans = null;

        var itemsPanel = new StackPanel { Spacing = 6 };
        var itemLines = new List<(string Kode, string Nama, NumberBox Qty, NumberBox Hrg, StackPanel Row)>();
        var totalLbl = new TextBlock { FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Text = "Grand Total: Rp 0" };

        void Recalc()
        {
            decimal sub = 0;
            foreach (var l in itemLines)
                sub += (decimal)(double.IsNaN(l.Qty.Value) ? 0 : l.Qty.Value) * (decimal)(double.IsNaN(l.Hrg.Value) ? 0 : l.Hrg.Value);
            var pot = (decimal)(double.IsNaN(potonganBox.Value) ? 0 : potonganBox.Value);
            var biaya = (decimal)(double.IsNaN(biayaLainBox.Value) ? 0 : biayaLainBox.Value);
            var grand = Math.Max(0, sub - pot + biaya);
            totalLbl.Text = $"Subtotal ({itemLines.Count} item): Rp {sub.ToString("N0", IdCulture)}  ·  Grand Total: Rp {grand.ToString("N0", IdCulture)}";
        }

        potonganBox.ValueChanged += (_, _) => Recalc();
        biayaLainBox.ValueChanged += (_, _) => Recalc();

        void AddItemRow(string kode, string nama, decimal qty, decimal hrg)
        {
            var qBox = new NumberBox { Width = 78, Minimum = 1, Value = (double)Math.Max(1, qty) };
            var hBox = new NumberBox { Width = 110, Minimum = 0, Value = (double)Math.Max(0, hrg) };
            qBox.ValueChanged += (_, _) => Recalc();
            hBox.ValueChanged += (_, _) => Recalc();
            var del = new Button
            {
                Content = new FontIcon
                {
                    Glyph = "\uE711",
                    FontSize = 12,
                    FontFamily = Application.Current.Resources["SymbolThemeFontFamily"] as Microsoft.UI.Xaml.Media.FontFamily
                },
                Padding = new Thickness(6, 4, 6, 4)
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row.Children.Add(new TextBlock { Width = 160, VerticalAlignment = VerticalAlignment.Center, FontSize = 11, Text = $"{kode} · {nama}", TextTrimming = TextTrimming.CharacterEllipsis });
            row.Children.Add(qBox); row.Children.Add(hBox); row.Children.Add(del);
            var entry = (kode, nama, qBox, hBox, row);
            del.Click += (_, _) => { itemLines.Remove(entry); itemsPanel.Children.Remove(row); Recalc(); };
            itemLines.Add(entry);
            itemsPanel.Children.Add(row);
            Recalc();
        }

        var poLoaded = false;
        modeCombo.SelectionChanged += async (_, _) =>
        {
            bool isReceipt = modeCombo.SelectedIndex == 1;
            noFakturBox.Visibility = isReceipt ? Visibility.Visible : Visibility.Collapsed;
            caraBayar.Visibility = isReceipt ? Visibility.Visible : Visibility.Collapsed;
            pullPoCombo.Visibility = isReceipt ? Visibility.Visible : Visibility.Collapsed;
            if (!isReceipt)
            {
                linkedPoNotrans = null;
                return;
            }
            if (!poLoaded)
            {
                poLoaded = true;
                var poRes = await ViewModel.ApiClient.GetRowsAsync("/api/purchasing/orders?status=0&limit=50");
                if (poRes.Success && poRes.Data is not null)
                {
                    var opts = new List<FilterOption> { new("", "— Buat Penerimaan Baru Tanpa PO —") };
                    foreach (var r in poRes.Data)
                    {
                        var no = r.GetString("NOTRANS");
                        var supNm = r.GetString("NAMA_PEMASOK", r.GetString("KODE_PEMASOK"));
                        if (!string.IsNullOrEmpty(no)) opts.Add(new(no, $"{no} · {supNm}"));
                    }
                    pullPoCombo.ItemsSource = opts;
                    pullPoCombo.DisplayMemberPath = "Nama";
                    pullPoCombo.SelectedIndex = 0;
                }
            }
        };

        pullPoCombo.SelectionChanged += async (_, _) =>
        {
            if (pullPoCombo.SelectedItem is not FilterOption opt || string.IsNullOrEmpty(opt.Kode))
            {
                linkedPoNotrans = null;
                return;
            }
            var detRes = await ViewModel.ApiClient.GetRowAsync($"/api/purchasing/receipts/{Uri.EscapeDataString(opt.Kode)}");
            if (!detRes.Success || detRes.Data is null) return;
            linkedPoNotrans = opt.Kode;
            if (detRes.Data.Fields.TryGetValue("header", out var hdr) && hdr.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                var kdSup = hdr.TryGetProperty("KODE_PEMASOK", out var kp) ? kp.GetString() ?? "" : "";
                var matchSup = supList.FirstOrDefault(s => string.Equals(s.Kode, kdSup, StringComparison.OrdinalIgnoreCase));
                if (matchSup is not null) pemasok.SelectedItem = matchSup;
                potonganBox.Value = hdr.TryGetProperty("POTONGAN", out var pv) && pv.TryGetDecimal(out var pd) ? (double)pd : 0;
                biayaLainBox.Value = hdr.TryGetProperty("BIAYA_LAIN", out var bv) && bv.TryGetDecimal(out var bd) ? (double)bd : 0;
                ketBox.Text = hdr.TryGetProperty("KETERANGAN", out var kv) ? kv.GetString() ?? "" : "";
            }
            itemLines.Clear();
            itemsPanel.Children.Clear();
            if (detRes.Data.Fields.TryGetValue("items", out var arr) && arr.ValueKind == System.Text.Json.JsonValueKind.Array)
            {
                foreach (var it in arr.EnumerateArray())
                {
                    var kd = it.TryGetProperty("KODE_BARANG", out var kEl) ? kEl.GetString() ?? "" : "";
                    var nm = it.TryGetProperty("NAMA_BARANG", out var nEl) ? nEl.GetString() ?? kd : kd;
                    var q = it.TryGetProperty("QTY", out var qEl) && qEl.TryGetDecimal(out var qd) ? qd : 1m;
                    var h = it.TryGetProperty("HRG_BELI", out var hEl) && hEl.TryGetDecimal(out var hd) ? hd : 0m;
                    AddItemRow(kd, nm, q, h);
                }
            }
            Recalc();
        };

        var addKode = new TextBox { PlaceholderText = "Kode / PLU barang...", Width = 160 };
        var addBtn = new Button { Content = "+ Item" };
        addBtn.Click += async (_, _) =>
        {
            var k = addKode.Text.Trim();
            if (string.IsNullOrEmpty(k)) return;
            var scan = await ViewModel.ApiClient.ScanItemAsync(k);
            if (scan.Success && scan.Data is not null)
                AddItemRow(scan.Data.KodeBarang, scan.Data.NamaBarang, 1, scan.Data.HrgBeli);
            else
                AddItemRow(k, k, 1, 0);
            addKode.Text = string.Empty;
        };

        var minStockBtn = new Button { Content = "Cari Stok Minimum" };
        minStockBtn.Click += async (_, _) =>
        {
            var supKode = (pemasok.SelectedItem as FilterOption)?.Kode ?? "";
            var ep = string.IsNullOrEmpty(supKode) ? "/api/purchasing/low-stock-suggestions" : $"/api/purchasing/low-stock-suggestions?supplier={Uri.EscapeDataString(supKode)}";
            var res = await ViewModel.ApiClient.GetRowsAsync(ep);
            if (!res.Success || res.Data is null) return;
            foreach (var r in res.Data.Take(40))
            {
                var kd = r.GetString("KODE_BARANG");
                if (itemLines.Any(x => string.Equals(x.Kode, kd, StringComparison.OrdinalIgnoreCase))) continue;
                AddItemRow(kd, r.GetString("NAMA_BARANG"), r.GetDecimal("SUGGEST_QTY"), r.GetDecimal("HRG_BELI"));
            }
        };

        var addBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { addKode, addBtn, minStockBtn } };
        var topGrid = new Grid { ColumnSpacing = 8 };
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topGrid.Children.Add(pemasok);
        Grid.SetColumn(gudang, 1);
        topGrid.Children.Add(gudang);

        var receiptGrid = new Grid { ColumnSpacing = 8 };
        receiptGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        receiptGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        receiptGrid.Children.Add(noFakturBox);
        Grid.SetColumn(caraBayar, 1);
        receiptGrid.Children.Add(caraBayar);

        var feeGrid = new Grid { ColumnSpacing = 8 };
        feeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        feeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        feeGrid.Children.Add(potonganBox);
        Grid.SetColumn(biayaLainBox, 1);
        feeGrid.Children.Add(biayaLainBox);

        var body = new StackPanel
        {
            Spacing = 8,
            MinWidth = 520,
            Children = { modeCombo, pullPoCombo, topGrid, receiptGrid, feeGrid, ketBox, addBar, new ScrollViewer { MaxHeight = 220, Content = itemsPanel }, totalLbl }
        };
        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = "Buat PO / Penerimaan Barang Baru", Content = body, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && itemLines.Count > 0 && pemasok.SelectedItem is FilterOption sp)
        {
            bool isOrderOnly = modeCombo.SelectedIndex == 0;
            var bayar = caraBayar.SelectedItem?.ToString() ?? "Tunai";
            var reqItems = itemLines.Select(l => new PurchaseItemRequest
            {
                KodeBarang = l.Kode,
                Qty = (decimal)(double.IsNaN(l.Qty.Value) ? 1 : l.Qty.Value),
                HargaBeli = (decimal)(double.IsNaN(l.Hrg.Value) ? 0 : l.Hrg.Value)
            }).ToList();
            var pot = (decimal)(double.IsNaN(potonganBox.Value) ? 0 : potonganBox.Value);
            var biaya = (decimal)(double.IsNaN(biayaLainBox.Value) ? 0 : biayaLainBox.Value);
            var total = Math.Max(0, reqItems.Sum(x => x.Qty * x.HargaBeli) - pot + biaya);
            var kdGudang = (gudang.SelectedItem as FilterOption)?.Kode ?? "GD01";

            if (!isOrderOnly && !string.IsNullOrWhiteSpace(linkedPoNotrans))
            {
                await ViewModel.ReceiveOrderWithBodyAsync(linkedPoNotrans, new ReceiveOrderRequest
                {
                    KodeGudang = kdGudang,
                    NoFaktur = string.IsNullOrWhiteSpace(noFakturBox.Text) ? null : noFakturBox.Text.Trim(),
                    CaraBayar = bayar,
                    Potongan = pot,
                    BiayaLain = biaya,
                    JmlBayar = bayar == "Tunai" ? total : 0,
                    JmlCicilan = bayar == "Kredit" ? 1 : 0,
                    Catatan = string.IsNullOrWhiteSpace(ketBox.Text) ? null : ketBox.Text.Trim(),
                    Items = reqItems
                });
            }
            else
            {
                await ViewModel.CreatePurchaseAsync(new CreatePurchaseRequest
                {
                    IsOrderOnly = isOrderOnly,
                    KodePemasok = sp.Kode,
                    NoFaktur = isOrderOnly || string.IsNullOrWhiteSpace(noFakturBox.Text) ? null : noFakturBox.Text.Trim(),
                    KodeGudang = kdGudang,
                    CaraBayar = isOrderOnly ? "Tunai" : bayar,
                    Potongan = pot,
                    BiayaLain = biaya,
                    Keterangan = string.IsNullOrWhiteSpace(ketBox.Text) ? null : ketBox.Text.Trim(),
                    JmlBayar = !isOrderOnly && bayar == "Tunai" ? total : 0,
                    JmlCicilan = !isOrderOnly && bayar == "Kredit" ? 1 : 0,
                    Items = reqItems
                });
            }
        }
    }

    private async Task ShowReturnDialogAsync()
    {
        var refNo = new TextBox { Header = "No. Pembelian Asal", PlaceholderText = "PO..." };
        var gudang = new ComboBox { Header = "Gudang", ItemsSource = ViewModel.Warehouses, DisplayMemberPath = "Nama", SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        var kodeBrg = new TextBox { Header = "Kode Barang", PlaceholderText = "BRG001" };
        var qty = new NumberBox { Header = "Qty Retur", Value = 1, Minimum = 1 };
        var panel = new StackPanel { Spacing = 8, Children = { refNo, gudang, kodeBrg, qty } };

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = "Retur Pembelian", Content = panel, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(refNo.Text) && !string.IsNullOrWhiteSpace(kodeBrg.Text))
        {
            await ViewModel.CreateReturnAsync(new PurchaseReturnRequest
            {
                NoRefPembelian = refNo.Text.Trim(),
                KodeGudang = (gudang.SelectedItem as FilterOption)?.Kode ?? "GD01",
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
        var panel = new StackPanel { Spacing = 8, Children = { noBg, jml, noRef, ket } };

        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = "Catat Bilyet Giro / Cek", Content = panel, PrimaryButtonText = "Simpan", CloseButtonText = "Batal" };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(noBg.Text))
            await ViewModel.CreateGiroAsync(new GiroRequest { NoBg = noBg.Text.Trim(), JmlBg = (decimal)jml.Value, NoRef = noRef.Text.Trim(), Keterangan = ket.Text.Trim() });
    }

    // Multi-Select & Bulk Actions
    private void RowCheck_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox chk && chk.Tag is PurchasingRowModel r) chk.IsChecked = ViewModel.IsRowSelected(r.Nomor);
    }

    private void RowCheck_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox chk && chk.Tag is PurchasingRowModel r) ViewModel.SetRowSelected(r, chk.IsChecked == true);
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
        int cnt = ViewModel.Rows.Count(r => ViewModel.IsRowSelected(r.Nomor));
        SelectAllChk.IsChecked = cnt == 0 ? false : cnt == ViewModel.Rows.Count ? true : null;
    }

    private void RefreshRowCheckboxes()
    {
        foreach (var item in RowsList.Items)
            if (RowsList.ContainerFromItem(item) is ListViewItem lvi && FindCheckBox(lvi) is { } cb && cb.Tag is PurchasingRowModel r)
                cb.IsChecked = ViewModel.IsRowSelected(r.Nomor);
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

    private async void BulkReceivePo_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedCount == 0) return;
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Terima PO Massal (GRN)", $"Terima semua PO Menunggu di antara {ViewModel.SelectedCount:N0} transaksi terpilih ke gudang utama?", ViewModel.SelectedCount, "Terima PO")) return;
            var wh = ViewModel.Warehouses.FirstOrDefault()?.Kode ?? "GD01";
            await ViewModel.BulkReceiveSelectedOrdersAsync(wh);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.BulkReceivePo_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void BulkDeletePo_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedCount == 0) return;
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus PO Menunggu Massal", $"Hapus PO Menunggu di antara {ViewModel.SelectedCount:N0} transaksi terpilih? Pembelian yang sudah diterima tidak akan disentuh.", ViewModel.SelectedCount, "Hapus PO")) return;
            await ViewModel.BulkDeleteSelectedPendingOrdersAsync();
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.BulkDeletePo_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = await ViewModel.ExportSelectedCsvAsync();
            if (!string.IsNullOrWhiteSpace(path)) ViewModel.StatusMessage = $"CSV disimpan: {path}";
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PurchasingPage.ExportCsv_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }
}
