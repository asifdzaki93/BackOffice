using System.ComponentModel;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Dialogs;
using global::Windows.System;
using global::Windows.UI.Core;

namespace BackOffice.Controls;

public sealed partial class SearchItemPanelControl : UserControl, IDisposable
{
    public SearchItemDialogViewModel? ViewModel { get; private set; }
    public event EventHandler<ScannedItemDto>? ItemCommitted;

    private readonly DispatcherTimer _debounceTimer;
    private bool _isInitializing = true;
    private bool _keyboardWired;
    private bool _disposed;

    public SearchItemPanelControl()
    {
        InitializeComponent();

        _debounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(260) };
        _debounceTimer.Tick += async (_, _) =>
        {
            _debounceTimer.Stop();
            if (ViewModel is not null)
                await ViewModel.SearchAsync();
        };
    }

    public void Initialize(
        IKasirApiClient api,
        bool prioritizePurchasePrice = true,
        bool consignmentOnly = false,
        string? supplierCode = null,
        string? supplierName = null)
    {
        if (ViewModel is not null)
        {
            ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            ViewModel.Dispose();
        }

        ViewModel = new SearchItemDialogViewModel(api, prioritizePurchasePrice, consignmentOnly, supplierCode, supplierName);
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        DataContext = ViewModel;
        Bindings.Update();

        if (!_keyboardWired)
        {
            _keyboardWired = true;
            PreviewKeyDown += OnPanelPreviewKeyDown;
            DialogKeyboardHelper.WireSearchBoxToList(
                SearchBox,
                ResultsListView,
                onSearchEnter: async () =>
                {
                    _debounceTimer.Stop();
                    if (ViewModel is not null)
                        await ViewModel.SearchAsync();
                },
                onCommitSelection: () =>
                {
                    var picked = CommitCurrentSelection();
                    if (picked is not null)
                        ItemCommitted?.Invoke(this, picked);
                },
                getLastCompletedQuery: () => ViewModel?.LastCompletedQuery ?? "__UNSET__");
        }
    }

    public async Task ActivateAsync(string? initialQuery = null, string? supplierCode = null, string? supplierName = null)
    {
        if (ViewModel is null) return;
        _isInitializing = true;
        _debounceTimer.Stop();
        ViewModel.ResetForSession(initialQuery, supplierCode, supplierName);
        SearchBox.Focus(FocusState.Programmatic);
        await ViewModel.SearchAsync();
        _isInitializing = false;
    }

    public void Deactivate()
    {
        _debounceTimer.Stop();
    }

    public ScannedItemDto? CommitCurrentSelection()
    {
        if (ViewModel is null) return null;
        ViewModel.CommitSelection();
        return ViewModel.CommittedItem;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _debounceTimer.Stop();
        if (ViewModel is not null)
        {
            ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            ViewModel.Dispose();
            ViewModel = null;
        }
    }

    private async void OnSearchButtonClick(object sender, RoutedEventArgs e)
    {
        _debounceTimer.Stop();
        if (ViewModel is not null)
            await ViewModel.SearchAsync();
    }

    private void OnSearchBoxTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isInitializing || ViewModel is null) return;
        _debounceTimer.Stop();
        _debounceTimer.Start();
    }

    private void OnPanelPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        bool ctrl = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);
        if ((ctrl && e.Key == VirtualKey.F) || e.Key == VirtualKey.F3)
        {
            e.Handled = true;
            SearchBox.Focus(FocusState.Programmatic);
            SearchBox.SelectAll();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SearchItemDialogViewModel.ProductImageUrl)) return;
        var src = SafeImageHelper.FromUrlOrPath(ViewModel?.ProductImageUrl);
        ProductImage.Source = src;
        if (ViewModel is not null)
            ViewModel.HasProductImage = src is not null;
    }

    private void OnProductImageFailed(object sender, ExceptionRoutedEventArgs e)
    {
        ProductImage.Source = null;
        if (ViewModel is not null)
            ViewModel.HasProductImage = false;
    }

    private void OnListDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (ViewModel?.SelectedRow is not null)
        {
            var picked = CommitCurrentSelection();
            if (picked is not null)
                ItemCommitted?.Invoke(this, picked);
        }
    }
}

