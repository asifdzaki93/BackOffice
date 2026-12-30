using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using BackOffice.Core.Contracts.Services;
using BackOffice.ViewModels.Pages;
using global::Windows.System;
using global::Windows.UI.Core;

namespace BackOffice.Views.Dialogs;

public sealed partial class HomeAiQuickAskDialog : ContentDialog
{
    private static bool _isShowing;

    public string? SubmittedPrompt { get; private set; }

    public HomeAiQuickAskDialog()
    {
        InitializeComponent();
        Opened += (_, _) => QuestionBox.Focus(FocusState.Programmatic);
    }

    private void Chip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string prompt } && !string.IsNullOrWhiteSpace(prompt))
        {
            SubmittedPrompt = prompt.Trim();
            Hide();
        }
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var q = QuestionBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(q))
        {
            args.Cancel = true;
            return;
        }
        SubmittedPrompt = q;
    }

    private void QuestionBox_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        var shift = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift);
        if (shift.HasFlag(CoreVirtualKeyStates.Down)) return;

        var q = QuestionBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(q)) return;

        e.Handled = true;
        SubmittedPrompt = q;
        Hide();
    }

    public static async Task OpenAndNavigateAsync()
    {
        if (_isShowing || App.MainWindow is null) return;
        _isShowing = true;
        try
        {
            var dlg = new HomeAiQuickAskDialog();
            var dlgSvc = Ioc.Default.GetRequiredService<IDialogService>();
            await dlgSvc.ShowDialogAsync(App.MainWindow, dlg, 540);
            if (!string.IsNullOrWhiteSpace(dlg.SubmittedPrompt))
            {
                Ioc.Default.GetRequiredService<INavigationService>()
                    .NavigateTo(
                        typeof(TanyaDataAiPageViewModel).FullName!,
                        new TanyaDataAiNavArgs(dlg.SubmittedPrompt, StartNewSession: true));
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "HomeAiQuickAskDialog.OpenAndNavigateAsync failed");
        }
        finally
        {
            _isShowing = false;
        }
    }
}

