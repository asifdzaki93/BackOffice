using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;

namespace BackOffice.Views.Pages;

public sealed partial class FinancePage : Page
{
    public FinancePageViewModel ViewModel { get; }

    public FinancePage()
    {
        ViewModel = Ioc.Default.GetRequiredService<FinancePageViewModel>();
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

    private void GroupCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GroupCombo.SelectedItem is ComboBoxItem item && item.Tag is string g)
            ViewModel.PettyGroup = g;
    }

    private async void Retry_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.LoadCommand.ExecuteAsync(null); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "FinancePage.Retry_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedTabIndex == 0) await ShowPettyCashDialogAsync();
            else if (ViewModel.SelectedTabIndex == 1) await ShowDepositDialogAsync();
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "FinancePage.Add_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void Transfer_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dari = new ComboBox { Header = "Dari Kelompok", SelectedIndex = 0 };
            dari.Items.Add("Kantor");
            dari.Items.Add("Bank");
            var ke = new ComboBox { Header = "Ke Kelompok", SelectedIndex = 1 };
            ke.Items.Add("Kantor");
            ke.Items.Add("Bank");
            var nominal = new NumberBox { Header = "Nominal", Value = 0 };
            var ket = new TextBox { Header = "Keterangan", Text = "Mutasi Kas" };

            var panel = new StackPanel { Spacing = 8 };
            panel.Children.Add(dari);
            panel.Children.Add(ke);
            panel.Children.Add(nominal);
            panel.Children.Add(ket);

            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Mutasi Kas",
                Content = panel,
                PrimaryButtonText = "Proses",
                CloseButtonText = "Batal"
            };
            if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary)
            {
                await ViewModel.TransferCashAsync(
                    dari.SelectedItem?.ToString() ?? "Kantor",
                    ke.SelectedItem?.ToString() ?? "Bank",
                    (decimal)nominal.Value,
                    ket.Text.Trim());
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "FinancePage.Transfer_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async Task ShowPettyCashDialogAsync()
    {
        var jenis = new ComboBox { Header = "Jenis", SelectedIndex = 0 };
        jenis.Items.Add("Masuk");
        jenis.Items.Add("Keluar");
        var nominal = new NumberBox { Header = "Nominal", Value = 0 };
        var ket = new TextBox { Header = "Keterangan" };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(jenis);
        panel.Children.Add(nominal);
        panel.Children.Add(ket);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Catat Petty Cash ({ViewModel.PettyGroup})",
            Content = panel,
            PrimaryButtonText = "Simpan",
            CloseButtonText = "Batal"
        };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(ket.Text))
        {
            await ViewModel.SavePettyCashAsync(new PettyCashRequest
            {
                Kelompok = ViewModel.PettyGroup,
                Jenis = jenis.SelectedItem?.ToString() ?? "Masuk",
                Nominal = (decimal)nominal.Value,
                Keterangan = ket.Text.Trim()
            });
        }
    }

    private async Task ShowDepositDialogAsync()
    {
        var api = Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
        string? activeNotrans = null;
        decimal saldoAwal = 0m, transTunai = 0m, serverKeluar = 0m;

        var activeRes = await api.GetActiveDepositAsync();
        if (activeRes.Success && activeRes.Data is not null)
        {
            activeNotrans = activeRes.Data.GetString("NOTRANS", activeRes.Data.GetString("notrans", ""));
            if (!string.IsNullOrWhiteSpace(activeNotrans) && activeNotrans != "-")
            {
                var sumRes = await api.GetDepositSummaryAsync(activeNotrans);
                if (sumRes.Success && sumRes.Data is { } sd)
                {
                    saldoAwal = sd.GetDecimal("saldoAwal");
                    if (saldoAwal == 0m) saldoAwal = sd.GetDecimal("SALDO_AWAL");
                    transTunai = sd.GetDecimal("totalTunai");
                    if (transTunai == 0m) transTunai = sd.GetDecimal("TOTAL_TUNAI");
                    serverKeluar = sd.GetDecimal("totalKeluar");
                    if (serverKeluar == 0m) serverKeluar = sd.GetDecimal("TOTAL_KELUAR");
                }
            }
            else activeNotrans = null;
        }

        var dialog = new BackOffice.Views.Dialogs.FinanceDepositDialog(activeNotrans, saldoAwal, transTunai, serverKeluar);
        if (await Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
                .ShowDialogAsync(App.MainWindow, dialog, 760) == ContentDialogResult.Primary && dialog.ResultRequest is not null)
        {
            await ViewModel.SaveDepositAsync(dialog.ResultRequest);
            if (!string.IsNullOrWhiteSpace(activeNotrans))
            {
                await OpenDepositPdfAsync(activeNotrans);
            }
        }
    }

    private async void PrintRowDepositPdf_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string notrans && !string.IsNullOrWhiteSpace(notrans))
            await OpenDepositPdfAsync(notrans);
    }

    private async Task OpenDepositPdfAsync(string notrans)
    {
        try
        {
            var api = Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
            var pdf = await api.DownloadDepositPdfAsync(notrans);
            if (pdf.Success && pdf.Data is { Length: > 0 })
            {
                Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.IPdfViewerService>()
                    .OpenPdfBytes(pdf.Data, $"Setoran · {notrans}", $"Setoran_{notrans}.pdf", BackOffice.Contracts.Services.PdfPrintProfile.DocumentA4, $"setoran:{notrans}");
            }
            else
            {
                ViewModel.ErrorMessage = pdf.Error ?? "Gagal mengunduh PDF bukti setoran kasir.";
            }
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = $"Gagal membuka PDF setoran: {ex.Message}";
        }
    }
}

