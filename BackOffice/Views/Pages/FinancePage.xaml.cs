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
        var saldoAwal = new NumberBox { Header = "Saldo Awal", Value = 0 };
        var jmlTrans = new NumberBox { Header = "Total Transaksi Tunai", Value = 0 };
        var jmlSetor = new NumberBox { Header = "Jumlah Setor", Value = 0 };
        var catatan = new TextBox { Header = "Catatan" };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(saldoAwal);
        panel.Children.Add(jmlTrans);
        panel.Children.Add(jmlSetor);
        panel.Children.Add(catatan);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Setoran Kasir",
            Content = panel,
            PrimaryButtonText = "Simpan",
            CloseButtonText = "Batal"
        };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dialog) == ContentDialogResult.Primary)
        {
            await ViewModel.SaveDepositAsync(new SetoranKasirRequest
            {
                SaldoAwal = (decimal)saldoAwal.Value,
                JmlTransTunai = (decimal)jmlTrans.Value,
                JmlSetor = (decimal)jmlSetor.Value,
                Catatan = catatan.Text.Trim()
            });
        }
    }
}

