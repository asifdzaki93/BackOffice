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

    public static double ComputeSafeContentHeight(double availableHeight) =>
        Math.Clamp(availableHeight - 168.0, 360.0, 560.0);

    private static void ConfigureDialogForWindow(ContentDialog dialog, Window window, double? preferredWidth = null)
    {
        if (window.Content is FrameworkElement root)
        {
            dialog.XamlRoot = root.XamlRoot;
            if (root.ActualTheme is ElementTheme.Light or ElementTheme.Dark)
                dialog.RequestedTheme = root.ActualTheme;

            double availW = root.XamlRoot?.Size.Width > 0 ? Math.Max(420.0, root.XamlRoot.Size.Width - 48.0) : 1120.0;
            double availH = root.XamlRoot?.Size.Height > 0 ? Math.Max(420.0, root.XamlRoot.Size.Height - 36.0) : 732.0;
            double safeH = ComputeSafeContentHeight(availH);

            double contentW = preferredWidth
                ?? (dialog.Content as FrameworkElement)?.Width
                ?? (dialog.Content as FrameworkElement)?.MinWidth
                ?? double.NaN;
            if (!double.IsNaN(contentW) && contentW > 0)
            {
                dialog.Resources["ContentDialogMaxWidth"] = Math.Clamp(contentW + 52.0, 420.0, Math.Min(1160.0, availW));
            }
            dialog.Resources["ContentDialogMaxHeight"] = Math.Min(880.0, availH);
            dialog.Resources["OverlayCornerRadius"] = new CornerRadius(12);
            dialog.CornerRadius = new CornerRadius(12);

            if (dialog.Content is FrameworkElement contentEl)
            {
                contentEl.MaxHeight = safeH;
            }
        }

        if (dialog.PrimaryButtonStyle is null &&
            !string.IsNullOrWhiteSpace(dialog.PrimaryButtonText) &&
            Application.Current?.Resources.TryGetValue("SuccessButtonStyle", out var succObj) == true &&
            succObj is Style successStyle)
        {
            dialog.PrimaryButtonStyle = successStyle;
        }

        if (dialog.CloseButtonStyle is null &&
            !string.IsNullOrWhiteSpace(dialog.CloseButtonText) &&
            Application.Current?.Resources.TryGetValue("DangerButtonStyle", out var dangObj) == true &&
            dangObj is Style dangerStyle)
        {
            dialog.CloseButtonStyle = dangerStyle;
        }
    }

    public async Task<ContentDialogResult> ShowDialogAsync(Window window, ContentDialog dialog, double? preferredWidth = null)
    {
        await _dialogGate.WaitAsync();
        try
        {
            ConfigureDialogForWindow(dialog, window, preferredWidth);
            return await dialog.ShowAsync();
        }
        finally
        {
            _dialogGate.Release();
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
                IsTitleBarVisible = false,
                CornerRadius = new CornerRadius(12)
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
                IsTitleBarVisible = false,
                CornerRadius = new CornerRadius(12)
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
                IsTitleBarVisible = false,
                CornerRadius = new CornerRadius(12)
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
