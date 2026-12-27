using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using BackOffice.Core.Contracts.Services;
using BackOffice.Infrastructure.Api;
using BackOffice.ViewModels.Pages;
using BackOffice.Views.Dialogs;
using Windows.System;

namespace BackOffice.Views.Pages;

public sealed partial class TanyaDataAiPage : Page
{
    public TanyaDataAiPageViewModel ViewModel { get; }

    public TanyaDataAiPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<TanyaDataAiPageViewModel>();
        InitializeComponent();
    }

    public Visibility IsEmptyVisible(int count) => count == 0 ? Visibility.Visible : Visibility.Collapsed;
    public Visibility HasMessagesVisible(int count) => count > 0 ? Visibility.Visible : Visibility.Collapsed;

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try { await ViewModel.LoadStatusAsync(); }
        catch (Exception ex) { Serilog.Log.Error(ex, "TanyaDataAiPage.Page_Loaded failed"); ViewModel.ErrorMessage = ex.Message; }
    }

    private void QuickPrompt_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string p })
            ViewModel.UseQuickPromptCommand.Execute(p);
    }

    private async void PromptBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            try { await ViewModel.SendMessageAsync(); }
            catch (Exception ex) { Serilog.Log.Error(ex, "TanyaDataAiPage.PromptBox_KeyDown failed"); ViewModel.ErrorMessage = ex.Message; }
        }
    }

    private async void OpenReceiptOcr_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var api = Ioc.Default.GetRequiredService<IKasirApiClient>();
            var dlg = new ReceiptAiWizardDialog(api);
            await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg, 860);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "TanyaDataAiPage.OpenReceiptOcr_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }
}

