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
            var no = ViewModel.DetailNotrans;
            var path = await ViewModel.DownloadReceiptPdfAsync(no);
            if (!string.IsNullOrWhiteSpace(path))
            {
                await Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.IPdfViewerService>()
                    .OpenPdfFileAsync(path, $"Struk · {no}", BackOffice.Contracts.Services.PdfPrintProfile.ThermalReceipt, $"struk:{no}");
            }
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
            var no = ViewModel.DetailNotrans;
            var api = Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
            var res = await api.DownloadSaleInvoicePdfAsync(no, "a4");
            if (!res.Success || res.Data is not { Length: > 0 })
            {
                ViewModel.ErrorMessage = res.Error ?? "Gagal mengunduh Faktur A4 PDF.";
                return;
            }
            Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.IPdfViewerService>()
                .OpenPdfBytes(res.Data, $"Faktur A4 · {no}", $"Faktur_{no}.pdf", BackOffice.Contracts.Services.PdfPrintProfile.DocumentA4, $"faktur:{no}");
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
            var no = ViewModel.DetailNotrans;
            var api = Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
            var res = await api.DownloadSaleDeliveryNotePdfAsync(no, "a4");
            if (!res.Success || res.Data is not { Length: > 0 })
            {
                ViewModel.ErrorMessage = res.Error ?? "Gagal mengunduh Surat Jalan PDF.";
                return;
            }
            Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.IPdfViewerService>()
                .OpenPdfBytes(res.Data, $"Surat Jalan · {no}", $"SuratJalan_{no}.pdf", BackOffice.Contracts.Services.PdfPrintProfile.DocumentA4, $"sj:{no}");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "SalesPage.PrintDeliveryNotePdf_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void PrintReturnPdf_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ViewModel.DetailNotrans)) return;
            var no = ViewModel.DetailNotrans;
            var api = Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
            var res = await api.DownloadSaleReturnPdfAsync(no, "a4");
            if (!res.Success || res.Data is not { Length: > 0 })
            {
                ViewModel.ErrorMessage = res.Error ?? "Gagal mengunduh Bukti Retur Penjualan PDF.";
                return;
            }
            Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.IPdfViewerService>()
                .OpenPdfBytes(res.Data, $"Retur Jual · {no}", $"ReturJual_{no}.pdf", BackOffice.Contracts.Services.PdfPrintProfile.DocumentA4, $"rj:{no}");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "SalesPage.PrintReturnPdf_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void OpenNewReturn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!ViewModel.CanReturnMenu) return;
            Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.INavigationService>()
                .NavigateTo(typeof(SalesReturnEntryPageViewModel).FullName!);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "SalesPage.OpenNewReturn_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void ReturnSale_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ViewModel.DetailNotrans) || ViewModel.CurrentReturnableItems.Count == 0) return;
            Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.INavigationService>()
                .NavigateTo(typeof(SalesReturnEntryPageViewModel).FullName!, new SalesReturnEntryNavArgs(ViewModel.DetailNotrans));
        }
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
