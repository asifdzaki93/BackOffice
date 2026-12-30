using System.Collections.Specialized;
using System.Text;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using BackOffice.Core.Contracts.Services;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;
using BackOffice.Views.Dialogs;
using global::Windows.Storage.Pickers;
using global::Windows.System;
using global::Windows.UI.Core;

namespace BackOffice.Views.Pages;

public sealed partial class TanyaDataAiPage : Page
{
    public TanyaDataAiPageViewModel ViewModel { get; }
    private bool _autoScrollSubscribed;

    public TanyaDataAiPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<TanyaDataAiPageViewModel>();
        InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        if (!_autoScrollSubscribed)
        {
            _autoScrollSubscribed = true;
            ViewModel.Messages.CollectionChanged += Messages_CollectionChanged;
            ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        }
        UpdateHistoryDrawerWidth();
        UpdateCenteredWidth(ChatScrollViewer.ActualWidth);

        try
        {
            await ViewModel.InitializeAsync();
            ScrollToBottom();
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "TanyaDataAiPage.Page_Loaded failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void ChatScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e) =>
        UpdateCenteredWidth(e.NewSize.Width);

    private void UpdateCenteredWidth(double availableWidth)
    {
        if (availableWidth <= 0) return;
        double target = Math.Min(820, Math.Max(340, availableWidth - 48));
        ChatFeedContainer.Width = target;
        ComposerContainer.Width = target;
    }

    private void UpdateHistoryDrawerWidth() =>
        HistoryColumn.Width = ViewModel.IsSidebarOpen ? new GridLength(296) : new GridLength(0);

    private void Messages_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        ScrollToBottom();

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModel.IsSidebarOpen))
            UpdateHistoryDrawerWidth();
        else if (e.PropertyName == nameof(ViewModel.IsBusy) && ViewModel.IsBusy)
            ScrollToBottom();
    }

    private void ScrollToBottom()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            ChatScrollViewer.UpdateLayout();
            ChatScrollViewer.ChangeView(null, ChatScrollViewer.ScrollableHeight, null, disableAnimation: false);
        });
    }

    private void ToggleHistory_Click(object sender, RoutedEventArgs e) =>
        ViewModel.ToggleSidebar();

    private void SessionItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: AiSessionItemVm vm })
            ViewModel.SelectSession(vm);
    }

    private void DeleteSession_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: AiSessionItemVm vm })
            ViewModel.DeleteSession(vm);
    }

    private async void QuickPrompt_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string p })
        {
            try { await ViewModel.SendQuickPromptAsync(p); }
            catch (Exception ex) { ViewModel.ErrorMessage = ex.Message; }
        }
    }

    private void PeriodPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string s } && int.TryParse(s, out var days))
            ViewModel.PeriodDays = days;
    }

    private void LeadTimePreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string s } && int.TryParse(s, out var lt))
            ViewModel.LeadTimeDays = lt;
    }

    private async void PromptInputBox_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        var shiftState = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift);
        if (shiftState.HasFlag(CoreVirtualKeyStates.Down))
            return; // Shift+Enter -> newline

        e.Handled = true;
        try { await ViewModel.SendMessageAsync(); }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "TanyaDataAiPage.PromptInputBox_PreviewKeyDown failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void OpenReceiptOcr_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var api = Ioc.Default.GetRequiredService<IKasirApiClient>();
            var dlgSvc = Ioc.Default.GetRequiredService<IDialogService>();
            var wizard = new ReceiptAiWizardDialog(api);
            if (await dlgSvc.ShowDialogAsync(App.MainWindow, wizard, 580) != ContentDialogResult.Primary || wizard.ParsedResult is null)
                return;

            var reviewDlg = new ReceiptScanReviewDialog(wizard.ParsedResult);
            if (await dlgSvc.ShowDialogAsync(App.MainWindow, reviewDlg, 1080) != ContentDialogResult.Primary)
                return;

            var outcome = await BackOffice.Helpers.ReceiptApplyHelper.EnsureAndBuildLinesAsync(api, reviewDlg.BuildResult());
            if (!outcome.Success)
            {
                ViewModel.ErrorMessage = outcome.Error;
                return;
            }

            Ioc.Default.GetRequiredService<INavigationService>()
                .NavigateTo(typeof(PurchaseEntryPageViewModel).FullName!, new PurchaseEntryNavArgs(ReceiptDraft: outcome));
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "TanyaDataAiPage.OpenReceiptOcr_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void ShowInfoDialog_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dlg = new ContentDialog
            {
                Title = "Tentang Asisten Toko",
                Content = "Asisten membantu Anda mengecek stok, barang hampir habis, hitungan untung-rugi, piutang & hutang jatuh tempo, stok opname, tanggal sekarang, hingga hitungan dagang harian.\n\nAsisten bekerja dalam mode baca saja sehingga stok, harga, dan transaksi toko Anda tetap aman.",
                CloseButtonText = "Tutup"
            };
            await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg, 460);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ShowInfoDialog_Click failed");
        }
    }

    private void OpenAiSettings_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Ioc.Default.GetRequiredService<INavigationService>()
                .NavigateTo(typeof(AdminPageViewModel).FullName!);
        }
        catch (Exception ex)
        {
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

            var navArgs = new PurchaseEntryNavArgs(
                StartAsOrder: true,
                SuggestedSupplier: card.SuggestedPoSupplier,
                SuggestedWarehouse: ViewModel.SelectedWarehouse?.Kode,
                DraftNotes: "Draf PO dari Asisten AI — harap tinjau sebelum disimpan.",
                SuggestedLines: lines);

            Ioc.Default.GetRequiredService<INavigationService>()
                .NavigateTo(typeof(PurchaseEntryPageViewModel).FullName!, navArgs);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Card_OpenPoCartRequested failed");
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
            Serilog.Log.Error(ex, "Card_OpenOpnameRequested failed");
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
            Serilog.Log.Error(ex, "Card_ExportCsvRequested failed");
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
