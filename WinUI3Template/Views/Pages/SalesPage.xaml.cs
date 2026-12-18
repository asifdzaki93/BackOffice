using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUI3Template.Infrastructure.Api.Models;
using WinUI3Template.ViewModels.Pages;

namespace WinUI3Template.Views.Pages;

public sealed partial class SalesPage : Page
{
    public SalesPageViewModel ViewModel { get; }

    public SalesPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<SalesPageViewModel>();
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

    private void Header_SearchSubmitted(object? sender, EventArgs e) =>
        _ = ViewModel.LoadCommand.ExecuteAsync(null);

    private async void Retry_Click(object sender, RoutedEventArgs e) =>
        await ViewModel.LoadCommand.ExecuteAsync(null);

    private async void RowsList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is SalesRowModel row)
            await ViewModel.OpenDetailAsync(row);
    }

    private async void PayDetail_Click(object sender, RoutedEventArgs e)
    {
        var row = ViewModel.GetSelectedRow();
        if (row is null) return;

        var setoranKe = new NumberBox { Header = "Cicilan Ke", Value = 1, Minimum = 1 };
        var jmlBayar = new NumberBox { Header = "Jumlah Bayar", Value = (double)row.Raw.GetDecimal("JML_SALDO") };
        var potongan = new NumberBox { Header = "Potongan", Value = 0 };
        var ket = new TextBox { Header = "Keterangan", PlaceholderText = "Opsional" };

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(setoranKe);
        panel.Children.Add(jmlBayar);
        panel.Children.Add(potongan);
        panel.Children.Add(ket);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Bayar Piutang: {row.Notrans}",
            Content = panel,
            PrimaryButtonText = "Bayar",
            CloseButtonText = "Batal"
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            await ViewModel.PayReceivableAsync(row.Notrans, new InstallmentPayRequest
            {
                SetoranKe = (int)setoranKe.Value,
                JmlBayar = (decimal)jmlBayar.Value,
                Potongan = (decimal)potongan.Value,
                Keterangan = ket.Text.Trim()
            });
        }
    }
}
