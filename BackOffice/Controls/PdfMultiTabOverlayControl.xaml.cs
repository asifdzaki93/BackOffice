using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using BackOffice.Contracts.Services;
using BackOffice.Helpers;
using global::Windows.System;
using global::Windows.UI.Core;

namespace BackOffice.Controls;

public sealed partial class PdfMultiTabOverlayControl : UserControl
{
    public IPdfViewerService ViewerService { get; }
    private PdfViewerTabItem? _loadedTab;
    private byte[]? _loadedBytesRef;
    private bool _isLoadingTab;
    private int _loadGeneration;

    public PdfMultiTabOverlayControl()
    {
        ViewerService = Ioc.Default.GetRequiredService<IPdfViewerService>();
        DataContext = ViewerService;
        InitializeComponent();

        ViewerService.PropertyChanged += OnViewerServicePropertyChanged;
        ViewerService.Tabs.CollectionChanged += OnTabsCollectionChanged;
        ActualThemeChanged += (_, _) => RebuildTabStrip();
        RebuildTabStrip();
    }

    public void Detach()
    {
        ViewerService.PropertyChanged -= OnViewerServicePropertyChanged;
        ViewerService.Tabs.CollectionChanged -= OnTabsCollectionChanged;
        DocCanvas.DisposeResources();
    }

    private void OnTabsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RebuildTabStrip();
    }

    public void RebuildTabStrip()
    {
        TabStripPanel.Children.Clear();
        var theme = ThemeBrushHelper.GetEffectiveTheme(this);
        var activeBg = ThemeBrushHelper.ResolveBrush("CardSurfaceBrush", theme);
        var inactiveBg = ThemeBrushHelper.ResolveBrush("CardSubtleBrush", theme);
        var accentBrush = ThemeBrushHelper.ResolveBrush("BrandAccentBrush", theme);
        var borderBrush = ThemeBrushHelper.ResolveBrush("CardBorderBrush", theme);
        var primaryFg = ThemeBrushHelper.ResolveBrush("TextFillColorPrimaryBrush", theme);
        var secondaryFg = ThemeBrushHelper.ResolveBrush("TextFillColorSecondaryBrush", theme);
        var symbolFont = Application.Current.Resources["SymbolThemeFontFamily"] as FontFamily;

        foreach (var tab in ViewerService.Tabs)
        {
            bool isActive = ReferenceEquals(tab, ViewerService.ActiveTab);

            var selectContent = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center
            };
            selectContent.Children.Add(new FontIcon
            {
                FontFamily = symbolFont,
                Glyph = "\uE8A5",
                FontSize = 12,
                Foreground = isActive ? accentBrush : secondaryFg
            });
            selectContent.Children.Add(new TextBlock
            {
                Text = tab.Title,
                MaxWidth = 210,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12,
                FontWeight = isActive ? FontWeights.Bold : FontWeights.SemiBold,
                Foreground = isActive ? primaryFg : secondaryFg
            });

            var selectBtn = new Button
            {
                Padding = new Thickness(9, 5, 6, 5),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Content = selectContent
            };
            ToolTipService.SetToolTip(selectBtn, $"{tab.Title} ({tab.FileName})");
            var capturedTab = tab;
            selectBtn.Click += async (_, _) =>
            {
                if (!ReferenceEquals(ViewerService.ActiveTab, capturedTab))
                    ViewerService.ActiveTab = capturedTab;
                else
                    await RefreshActiveTabAsync();
            };

            var closeBtn = new Button
            {
                Padding = new Thickness(6, 5, 8, 5),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
                Content = new FontIcon
                {
                    FontFamily = symbolFont,
                    Glyph = "\uE711",
                    FontSize = 10,
                    Foreground = secondaryFg
                }
            };
            ToolTipService.SetToolTip(closeBtn, $"Tutup tab {tab.Title} (Ctrl+W)");
            closeBtn.Click += (_, _) => ViewerService.CloseTab(capturedTab);

            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0 };
            row.Children.Add(selectBtn);
            row.Children.Add(closeBtn);

            var pill = new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = isActive ? activeBg : inactiveBg,
                BorderBrush = isActive ? accentBrush : borderBrush,
                BorderThickness = isActive ? new Thickness(1.5) : new Thickness(1),
                Child = row
            };

            TabStripPanel.Children.Add(pill);
        }
    }

    public async Task RefreshActiveTabAsync()
    {
        RebuildTabStrip();

        var active = ViewerService.ActiveTab;
        if (active is null)
        {
            _loadedTab = null;
            _loadedBytesRef = null;
            DocCanvas.DisposeResources();
            return;
        }

        if (ReferenceEquals(_loadedTab, active) &&
            ReferenceEquals(_loadedBytesRef, active.PdfBytes) &&
            (_isLoadingTab || DocCanvas.HasRenderedPages))
        {
            return;
        }

        if (_loadedTab is not null && !ReferenceEquals(_loadedTab, active))
            SavePreviousTabViewState();

        int gen = ++_loadGeneration;
        _loadedTab = active;
        _loadedBytesRef = active.PdfBytes;
        _isLoadingTab = true;

        try
        {
            await DocCanvas.LoadPdfAsync(
                active.PdfBytes,
                active.FileName,
                active.PrintProfile,
                active.SavedPageNumber,
                active.SavedZoomPercent,
                active.SavedRotationDegrees);
        }
        finally
        {
            if (gen == _loadGeneration)
                _isLoadingTab = false;
        }
    }

    private void SavePreviousTabViewState()
    {
        if (_loadedTab is null) return;
        var (page, zoom, rot) = DocCanvas.GetViewState();
        _loadedTab.SavedPageNumber = page;
        _loadedTab.SavedZoomPercent = zoom;
        _loadedTab.SavedRotationDegrees = rot;
    }

    private async void OnViewerServicePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IPdfViewerService.ActiveTab))
            await RefreshActiveTabAsync();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        SavePreviousTabViewState();
        ViewerService.Minimize();
    }

    private void CloseAll_Click(object sender, RoutedEventArgs e)
    {
        _loadedTab = null;
        _loadedBytesRef = null;
        _isLoadingTab = false;
        DocCanvas.DisposeResources();
        ViewerService.CloseAll();
    }

    private async void Overlay_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        bool ctrl = (InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control) & CoreVirtualKeyStates.Down) != 0;
        if (ctrl && e.Key == VirtualKey.W)
        {
            e.Handled = true;
            ViewerService.CloseTab(ViewerService.ActiveTab);
        }
        else if (ctrl && e.Key == VirtualKey.Tab)
        {
            e.Handled = true;
            ViewerService.SelectNextTab();
        }
        else if (ctrl && e.Key == VirtualKey.P)
        {
            e.Handled = true;
            await DocCanvas.PrintCurrentAsync();
        }
        else if (ctrl && e.Key == VirtualKey.S)
        {
            e.Handled = true;
            await DocCanvas.SaveCurrentAsync();
        }
        else if (!ctrl && e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            SavePreviousTabViewState();
            ViewerService.Minimize();
        }
    }
}
