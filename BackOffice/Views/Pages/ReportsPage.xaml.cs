using System.Text;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Storage.Pickers;
using Windows.System;
using BackOffice.ViewModels.Pages;

namespace BackOffice.Views.Pages;

public sealed partial class ReportsPage : Page
{
    public ReportsPageViewModel ViewModel { get; }

    public ReportsPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<ReportsPageViewModel>();
        DataContext = ViewModel;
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

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        ViewModel.CancelPendingOperations();
    }

    private async void Retry_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.LoadCommand.ExecuteAsync(null); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ReportsPage.Retry_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ProductSearch_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        try
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                await ViewModel.ApplyProductSearchCommand.ExecuteAsync(null);
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ReportsPage.ProductSearch_KeyDown failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ReportList_ItemClick(object sender, ItemClickEventArgs e)
    {
        try
        {
            if (e.ClickedItem is ReportTableRow row)
            {
                if (row.IsExpandable)
                    await ViewModel.ToggleRowExpandCommand.ExecuteAsync(row);
                else if (ViewModel.IsProductSalesReport)
                    await ViewModel.OpenProductDetailAsync(row);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ReportsPage.ReportList_ItemClick failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ExpandRow_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is Button { Tag: ReportTableRow row })
                await ViewModel.ToggleRowExpandCommand.ExecuteAsync(row);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ReportsPage.ExpandRow_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void CategoryPieChart_SliceClicked(object sender, string kodeKelompok) 
    {
        try { await ViewModel.SelectCategorySliceCommand.ExecuteAsync(kodeKelompok); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ReportsPage.CategoryPieChart_SliceClicked failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var csv = await ViewModel.GetCsvContentAsync();
            if (string.IsNullOrEmpty(csv)) return;

            var path = await Ioc.Default.GetRequiredService<IFilePickerService>()
                .PickSaveFileAsync($"{ViewModel.SelectedReportKey}_{DateTime.Now:yyyyMMdd}", "File CSV", ".csv");
            if (!string.IsNullOrEmpty(path))
            {
                await File.WriteAllTextAsync(path, csv, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                ViewModel.StatusMessage = $"Berhasil diekspor ke {Path.GetFileName(path)}.";
            }
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = $"Gagal mengekspor CSV: {ex.Message}";
        }
    }
}
