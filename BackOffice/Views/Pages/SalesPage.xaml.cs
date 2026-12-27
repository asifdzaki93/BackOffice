using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;

namespace BackOffice.Views.Pages;

public sealed partial class SalesPage : Page
{
    public SalesPageViewModel ViewModel { get; }

    public SalesPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<SalesPageViewModel>();
        DataContext = ViewModel;
        InitializeComponent();
        ViewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(SalesPageViewModel.SelectedCount) or nameof(SalesPageViewModel.Rows))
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
            Serilog.Log.Error(ex, "SalesPage.Retry_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void RowsList_ItemClick(object sender, ItemClickEventArgs e)
    {
        try
        {
            if (e.ClickedItem is SalesRowModel row)
                await ViewModel.OpenDetailAsync(row);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "SalesPage.RowsList_ItemClick failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void JumpToRef_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.JumpToRefSaleAsync(); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "SalesPage.JumpToRef_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void PrintReceiptPdf_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ViewModel.DetailNotrans)) return;
            var path = await ViewModel.DownloadReceiptPdfAsync(ViewModel.DetailNotrans);
            if (!string.IsNullOrWhiteSpace(path)) PrinterPrintHelper.OpenPdf(path);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "SalesPage.PrintReceiptPdf_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void PrintInvoicePdf_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ViewModel.DetailNotrans)) return;
            var api = Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
            var res = await api.DownloadSaleInvoicePdfAsync(ViewModel.DetailNotrans, "a4");
            if (!res.Success || res.Data is not { Length: > 0 })
            {
                ViewModel.ErrorMessage = res.Error ?? "Gagal mengunduh Faktur A4 PDF.";
                return;
            }
            var p = Path.Combine(Path.GetTempPath(), $"Faktur_{ViewModel.DetailNotrans}.pdf");
            await File.WriteAllBytesAsync(p, res.Data);
            PrinterPrintHelper.OpenPdf(p);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "SalesPage.PrintInvoicePdf_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void PrintDeliveryNotePdf_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ViewModel.DetailNotrans)) return;
            var api = Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
            var res = await api.DownloadSaleDeliveryNotePdfAsync(ViewModel.DetailNotrans, "a4");
            if (!res.Success || res.Data is not { Length: > 0 })
            {
                ViewModel.ErrorMessage = res.Error ?? "Gagal mengunduh Surat Jalan PDF.";
                return;
            }
            var p = Path.Combine(Path.GetTempPath(), $"SuratJalan_{ViewModel.DetailNotrans}.pdf");
            await File.WriteAllBytesAsync(p, res.Data);
            PrinterPrintHelper.OpenPdf(p);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "SalesPage.PrintDeliveryNotePdf_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ReturnSale_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var items = ViewModel.CurrentReturnableItems;
            if (items.Count == 0) { ViewModel.ErrorMessage = "Semua barang pada nota ini sudah diretur."; return; }

            var list = new StackPanel { Spacing = 8 };
            var controls = new List<(SaleReturnableItem Item, CheckBox Chk, NumberBox Qty)>();
            foreach (var it in items)
            {
                var chk = new CheckBox { Content = $"{it.NamaBarang} (maks {it.MaxQty:N0} {it.Satuan})", VerticalAlignment = VerticalAlignment.Center };
                var qty = new NumberBox { Width = 96, Minimum = 1, Maximum = (double)it.MaxQty, Value = 1 };
                var row = new Grid { ColumnSpacing = 8 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.Children.Add(chk);
                Grid.SetColumn(qty, 1);
                row.Children.Add(qty);
                list.Children.Add(row);
                controls.Add((it, chk, qty));
            }

            var refundCombo = new ComboBox { Header = "Metode Refund", HorizontalAlignment = HorizontalAlignment.Stretch, SelectedIndex = 0 };
            refundCombo.Items.Add("Tunai");
            refundCombo.Items.Add("Potong Piutang");
            refundCombo.Items.Add("Saldo Pelanggan");
            refundCombo.Items.Add("Tukar Barang");
            var tglPicker = new DatePicker { Header = "Tanggal Retur", Date = DateTimeOffset.Now };
            var root = new StackPanel { Spacing = 8, Children = { refundCombo, tglPicker, list } };

            var dlg = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"Buat Retur — {ViewModel.DetailNotrans}",
                Content = new ScrollViewer { MaxHeight = 420, Content = root },
                PrimaryButtonText = "Simpan Retur",
                CloseButtonText = "Batal"
            };
            if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
            {
                var reqItems = controls.Where(c => c.Chk.IsChecked == true)
                    .Select(c => new QtyItemRequest { KodeBarang = c.Item.KodeBarang, Qty = Math.Clamp((decimal)(double.IsNaN(c.Qty.Value) ? 1 : c.Qty.Value), 1, c.Item.MaxQty) })
                    .ToList();
                if (reqItems.Count == 0) return;
                await ViewModel.CreateReturnFromSaleAsync(new SaleReturnRequest
                {
                    NoRefPenjualan = ViewModel.DetailNotrans,
                    MetodeRefund = refundCombo.SelectedItem?.ToString() ?? "Tunai",
                    TglRetur = tglPicker.Date.Date,
                    Items = reqItems
                });
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "SalesPage.ReturnSale_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void PayDetail_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var row = ViewModel.GetSelectedRow();
            if (row is null) return;
            await ShowInstallmentPayDialogAsync(row.Notrans, ViewModel.GetNextUnpaidInstallment());
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "SalesPage.PayDetail_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void PayInstallment_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if ((sender as FrameworkElement)?.Tag is InstallmentScheduleItem item && !string.IsNullOrWhiteSpace(ViewModel.DetailNotrans))
                await ShowInstallmentPayDialogAsync(ViewModel.DetailNotrans, item);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "SalesPage.PayInstallment_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async Task ShowInstallmentPayDialogAsync(string notrans, InstallmentScheduleItem? term)
    {
        var idCulture = System.Globalization.CultureInfo.GetCultureInfo("id-ID");
        decimal sisaNota = ViewModel.DetailSisaPiutangValue > 0
            ? ViewModel.DetailSisaPiutangValue
            : (ViewModel.GetSelectedRow()?.Raw.GetDecimal("JML_SALDO") ?? 0m);
        decimal sisaTermin = term is not null && term.Sisa > 0 ? term.Sisa : sisaNota;
        int setoranKeVal = term?.SetoranKe ?? 1;
        int totalTermin = Math.Max(ViewModel.DetailJmlCicilan, setoranKeVal);

        var headerInfo = new TextBlock
        {
            Text = $"{ViewModel.DetailPelanggan} · {notrans}\n" +
                   $"Termin: Cicilan #{setoranKeVal} dari {totalTermin}" +
                   (string.IsNullOrWhiteSpace(term?.TglJatuhTempo) ? "" : $" · Jth Tempo: {term.TglJatuhTempo}") +
                   $"\nSisa Termin: Rp {sisaTermin.ToString("N0", idCulture)}  |  Sisa Total Nota: Rp {sisaNota.ToString("N0", idCulture)}",
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap
        };

        var jmlBayar = new NumberBox
        {
            Header = "Nominal Bayar (Rp)",
            Value = (double)sisaTermin,
            Minimum = 0,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact
        };

        var quickPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var btnTermin = new Button { Content = "Sesuai Termin", Padding = new Thickness(10, 4, 10, 4) };
        var btnHalf = new Button { Content = "50%", Padding = new Thickness(10, 4, 10, 4) };
        var btnFull = new Button { Content = "Bayar Penuh Nota", Padding = new Thickness(10, 4, 10, 4) };
        btnTermin.Click += (_, _) => jmlBayar.Value = (double)sisaTermin;
        btnHalf.Click += (_, _) => jmlBayar.Value = (double)Math.Round(sisaTermin / 2m, 0);
        btnFull.Click += (_, _) => jmlBayar.Value = (double)sisaNota;
        quickPanel.Children.Add(btnTermin);
        quickPanel.Children.Add(btnHalf);
        quickPanel.Children.Add(btnFull);

        var metode = new ComboBox
        {
            Header = "Metode Pembayaran",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = ViewModel.PaymentMethodOptions,
            SelectedIndex = 0
        };

        var tglBayar = new CalendarDatePicker
        {
            Header = "Tanggal Bayar",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Date = DateTimeOffset.Now
        };

        var potongan = new NumberBox { Header = "Potongan (Rp)", Value = 0, Minimum = 0 };
        var denda = new NumberBox { Header = "Denda (Rp)", Value = 0, Minimum = 0 };
        var potDendaGrid = new Grid { ColumnSpacing = 8 };
        potDendaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        potDendaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        potDendaGrid.Children.Add(potongan);
        Grid.SetColumn(denda, 1);
        potDendaGrid.Children.Add(denda);

        var noRef = new TextBox { Header = "No. Ref / Bank (Opsional)", PlaceholderText = "Mis. BCA / Ref QRIS" };
        var ket = new TextBox { Header = "Keterangan (Opsional)", PlaceholderText = "Catatan pelunasan" };

        var previewText = new TextBlock { FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        void UpdatePreview()
        {
            decimal byr = double.IsNaN(jmlBayar.Value) ? 0m : (decimal)jmlBayar.Value;
            decimal pot = double.IsNaN(potongan.Value) ? 0m : (decimal)potongan.Value;
            decimal dnd = double.IsNaN(denda.Value) ? 0m : (decimal)denda.Value;
            decimal kasMasuk = Math.Max(0m, byr + dnd);
            decimal estTermin = Math.Max(0m, sisaTermin - byr - pot);
            decimal estNota = Math.Max(0m, sisaNota - byr - pot);
            previewText.Text = $"Total Kas Diterima: Rp {kasMasuk.ToString("N0", idCulture)}\n" +
                               $"Est. Sisa Termin: Rp {estTermin.ToString("N0", idCulture)}  ·  Est. Sisa Piutang: Rp {estNota.ToString("N0", idCulture)}";
        }
        jmlBayar.ValueChanged += (_, _) => UpdatePreview();
        potongan.ValueChanged += (_, _) => UpdatePreview();
        denda.ValueChanged += (_, _) => UpdatePreview();
        UpdatePreview();

        var panel = new StackPanel
        {
            Spacing = 10,
            MinWidth = 380,
            Children = { headerInfo, jmlBayar, quickPanel, metode, tglBayar, potDendaGrid, noRef, ket, previewText }
        };

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Pelunasan Cicilan #{setoranKeVal} — {notrans}",
            Content = new ScrollViewer { MaxHeight = 520, Content = panel },
            PrimaryButtonText = "Simpan Pelunasan",
            CloseButtonText = "Batal",
            DefaultButton = ContentDialogButton.Primary
        };

        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary)
        {
            decimal byr = double.IsNaN(jmlBayar.Value) ? 0m : (decimal)jmlBayar.Value;
            decimal pot = double.IsNaN(potongan.Value) ? 0m : (decimal)potongan.Value;
            decimal dnd = double.IsNaN(denda.Value) ? 0m : (decimal)denda.Value;
            if (byr <= 0 && pot <= 0)
            {
                ViewModel.ErrorMessage = "Nominal bayar atau potongan harus lebih dari Rp 0.";
                return;
            }

            await ViewModel.PayReceivableAsync(notrans, new InstallmentPayRequest
            {
                SetoranKe = setoranKeVal,
                JmlBayar = byr,
                Potongan = pot,
                Denda = dnd,
                CaraBayar = metode.SelectedItem?.ToString() ?? "Tunai",
                TglBayar = tglBayar.Date?.DateTime.Date ?? DateTime.Today,
                NoRef = string.IsNullOrWhiteSpace(noRef.Text) ? null : noRef.Text.Trim(),
                Keterangan = ket.Text.Trim()
            });
        }
    }

    // Multi-Select
    private void RowCheck_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox chk && chk.Tag is SalesRowModel r)
            chk.IsChecked = ViewModel.IsRowSelected(r.Notrans);
    }

    private void RowCheck_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox chk && chk.Tag is SalesRowModel r)
            ViewModel.SetRowSelected(r, chk.IsChecked == true);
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
        int cnt = ViewModel.Rows.Count(r => ViewModel.IsRowSelected(r.Notrans));
        SelectAllChk.IsChecked = cnt == 0 ? false : cnt == ViewModel.Rows.Count ? true : null;
    }

    private void RefreshRowCheckboxes()
    {
        foreach (var item in RowsList.Items)
            if (RowsList.ContainerFromItem(item) is ListViewItem lvi && FindCheckBox(lvi) is { } cb && cb.Tag is SalesRowModel r)
                cb.IsChecked = ViewModel.IsRowSelected(r.Notrans);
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
            Serilog.Log.Error(ex, "SalesPage.ExportCsv_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }
}
