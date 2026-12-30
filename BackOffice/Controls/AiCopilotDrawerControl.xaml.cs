using System.Collections.Specialized;
using System.Text;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using BackOffice.Core.Contracts.Services;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Controls;
using BackOffice.ViewModels.Pages;
using global::Windows.Storage.Pickers;
using global::Windows.System;
using global::Windows.UI.Core;

namespace BackOffice.Controls;

public sealed partial class AiCopilotDrawerControl : UserControl
{
    public AiCopilotDrawerViewModel ViewModel { get; }
    private bool _subscribed;

    public AiCopilotDrawerControl()
    {
        ViewModel = Ioc.Default.GetRequiredService<AiCopilotDrawerViewModel>();
        InitializeComponent();
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        if (!_subscribed)
        {
            _subscribed = true;
            ViewModel.Messages.CollectionChanged += Messages_CollectionChanged;
            ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        }
        UpdateFeedWidth(DrawerScrollViewer.ActualWidth);
        try { await ViewModel.LoadStatusAsync(); }
        catch { /* status badge fallback handles offline cleanly */ }
    }

    private void DrawerScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e) =>
        UpdateFeedWidth(e.NewSize.Width);

    private void UpdateFeedWidth(double availableWidth)
    {
        if (availableWidth <= 0) return;
        DrawerFeedStack.Width = Math.Max(260, availableWidth - 24);
    }

    private void Messages_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        ScrollToBottom();

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModel.IsBusy) && ViewModel.IsBusy)
            ScrollToBottom();
    }

    private void ScrollToBottom()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            DrawerScrollViewer.UpdateLayout();
            DrawerScrollViewer.ChangeView(null, DrawerScrollViewer.ScrollableHeight, null, disableAnimation: false);
        });
    }

    private async void StarterPrompt_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string p })
        {
            try { await ViewModel.SendQuickPromptAsync(p); }
            catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
        }
    }

    private async void DrawerPromptBox_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        var shift = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift);
        if (shift.HasFlag(CoreVirtualKeyStates.Down)) return;

        e.Handled = true;
        try { await ViewModel.SendMessageAsync(); }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "AiCopilotDrawerControl.DrawerPromptBox_PreviewKeyDown failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void Card_ActionLinkRequested(object? sender, AnalystActionLinkDto action)
    {
        try
        {
            Ioc.Default.GetRequiredService<BackOffice.Services.AiCopilotCoordinatorService>()
                .NavigateToActionLink(action);
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void Card_OpenPoCartRequested(object? sender, AnalystStructuredCardDto card)
    {
        try
        {
            var lines = (card.SuggestedPoLines ?? [])
                .Where(l => !string.IsNullOrWhiteSpace(l.ItemId) && l.Qty > 0)
                .Select(l => new AiSuggestedPoLineNav(l.ItemId, l.ItemName, l.Qty, l.Unit, l.EstimatedUnitCost))
                .ToList();

            Ioc.Default.GetRequiredService<INavigationService>()
                .NavigateTo(typeof(PurchaseEntryPageViewModel).FullName!, new PurchaseEntryNavArgs(
                    StartAsOrder: true,
                    SuggestedSupplier: card.SuggestedPoSupplier,
                    DraftNotes: "Draf PO dari Asisten AI — harap tinjau sebelum disimpan.",
                    SuggestedLines: lines));
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void Card_OpenOpnameRequested(object? sender, EventArgs e)
    {
        try
        {
            Ioc.Default.GetRequiredService<INavigationService>()
                .NavigateTo(typeof(StockAdjustmentEntryPageViewModel).FullName!);
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void Card_ExportCsvRequested(object? sender, AnalystStructuredCardDto card)
    {
        try
        {
            if (card.TableHeaders is null || card.TableRows is null || card.TableRows.Count == 0)
                return;

            var picker = new FileSavePicker
            {
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
                SuggestedFileName = $"AsistenAI_{DateTime.Now:yyyyMMdd_HHmm}"
            };
            picker.FileTypeChoices.Add("CSV (UTF-8)", [".csv"]);
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

            var file = await picker.PickSaveFileAsync();
            if (file is null) return;

            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", card.TableHeaders.Select(EscapeCsv)));
            foreach (var row in card.TableRows)
                sb.AppendLine(string.Join(",", row.Cells.Select(EscapeCsv)));

            await File.WriteAllTextAsync(file.Path, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = $"Gagal menyimpan CSV: {ex.Message}";
        }
    }

    private static string EscapeCsv(string? s)
    {
        var val = s ?? string.Empty;
        if (val.Contains(',') || val.Contains('"') || val.Contains('\n') || val.Contains('\r'))
            return $"\"{val.Replace("\"", "\"\"")}\"";
        return val;
    }
}

