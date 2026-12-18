using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinUI3Template.ViewModels.Pages;

namespace WinUI3Template.Views.Pages;

public sealed partial class ReportsPage : Page
{
    public ReportsPageViewModel ViewModel { get; }

    public ReportsPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<ReportsPageViewModel>();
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

    private void ReportCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        if (ReportCombo.SelectedItem is ComboBoxItem item && item.Tag is string key)
            ViewModel.SelectedReportKey = key;
    }

    private async void Retry_Click(object sender, RoutedEventArgs e) =>
        await ViewModel.LoadCommand.ExecuteAsync(null);

    private async void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        var csv = await ViewModel.GetCsvContentAsync();
        if (string.IsNullOrEmpty(csv)) return;

        var picker = new FileSavePicker();
        picker.FileTypeChoices.Add("File CSV", [".csv"]);
        picker.SuggestedFileName = $"{ViewModel.SelectedReportKey}_{DateTime.Now:yyyyMMdd}";
        WinRT.Interop.InitializeWithWindow.Initialize(picker, App.MainWindow.WindowHandle);

        var file = await picker.PickSaveFileAsync();
        if (file is not null)
        {
            await File.WriteAllTextAsync(file.Path, csv);
            ViewModel.StatusMessage = $"Berhasil diekspor ke {file.Name}.";
        }
    }
}
