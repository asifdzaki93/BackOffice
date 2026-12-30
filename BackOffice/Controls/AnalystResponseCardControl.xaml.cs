using System.Text.RegularExpressions;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;
using global::Windows.ApplicationModel.DataTransfer;
using global::Windows.UI;

namespace BackOffice.Controls;

public sealed partial class AnalystResponseCardControl : UserControl
{
    private static readonly Regex InlineTokenRegex = new(
        @"(\[[^\]]+\]\(https?://[^\s)]+\)|\*\*[^*]+\*\*|`[^`]+`|\*[^*\n]+\*|https?://[^\s)]+)",
        RegexOptions.Compiled);
    private static readonly Regex NumberedListRegex = new(@"^(\d+[.)])\s+(.+)$", RegexOptions.Compiled);
    private static readonly Regex TableSeparatorRegex = new(@"^\s*\|?\s*:?-{2,}:?\s*(\|\s*:?-{2,}:?\s*)+\|?\s*$", RegexOptions.Compiled);
    private static readonly Regex HorizontalRuleRegex = new(@"^\s*(-{3,}|\*{3,}|_{3,})\s*$", RegexOptions.Compiled);

    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(
            nameof(Message),
            typeof(AiChatMessageVm),
            typeof(AnalystResponseCardControl),
            new PropertyMetadata(null, OnMessageChanged));

    public event EventHandler<AnalystStructuredCardDto>? OpenPoCartRequested;
    public event EventHandler? OpenOpnameRequested;
    public event EventHandler<AnalystStructuredCardDto>? ExportCsvRequested;
    public event EventHandler<AnalystActionLinkDto>? ActionLinkRequested;

    public AiChatMessageVm? Message
    {
        get => (AiChatMessageVm?)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    private string _copyableText = string.Empty;
    private DispatcherTimer? _copyResetTimer;

    public AnalystResponseCardControl()
    {
        InitializeComponent();
        Loaded += (_, _) => Render();
        ActualThemeChanged += (_, _) => Render();
        Unloaded += (_, _) => _copyResetTimer?.Stop();
    }

    private static void OnMessageChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AnalystResponseCardControl ctrl)
            ctrl.Render();
    }

    private bool IsDark => ThemeBrushHelper.GetEffectiveTheme(this) == ElementTheme.Dark;

    private Brush ResolveNonTransparentBrush(string key, Color fallbackLight, Color fallbackDark)
    {
        var b = ThemeBrushHelper.ResolveBrush(key, ThemeBrushHelper.GetEffectiveTheme(this));
        if (b is SolidColorBrush scb && scb.Color.A > 0)
            return scb;
        return new SolidColorBrush(IsDark ? fallbackDark : fallbackLight);
    }

    private Brush PrimaryTextBrush() =>
        ResolveNonTransparentBrush("TableHeaderTextBrush", Color.FromArgb(255, 24, 24, 27), Color.FromArgb(255, 243, 244, 246));

    private Brush SecondaryTextBrush() =>
        ResolveNonTransparentBrush("ChartAxisTextBrush", Color.FromArgb(255, 71, 85, 105), Color.FromArgb(255, 156, 163, 175));

    private Brush CardSurfaceBrush() =>
        ResolveNonTransparentBrush("CardSurfaceBrush", Color.FromArgb(240, 255, 255, 255), Color.FromArgb(220, 37, 41, 50));

    private Brush CardSubtleBrush() =>
        ResolveNonTransparentBrush("CardSubtleBrush", Color.FromArgb(18, 15, 23, 42), Color.FromArgb(26, 255, 255, 255));

    private Brush CardBorderBrush() =>
        ResolveNonTransparentBrush("CardBorderBrush", Color.FromArgb(36, 15, 23, 42), Color.FromArgb(38, 255, 255, 255));

    private Brush AccentBrush() =>
        ResolveNonTransparentBrush("BrandAccentBrush", Color.FromArgb(255, 15, 108, 189), Color.FromArgb(255, 76, 194, 255));

    private void Render()
    {
        var msg = Message;
        if (msg is null) return;

        var card = msg.Card ?? new AnalystStructuredCardDto
        {
            Title = "Jawaban Asisten",
            VerifiedFacts = msg.Content
        };

        TimestampText.Text = msg.TimestampText;
        CardTitleText.Text = string.IsNullOrWhiteSpace(card.Title) || card.Title == "Jawaban Asisten"
            ? string.Empty
            : $"· {card.Title}";

        // Mode Badge
        if (card.IsMutationRefused)
        {
            SetBadge(ModeBadge, ModeBadgeText, "Baca Saja", "danger");
            ModeBadge.Visibility = Visibility.Visible;
        }
        else if (card.IsOfflineFallback)
        {
            SetBadge(ModeBadge, ModeBadgeText, string.IsNullOrWhiteSpace(card.ModeLabel) ? "Mode Lokal" : card.ModeLabel, "warning");
            ModeBadge.Visibility = Visibility.Visible;
        }
        else
        {
            ModeBadge.Visibility = Visibility.Collapsed;
        }

        // Alerts InfoBar
        var alerts = (card.DataQualityAlerts ?? [])
            .Where(a => !string.IsNullOrWhiteSpace(a))
            .ToList();
        if (alerts.Count > 0)
        {
            AlertsInfoBar.Severity = card.IsMutationRefused ? InfoBarSeverity.Error : InfoBarSeverity.Warning;
            AlertsInfoBar.Message = string.Join(" · ", alerts);
            AlertsInfoBar.IsOpen = true;
            AlertsInfoBar.Visibility = Visibility.Visible;
        }
        else
        {
            AlertsInfoBar.IsOpen = false;
            AlertsInfoBar.Visibility = Visibility.Collapsed;
        }

        // Main Body (Full Markdown)
        var body = string.IsNullOrWhiteSpace(card.VerifiedFacts) ? msg.Content : card.VerifiedFacts;
        if (!string.IsNullOrWhiteSpace(body))
        {
            RenderMarkdownBlocks(BodyMarkdownHost, body.Trim(), 14.0);
            BodyMarkdownHost.Visibility = Visibility.Visible;
        }
        else
        {
            BodyMarkdownHost.Children.Clear();
            BodyMarkdownHost.Visibility = Visibility.Collapsed;
        }

        // KPI Strip
        var kpis = (card.Kpis ?? []).Take(3).ToList();
        var hasTable = (card.TableHeaders?.Count ?? 0) > 0 && (card.TableRows?.Count ?? 0) > 0;
        var showKpis = kpis.Count > 0 && !(!hasTable && kpis.All(k => LocalAiFallbackHelper.IsZeroOrBlankKpi(k.Value)));
        if (showKpis)
        {
            RenderKpis(kpis);
            KpiContainer.Visibility = Visibility.Visible;
        }
        else
        {
            KpiContainer.Visibility = Visibility.Collapsed;
        }

        // Structured Table
        if (hasTable)
        {
            BuildTableInto(TableStack, card.TableHeaders!, card.TableRows!, alignments: null);
            TableContainer.Visibility = Visibility.Visible;
        }
        else
        {
            TableStack.Children.Clear();
            TableContainer.Visibility = Visibility.Collapsed;
        }

        // Estimates
        if (!string.IsNullOrWhiteSpace(card.EstimatesAndProjections))
        {
            RenderMarkdownBlocks(EstimatesMarkdownHost, card.EstimatesAndProjections.Trim(), 13.0);
            EstimatesContainer.Visibility = Visibility.Visible;
        }
        else
        {
            EstimatesMarkdownHost.Children.Clear();
            EstimatesContainer.Visibility = Visibility.Collapsed;
        }

        // Recommendation
        if (!string.IsNullOrWhiteSpace(card.Recommendation))
        {
            RenderMarkdownBlocks(RecommendationMarkdownHost, card.Recommendation.Trim(), 13.5);
            RecommendationMarkdownHost.Visibility = Visibility.Visible;
        }
        else
        {
            RecommendationMarkdownHost.Children.Clear();
            RecommendationMarkdownHost.Visibility = Visibility.Collapsed;
        }

        // Action Links (Deep-Link Navigasi ke Halaman / Tab / Laporan)
        RenderActionLinks(card.SuggestedActions);

        // Action Pills
        bool showPo = (card.SuggestedPoLines?.Count ?? 0) > 0 || card.IsMutationRefused;
        OpenPoButton.Visibility = showPo ? Visibility.Visible : Visibility.Collapsed;
        OpenOpnameButton.Visibility = card.ShowOpnameAction ? Visibility.Visible : Visibility.Collapsed;
        ExportCsvButton.Visibility = hasTable ? Visibility.Visible : Visibility.Collapsed;

        // Meta Footer
        if (!string.IsNullOrWhiteSpace(msg.MetaText))
        {
            MetaFooterText.Text = msg.MetaText;
            MetaFooterText.Visibility = Visibility.Visible;
        }
        else
        {
            MetaFooterText.Visibility = Visibility.Collapsed;
        }

        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(card.VerifiedFacts)) parts.Add(card.VerifiedFacts.Trim());
        if (!string.IsNullOrWhiteSpace(card.EstimatesAndProjections)) parts.Add(card.EstimatesAndProjections.Trim());
        if (!string.IsNullOrWhiteSpace(card.Recommendation)) parts.Add(card.Recommendation.Trim());
        _copyableText = parts.Count > 0 ? string.Join("\n\n", parts) : (msg.Content ?? string.Empty);
    }

    private void RenderActionLinks(List<AnalystActionLinkDto>? actions)
    {
        ActionLinksHost.Children.Clear();
        if (actions is null || actions.Count == 0)
        {
            ActionLinksHost.Visibility = Visibility.Collapsed;
            return;
        }

        var accent = AccentBrush();
        var bg = ResolveNonTransparentBrush("StatusInfoBgBrush", Color.FromArgb(255, 232, 240, 254), Color.FromArgb(255, 26, 46, 76));
        var symbolFont = Application.Current.Resources["SymbolThemeFontFamily"] as FontFamily;

        var currentRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        ActionLinksHost.Children.Add(currentRow);
        int rowChars = 0;

        foreach (var act in actions.Where(a => !string.IsNullOrWhiteSpace(a.Label) && !string.IsNullOrWhiteSpace(a.TargetRoute)).Take(3))
        {
            if (rowChars > 0 && rowChars + act.Label.Length > 34)
            {
                currentRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
                ActionLinksHost.Children.Add(currentRow);
                rowChars = 0;
            }
            rowChars += act.Label.Length + 4;

            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            if (!string.IsNullOrWhiteSpace(act.Glyph))
            {
                content.Children.Add(new FontIcon
                {
                    FontFamily = symbolFont,
                    FontSize = 12,
                    Foreground = accent,
                    Glyph = act.Glyph
                });
            }
            content.Children.Add(new TextBlock
            {
                Text = act.Label,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = accent,
                VerticalAlignment = VerticalAlignment.Center
            });
            content.Children.Add(new FontIcon
            {
                FontFamily = symbolFont,
                FontSize = 10.5,
                Foreground = accent,
                Glyph = "\uE72A",
                Opacity = 0.8
            });

            var captured = act;
            var btn = new Button
            {
                Padding = new Thickness(11, 5, 10, 5),
                Background = bg,
                BorderBrush = accent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Content = content
            };
            ToolTipService.SetToolTip(btn, $"Langsung buka {act.Label}");
            btn.Click += (_, _) => ActionLinkRequested?.Invoke(this, captured);
            currentRow.Children.Add(btn);
        }

        ActionLinksHost.Visibility = ActionLinksHost.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RenderKpis(List<AnalystKpiDto> kpis)
    {
        KpiGrid.Children.Clear();
        KpiGrid.ColumnDefinitions.Clear();
        var dividerBrush = CardBorderBrush();
        var secBrush = SecondaryTextBrush();

        for (int i = 0; i < kpis.Count; i++)
        {
            if (i > 0)
            {
                KpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var div = new Border
                {
                    Width = 1,
                    Height = 32,
                    Margin = new Thickness(4, 0, 4, 0),
                    Background = dividerBrush
                };
                Grid.SetColumn(div, (i * 2) - 1);
                KpiGrid.Children.Add(div);
            }

            KpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var kpi = kpis[i];
            var stack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Spacing = 2,
                Padding = new Thickness(8, 2, 8, 2)
            };
            stack.Children.Add(new TextBlock
            {
                Text = kpi.Value,
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = ResolveToneFgBrush(kpi.Tone),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            stack.Children.Add(new TextBlock
            {
                Text = kpi.Label,
                FontSize = 11,
                Foreground = secBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(stack, i * 2);
            KpiGrid.Children.Add(stack);
        }
    }

    private void RenderMarkdownBlocks(StackPanel host, string markdown, double baseSize)
    {
        host.Children.Clear();
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var accent = AccentBrush();
        var primary = PrimaryTextBrush();
        var secondary = SecondaryTextBrush();
        var borderBrush = CardBorderBrush();
        var subtleBrush = CardSubtleBrush();
        var surfaceBrush = CardSurfaceBrush();

        int i = 0;
        var textBuffer = new List<string>();

        void FlushTextBuffer()
        {
            if (textBuffer.Count == 0) return;
            var rtb = new RichTextBlock
            {
                FontSize = baseSize,
                LineHeight = baseSize + 8,
                Foreground = primary,
                IsTextSelectionEnabled = true,
                TextWrapping = TextWrapping.Wrap
            };
            foreach (var rawLine in textBuffer)
            {
                var line = rawLine.TrimEnd();
                if (string.IsNullOrWhiteSpace(line)) continue;
                var trimmed = line.TrimStart();
                var para = new Paragraph { Margin = new Thickness(0, 0, 0, 4) };

                bool isBullet = trimmed.StartsWith("- ") || trimmed.StartsWith("* ") || trimmed.StartsWith("• ");
                var numMatch = NumberedListRegex.Match(trimmed);
                string content = trimmed;

                if (isBullet)
                {
                    para.TextIndent = -14;
                    para.Margin = new Thickness(14, 0, 0, 3);
                    para.Inlines.Add(new Run { Text = "•  ", FontWeight = FontWeights.SemiBold, Foreground = accent });
                    content = trimmed[2..].TrimStart();
                }
                else if (numMatch.Success)
                {
                    para.TextIndent = -18;
                    para.Margin = new Thickness(18, 0, 0, 3);
                    para.Inlines.Add(new Run { Text = $"{numMatch.Groups[1].Value} ", FontWeight = FontWeights.SemiBold, Foreground = accent });
                    content = numMatch.Groups[2].Value;
                }
                else if (trimmed.StartsWith("> "))
                {
                    para.Margin = new Thickness(10, 2, 0, 4);
                    para.Inlines.Add(new Run { Text = "│ ", Foreground = accent, FontWeight = FontWeights.Bold });
                    content = trimmed[2..];
                }

                AppendFormattedInlines(para.Inlines, content, accent, primary, secondary, baseSize);
                rtb.Blocks.Add(para);
            }
            if (rtb.Blocks.Count > 0)
                host.Children.Add(rtb);
            textBuffer.Clear();
        }

        while (i < lines.Length)
        {
            var rawLine = lines[i];
            var trimmed = rawLine.Trim();

            // 1. Fenced code block
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                FlushTextBuffer();
                i++;
                var codeLines = new List<string>();
                while (i < lines.Length && !lines[i].Trim().StartsWith("```", StringComparison.Ordinal))
                {
                    codeLines.Add(lines[i]);
                    i++;
                }
                i++; // skip closing ```
                host.Children.Add(new Border
                {
                    Padding = new Thickness(12, 10, 12, 10),
                    Background = subtleBrush,
                    BorderBrush = borderBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Child = new ScrollViewer
                    {
                        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                        Content = new TextBlock
                        {
                            Text = string.Join("\n", codeLines),
                            FontFamily = new FontFamily("Consolas"),
                            FontSize = Math.Max(11.5, baseSize - 1.5),
                            Foreground = primary,
                            IsTextSelectionEnabled = true
                        }
                    }
                });
                continue;
            }

            // 2. Markdown Pipe Table (| a | b | followed by |---|---|)
            if (i + 1 < lines.Length && trimmed.Contains('|') && TableSeparatorRegex.IsMatch(lines[i + 1]))
            {
                FlushTextBuffer();
                var headers = SplitMarkdownRow(trimmed);
                var aligns = SplitMarkdownRow(lines[i + 1]).Select(ParseAlignment).ToList();
                i += 2;
                var tableRows = new List<AnalystTableRowDto>();
                while (i < lines.Length && lines[i].Trim().Contains('|') && !string.IsNullOrWhiteSpace(lines[i]))
                {
                    var cells = SplitMarkdownRow(lines[i].Trim());
                    if (cells.Count > 0)
                        tableRows.Add(new AnalystTableRowDto { Cells = cells, BadgeTone = "neutral" });
                    i++;
                }
                if (headers.Count > 0 && tableRows.Count > 0)
                {
                    var innerStack = new StackPanel();
                    BuildTableInto(innerStack, headers, tableRows, aligns);
                    host.Children.Add(new Border
                    {
                        Background = surfaceBrush,
                        BorderBrush = borderBrush,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(12),
                        Child = new ScrollViewer
                        {
                            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                            Content = innerStack
                        }
                    });
                }
                continue;
            }

            // 3. Heading (#, ##, ###)
            if (trimmed.StartsWith("### ") || trimmed.StartsWith("## ") || trimmed.StartsWith("# "))
            {
                FlushTextBuffer();
                int level = trimmed.StartsWith("### ") ? 3 : (trimmed.StartsWith("## ") ? 2 : 1);
                var hText = trimmed[(level + 1)..].Trim().Replace("**", "");
                double hSize = level == 1 ? baseSize + 3 : (level == 2 ? baseSize + 1.5 : baseSize + 0.5);
                host.Children.Add(new TextBlock
                {
                    Text = hText,
                    FontSize = hSize,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = primary,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 4, 0, 0),
                    IsTextSelectionEnabled = true
                });
                i++;
                continue;
            }

            // 4. Horizontal Rule
            if (HorizontalRuleRegex.IsMatch(trimmed))
            {
                FlushTextBuffer();
                host.Children.Add(new Border { Height = 1, Background = borderBrush, Margin = new Thickness(0, 4, 0, 4) });
                i++;
                continue;
            }

            textBuffer.Add(rawLine);
            i++;
        }

        FlushTextBuffer();
    }

    private void BuildTableInto(
        StackPanel target,
        List<string> headers,
        List<AnalystTableRowDto> rows,
        List<HorizontalAlignment>? alignments)
    {
        target.Children.Clear();
        int colCount = Math.Max(headers.Count, rows.Max(r => r.Cells.Count));
        var primary = PrimaryTextBrush();
        var secondary = SecondaryTextBrush();
        var borderBrush = CardBorderBrush();
        var subtleBrush = CardSubtleBrush();

        HorizontalAlignment GetAlign(int c)
        {
            if (alignments is not null && c < alignments.Count)
                return alignments[c];
            return c == colCount - 1 ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        }

        bool useMinWidths = colCount >= 5;

        // Header Row
        var headerGrid = BuildRowGrid(colCount, useMinWidths);
        headerGrid.Padding = new Thickness(12, 9, 12, 9);
        headerGrid.Background = subtleBrush;
        for (int c = 0; c < headers.Count; c++)
        {
            var tb = new TextBlock
            {
                Text = StripInlineMarkdown(headers[c]),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = primary,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = GetAlign(c),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(tb, c);
            headerGrid.Children.Add(tb);
        }
        target.Children.Add(headerGrid);

        // Data Rows
        foreach (var row in rows.Take(25))
        {
            target.Children.Add(new Border
            {
                Height = 1,
                Background = borderBrush
            });

            var rowGrid = BuildRowGrid(colCount, useMinWidths);
            rowGrid.Padding = new Thickness(12, 9, 12, 9);
            for (int c = 0; c < colCount; c++)
            {
                var cell = StripInlineMarkdown(c < row.Cells.Count ? row.Cells[c] : "-");
                bool isBadge = c == colCount - 1 && !string.Equals(row.BadgeTone, "neutral", StringComparison.OrdinalIgnoreCase);

                if (isBadge)
                {
                    var pill = new Border
                    {
                        CornerRadius = new CornerRadius(7),
                        Padding = new Thickness(8, 2, 8, 2),
                        Background = ResolveToneBgBrush(row.BadgeTone),
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Center,
                        Child = new TextBlock
                        {
                            Text = cell,
                            FontSize = 11,
                            FontWeight = FontWeights.SemiBold,
                            Foreground = ResolveToneFgBrush(row.BadgeTone),
                            TextTrimming = TextTrimming.CharacterEllipsis
                        }
                    };
                    Grid.SetColumn(pill, c);
                    rowGrid.Children.Add(pill);
                }
                else
                {
                    var tb = new TextBlock
                    {
                        Text = cell,
                        FontSize = 12.5,
                        FontWeight = c == 0 ? FontWeights.Medium : FontWeights.Normal,
                        Foreground = c == 0 ? primary : secondary,
                        TextWrapping = TextWrapping.Wrap,
                        HorizontalAlignment = GetAlign(c),
                        VerticalAlignment = VerticalAlignment.Center,
                        IsTextSelectionEnabled = true
                    };
                    Grid.SetColumn(tb, c);
                    rowGrid.Children.Add(tb);
                }
            }
            target.Children.Add(rowGrid);
        }
    }

    private static Grid BuildRowGrid(int colCount, bool useMinWidths)
    {
        var g = new Grid { ColumnSpacing = 12 };
        for (int c = 0; c < colCount; c++)
        {
            if (useMinWidths)
            {
                double minW = c == 0 ? 110 : (c == 1 ? 180 : 90);
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto), MinWidth = minW });
            }
            else
            {
                double star = c == 0 ? 1.5 : (c == colCount - 1 ? 0.95 : 1.0);
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(star, GridUnitType.Star) });
            }
        }
        return g;
    }

    private static List<string> SplitMarkdownRow(string line)
    {
        var s = line.Trim();
        if (s.StartsWith('|')) s = s[1..];
        if (s.EndsWith('|')) s = s[..^1];
        return s.Split('|').Select(p => p.Trim()).ToList();
    }

    private static HorizontalAlignment ParseAlignment(string cell)
    {
        var c = cell.Trim();
        if (c.StartsWith(':') && c.EndsWith(':')) return HorizontalAlignment.Center;
        if (c.EndsWith(':')) return HorizontalAlignment.Right;
        return HorizontalAlignment.Left;
    }

    private static string StripInlineMarkdown(string s) =>
        s.Replace("**", "").Replace("`", "").Trim();

    private static void AppendFormattedInlines(
        InlineCollection inlines,
        string text,
        Brush accent,
        Brush primary,
        Brush secondary,
        double baseSize)
    {
        int cursor = 0;
        foreach (Match m in InlineTokenRegex.Matches(text))
        {
            if (m.Index > cursor)
                inlines.Add(new Run { Text = text[cursor..m.Index], Foreground = primary });

            var tok = m.Value;
            if (tok.StartsWith('[') && tok.Contains("](") && tok.EndsWith(')'))
            {
                int mid = tok.IndexOf("](", StringComparison.Ordinal);
                var label = tok[1..mid];
                var url = tok[(mid + 2)..^1];
                if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
                {
                    var link = new Hyperlink { NavigateUri = uri, Foreground = accent };
                    link.Inlines.Add(new Run { Text = label });
                    inlines.Add(link);
                }
                else
                {
                    inlines.Add(new Run { Text = label, Foreground = primary });
                }
            }
            else if (tok.StartsWith("**") && tok.EndsWith("**") && tok.Length > 4)
            {
                inlines.Add(new Run { Text = tok[2..^2], FontWeight = FontWeights.SemiBold, Foreground = primary });
            }
            else if (tok.StartsWith('`') && tok.EndsWith('`') && tok.Length > 2)
            {
                inlines.Add(new Run
                {
                    Text = tok[1..^1],
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = Math.Max(11.5, baseSize - 1),
                    FontWeight = FontWeights.Medium,
                    Foreground = accent
                });
            }
            else if (tok.StartsWith('*') && tok.EndsWith('*') && tok.Length > 2)
            {
                inlines.Add(new Run
                {
                    Text = tok[1..^1],
                    FontStyle = global::Windows.UI.Text.FontStyle.Italic,
                    Foreground = secondary
                });
            }
            else if (Uri.TryCreate(tok, UriKind.Absolute, out var bareUri))
            {
                var link = new Hyperlink { NavigateUri = bareUri, Foreground = accent };
                link.Inlines.Add(new Run { Text = tok });
                inlines.Add(link);
            }
            else
            {
                inlines.Add(new Run { Text = tok, Foreground = primary });
            }

            cursor = m.Index + m.Length;
        }
        if (cursor < text.Length)
            inlines.Add(new Run { Text = text[cursor..], Foreground = primary });
    }

    private void SetBadge(Border badge, TextBlock tb, string text, string tone)
    {
        tb.Text = text;
        tb.Foreground = ResolveToneFgBrush(tone);
        badge.Background = ResolveToneBgBrush(tone);
    }

    private Brush ResolveToneFgBrush(string? tone) => (tone?.Trim().ToLowerInvariant()) switch
    {
        "brand" or "blue" or "info" => AccentBrush(),
        "positive" or "success" or "emerald" or "green" => ResolveNonTransparentBrush("StatusSuccessFgBrush", Color.FromArgb(255, 19, 115, 51), Color.FromArgb(255, 109, 213, 140)),
        "warning" or "amber" or "yellow" => ResolveNonTransparentBrush("StatusWarningFgBrush", Color.FromArgb(255, 154, 84, 0), Color.FromArgb(255, 252, 211, 77)),
        "danger" or "error" or "rose" or "red" => ResolveNonTransparentBrush("StatusDangerFgBrush", Color.FromArgb(255, 197, 34, 31), Color.FromArgb(255, 248, 113, 113)),
        _ => PrimaryTextBrush()
    };

    private Brush ResolveToneBgBrush(string? tone) => (tone?.Trim().ToLowerInvariant()) switch
    {
        "brand" or "blue" or "info" => ResolveNonTransparentBrush("StatusInfoBgBrush", Color.FromArgb(255, 232, 240, 254), Color.FromArgb(255, 30, 58, 95)),
        "positive" or "success" or "emerald" or "green" => ResolveNonTransparentBrush("StatusSuccessBgBrush", Color.FromArgb(255, 230, 244, 234), Color.FromArgb(255, 22, 56, 36)),
        "warning" or "amber" or "yellow" => ResolveNonTransparentBrush("StatusWarningBgBrush", Color.FromArgb(255, 254, 247, 224), Color.FromArgb(255, 59, 46, 18)),
        "danger" or "error" or "rose" or "red" => ResolveNonTransparentBrush("StatusDangerBgBrush", Color.FromArgb(255, 252, 232, 230), Color.FromArgb(255, 63, 29, 29)),
        _ => CardSubtleBrush()
    };

    private void OpenPoButton_Click(object sender, RoutedEventArgs e)
    {
        if (Message?.Card is not null)
            OpenPoCartRequested?.Invoke(this, Message.Card);
    }

    private void OpenOpnameButton_Click(object sender, RoutedEventArgs e) =>
        OpenOpnameRequested?.Invoke(this, EventArgs.Empty);

    private void ExportCsvButton_Click(object sender, RoutedEventArgs e)
    {
        if (Message?.Card is not null)
            ExportCsvRequested?.Invoke(this, Message.Card);
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_copyableText)) return;
        var dp = new DataPackage();
        dp.SetText(_copyableText);
        Clipboard.SetContent(dp);

        CopyText.Text = "Disalin";
        CopyIcon.Glyph = "\uE73E";

        _copyResetTimer?.Stop();
        _copyResetTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1800) };
        _copyResetTimer.Tick += (_, _) =>
        {
            CopyText.Text = "Salin";
            CopyIcon.Glyph = "\uE8C8";
            _copyResetTimer?.Stop();
        };
        _copyResetTimer.Start();
    }
}
