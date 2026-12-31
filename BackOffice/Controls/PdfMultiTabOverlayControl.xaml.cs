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
        var activeBg = ThemeBrushHelper.ResolveBrush("PageCanvasBrush", theme);
        var hoverBg = ThemeBrushHelper.ResolveBrush("SubtleFillColorSecondaryBrush", theme);
        var activeBorder = ThemeBrushHelper.ResolveBrush("CardBorderBrush", theme);
        var dividerBrush = ThemeBrushHelper.ResolveBrush("CardBorderBrush", theme);
        var accentBrush = ThemeBrushHelper.ResolveBrush("BrandAccentBrush", theme);
        var primaryFg = ThemeBrushHelper.ResolveBrush("TextFillColorPrimaryBrush", theme);
        var secondaryFg = ThemeBrushHelper.ResolveBrush("TextFillColorSecondaryBrush", theme);
        var transparentBrush = new SolidColorBrush(Colors.Transparent);
        var symbolFont = Application.Current.Resources["SymbolThemeFontFamily"] as FontFamily;

        int total = ViewerService.Tabs.Count;
        for (int i = 0; i < total; i++)
        {
            var tab = ViewerService.Tabs[i];
            bool isActive = ReferenceEquals(tab, ViewerService.ActiveTab);
            bool nextIsActive = i + 1 < total && ReferenceEquals(ViewerService.Tabs[i + 1], ViewerService.ActiveTab);

            var selectContent = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 7,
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
                FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = isActive ? primaryFg : secondaryFg
            });

            var selectBtn = new Button
            {
                Padding = new Thickness(11, 7, 4, 7),
                MinWidth = 0,
                MinHeight = 32,
                Background = transparentBrush,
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

            var closeIcon = new FontIcon
            {
                FontFamily = symbolFont,
                Glyph = "\uE8BB",
                FontSize = 9,
                Foreground = isActive ? primaryFg : secondaryFg
            };
            var closeBtn = new Button
            {
                Width = 20,
                Height = 20,
                MinWidth = 20,
                MinHeight = 20,
                Margin = new Thickness(2, 0, 7, 0),
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(10),
                Background = transparentBrush,
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
                Content = closeIcon
            };
            ToolTipService.SetToolTip(closeBtn, $"Tutup tab {tab.Title} (Ctrl+W)");
            closeBtn.PointerEntered += (_, _) => closeBtn.Background = hoverBg;
            closeBtn.PointerExited += (_, _) => closeBtn.Background = transparentBrush;
            closeBtn.Click += (_, _) => ViewerService.CloseTab(capturedTab);

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(selectBtn, 0);
            Grid.SetColumn(closeBtn, 1);
            row.Children.Add(selectBtn);
            row.Children.Add(closeBtn);

            var chromeTab = new Border
            {
                CornerRadius = new CornerRadius(10, 10, 0, 0),
                Background = isActive ? activeBg : transparentBrush,
                BorderBrush = isActive ? activeBorder : transparentBrush,
                BorderThickness = isActive ? new Thickness(1, 1, 1, 0) : new Thickness(0),
                Margin = isActive ? new Thickness(0) : new Thickness(0, 2, 0, 1),
                Child = row
            };
            Canvas.SetZIndex(chromeTab, isActive ? 2 : 0);

            if (!isActive)
            {
                chromeTab.PointerEntered += (_, _) => chromeTab.Background = hoverBg;
                chromeTab.PointerExited += (_, _) => chromeTab.Background = transparentBrush;
            }

            // Middle-click pada tab menutup tab (perilaku khas Chrome)
            chromeTab.PointerPressed += (_, e) =>
            {
                var pt = e.GetCurrentPoint(chromeTab);
                if (pt.Properties.IsMiddleButtonPressed)
                {
                    e.Handled = true;
                    ViewerService.CloseTab(capturedTab);
                }
            };

            TabStripPanel.Children.Add(chromeTab);

            // Pemisah vertikal halus antar-tab non-aktif seperti di Chrome
            if (!isActive && !nextIsActive && i < total - 1)
            {
                TabStripPanel.Children.Add(new Border
                {
                    Width = 1,
                    Height = 16,
                    Margin = new Thickness(1, 0, 1, 6),
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = dividerBrush
                });
            }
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

    private void MinimizeBtn_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        var theme = ThemeBrushHelper.GetEffectiveTheme(this);
        MinimizeBtn.Background = ThemeBrushHelper.ResolveBrush("SubtleFillColorSecondaryBrush", theme);
    }

    private void MinimizeBtn_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        MinimizeBtn.Background = new SolidColorBrush(Colors.Transparent);
    }

    private void CloseAllBtn_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        var theme = ThemeBrushHelper.GetEffectiveTheme(this);
        CloseAllBtn.Background = ThemeBrushHelper.ResolveBrush("DangerButtonHoverBgBrush", theme);
        CloseAllIcon.Foreground = ThemeBrushHelper.ResolveBrush("DangerButtonFgBrush", theme);
    }

    private void CloseAllBtn_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        var theme = ThemeBrushHelper.GetEffectiveTheme(this);
        CloseAllBtn.Background = new SolidColorBrush(Colors.Transparent);
        CloseAllIcon.Foreground = ThemeBrushHelper.ResolveBrush("TextFillColorPrimaryBrush", theme);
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
