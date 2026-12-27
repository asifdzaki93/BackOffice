using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SuGarToolkit.Controls.Dialogs;
using BackOffice.Core.Contracts.Services;
using BackOffice.Core.Extensions;

namespace BackOffice.Core.Services;

public class DialogService : IDialogService
{
    private readonly SemaphoreSlim _dialogGate = new(1, 1);
    private readonly string Ok = "ButtonOk.Content".GetLocalizedString();
    private readonly string Cancel = "ButtonCancel.Content".GetLocalizedString();

    public static WidgetDialogResult MapTwoButtonResult(ContentDialogResult result) => result switch
    {
        ContentDialogResult.Primary => WidgetDialogResult.Left,
        ContentDialogResult.Secondary => WidgetDialogResult.Right,
        _ => WidgetDialogResult.Unknown
    };

    public static WidgetDialogResult MapThreeButtonResult(ContentDialogResult result) => result switch
    {
        ContentDialogResult.Primary => WidgetDialogResult.Left,
        ContentDialogResult.Secondary => WidgetDialogResult.Center,
        ContentDialogResult.None => WidgetDialogResult.Right,
        _ => WidgetDialogResult.Unknown
    };

    private static void ConfigureDialogForWindow(ContentDialog dialog, Window window)
    {
        if (window.Content is FrameworkElement root)
        {
            dialog.XamlRoot = root.XamlRoot;
            if (root.ActualTheme is ElementTheme.Light or ElementTheme.Dark)
                dialog.RequestedTheme = root.ActualTheme;
        }
    }

    #region Window Dialog

    public async Task ShowOneButtonDialogAsync(Window window, string title, string content)
    {
        await _dialogGate.WaitAsync();
        try
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = content,
                PrimaryButtonText = Ok,
                DefaultButton = ContentDialogButton.Primary
            };
            ConfigureDialogForWindow(dialog, window);
            await dialog.ShowAsync();
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    public async Task<WidgetDialogResult> ShowTwoButtonDialogAsync(Window window, string title, string content, string leftButton = null!, string rightButton = null!)
    {
        leftButton = string.IsNullOrWhiteSpace(leftButton) ? Ok : leftButton;
        rightButton = string.IsNullOrWhiteSpace(rightButton) ? Cancel : rightButton;

        await _dialogGate.WaitAsync();
        try
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = content,
                PrimaryButtonText = leftButton,
                SecondaryButtonText = rightButton,
                DefaultButton = ContentDialogButton.Primary
            };
            ConfigureDialogForWindow(dialog, window);
            return MapTwoButtonResult(await dialog.ShowAsync());
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    public async Task<WidgetDialogResult> ShowThreeButtonDialogAsync(Window window, string title, string content, string leftButton = null!, string centerButton = null!, string rightButton = null!)
    {
        if (string.IsNullOrWhiteSpace(centerButton))
            return await ShowTwoButtonDialogAsync(window, title, content, leftButton, rightButton);

        leftButton = string.IsNullOrWhiteSpace(leftButton) ? Ok : leftButton;
        rightButton = string.IsNullOrWhiteSpace(rightButton) ? Cancel : rightButton;

        await _dialogGate.WaitAsync();
        try
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = content,
                PrimaryButtonText = leftButton,
                SecondaryButtonText = centerButton,
                CloseButtonText = rightButton,
                DefaultButton = ContentDialogButton.Primary
            };
            ConfigureDialogForWindow(dialog, window);
            return MapThreeButtonResult(await dialog.ShowAsync());
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    #endregion

    #region Full Screen Dialog

    public async Task ShowFullScreenOneButtonDialogAsync(string title, string content)
    {
        await _dialogGate.WaitAsync();
        try
        {
            var dialog = new WindowedContentDialog
            {
                WindowTitle = title,
                Title = title,
                Content = content,
                OwnerWindow = null,
                PrimaryButtonText = Ok,
                IsTitleBarVisible = false
            };
            await dialog.ShowAsync();
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    public async Task<WidgetDialogResult> ShowFullScreenTwoButtonDialogAsync(string title, string content, string leftButton = null!, string rightButton = null!)
    {
        leftButton = string.IsNullOrWhiteSpace(leftButton) ? Ok : leftButton;
        rightButton = string.IsNullOrWhiteSpace(rightButton) ? Cancel : rightButton;

        await _dialogGate.WaitAsync();
        try
        {
            var dialog = new WindowedContentDialog
            {
                WindowTitle = title,
                Title = title,
                Content = content,
                OwnerWindow = null,
                PrimaryButtonText = leftButton,
                SecondaryButtonText = rightButton,
                IsTitleBarVisible = false
            };
            return MapTwoButtonResult(await dialog.ShowAsync());
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    public async Task<WidgetDialogResult> ShowFullScreenThreeButtonDialogAsync(string title, string content, string leftButton = null!, string centerButton = null!, string rightButton = null!)
    {
        if (string.IsNullOrWhiteSpace(centerButton))
            return await ShowFullScreenTwoButtonDialogAsync(title, content, leftButton, rightButton);

        leftButton = string.IsNullOrWhiteSpace(leftButton) ? Ok : leftButton;
        rightButton = string.IsNullOrWhiteSpace(rightButton) ? Cancel : rightButton;

        await _dialogGate.WaitAsync();
        try
        {
            var dialog = new WindowedContentDialog
            {
                WindowTitle = title,
                Title = title,
                Content = content,
                OwnerWindow = null,
                PrimaryButtonText = leftButton,
                SecondaryButtonText = centerButton,
                CloseButtonText = rightButton,
                IsTitleBarVisible = false
            };
            return MapThreeButtonResult(await dialog.ShowAsync());
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    #endregion
}

public enum WidgetDialogResult
{
    Unknown,
    Left,
    Center,
    Right
}
