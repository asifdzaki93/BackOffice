using System.Globalization;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.Views.Dialogs;

public sealed record ReceiptReviewItemChoice(
    bool Include,
    ReceiptParsedItemDto Source,
    string? SelectedKodeBarang,
    bool CreateNew,
    decimal Qty,
    decimal UnitPrice,
    decimal DiscountRp,
    string? KodeDivisi,
    string? KodeKelompok,
    bool CreateGroup,
    string? NewGroupName);

public sealed record ReceiptReviewResult(
    bool CreateNewSupplier,
    string? ExistingKodePemasok,
    string? SupplierName,
    string? SupplierAddress,
    string? SupplierPhone,
    string? InvoiceNumber,
    string CaraBayar,
    decimal DiscountTotal,
    decimal BiayaLain,
    decimal Bayar,
    decimal GrandTotal,
    string? JatuhTempo,
    List<ReceiptReviewItemChoice> Items);

public sealed partial class ReceiptScanReviewDialog : ContentDialog
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly ReceiptParseResponseDto _parsed;
    private readonly List<ReceiptDivisionOptionDto> _divisions;
    private readonly List<ReceiptGroupOptionDto> _groups;
    private readonly List<(string Kode, string Label, bool IsCreateNew)> _supplierOptions = [];
    private readonly List<RowControlHolder> _rowControls = [];
    private bool _isInitializing;

    private sealed class GroupOptionEntry
    {
        public string? KodeKelompok { get; init; }
        public string? KodeDivisi { get; init; }
        public string Label { get; init; } = string.Empty;
        public bool IsCreateGroup { get; init; }
        public string? NewGroupName { get; init; }
        public bool IsCustomInput { get; init; }
    }

    private sealed class RowControlHolder
    {
        public required CheckBox IncludeChk { get; init; }
        public required ComboBox MatchCombo { get; init; }
        public required List<(string? Kode, string Label, bool IsNew)> MatchOptions { get; init; }
        public required StackPanel GroupContainer { get; init; }
        public required ComboBox GroupCombo { get; init; }
        public required List<GroupOptionEntry> GroupOptions { get; init; }
        public required StackPanel CustomGroupPanel { get; init; }
        public required TextBox CustomGroupNameBox { get; init; }
        public required ComboBox CustomDivisionCombo { get; init; }
        public required NumberBox QtyBox { get; init; }
        public required NumberBox PriceBox { get; init; }
        public required NumberBox DiscBox { get; init; }
        public required TextBlock SubtotalText { get; init; }
        public required ReceiptParsedItemDto Source { get; init; }
    }

    public ReceiptScanReviewDialog(ReceiptParseResponseDto parsed)
    {
        _parsed = parsed;
        _divisions = parsed.AvailableDivisions ?? [];
        _groups = parsed.AvailableGroups ?? [];
        InitializeComponent();
        Populate();
    }

    private void Populate()
    {
        _isInitializing = true;
        try
        {
            // Supplier options
            if (!string.IsNullOrWhiteSpace(_parsed.MatchedKodePemasok))
                _supplierOptions.Add((_parsed.MatchedKodePemasok, $"[Cocok {_parsed.SupplierMatchScore}%] {_parsed.MatchedNamaPemasok ?? _parsed.MatchedKodePemasok}", false));

            if (_parsed.SupplierCandidates is not null)
            {
                foreach (var c in _parsed.SupplierCandidates)
                {
                    if (_supplierOptions.Any(o => string.Equals(o.Kode, c.KodePemasok, StringComparison.OrdinalIgnoreCase))) continue;
                    _supplierOptions.Add((c.KodePemasok, $"[{c.Score}%] {c.NamaPemasok} ({c.KodePemasok})", false));
                }
            }

            if (!string.IsNullOrWhiteSpace(_parsed.SupplierName))
                _supplierOptions.Add(("", $"[Buat Pemasok Baru] {_parsed.SupplierName}", true));

            SupplierCombo.ItemsSource = _supplierOptions.Select(o => o.Label).ToList();
            if (_supplierOptions.Count > 0)
            {
                var defaultIdx = _parsed.IsNewSupplier ? _supplierOptions.FindIndex(o => o.IsCreateNew) : 0;
                SupplierCombo.SelectedIndex = Math.Max(0, defaultIdx);
            }

            InvoiceNoBox.Text = _parsed.InvoiceNumber ?? string.Empty;
            DueDateBox.Text = _parsed.JatuhTempo ?? string.Empty;

            var cb = (_parsed.CaraBayar ?? "Tunai").Trim();
            PaymentCombo.SelectedIndex = cb.Equals("Kredit", StringComparison.OrdinalIgnoreCase) ? 1
                : cb.Equals("Transfer", StringComparison.OrdinalIgnoreCase) ? 2 : 0;

            DiscountTotalBox.Value = (double)_parsed.DiscountTotal;
            BiayaLainBox.Value = (double)_parsed.BiayaLain;
            BayarBox.Value = (double)_parsed.Bayar;

            int cntAuto = 0, cntReview = 0, cntNew = 0;
            ItemsPanel.Children.Clear();
            _rowControls.Clear();

            foreach (var it in _parsed.Items)
            {
                var status = (it.MatchStatus ?? (it.IsNewItem ? "new" : "auto")).ToLowerInvariant();
                if (status == "auto") cntAuto++;
                else if (status == "review") cntReview++;
                else cntNew++;

                var matchOpts = new List<(string? Kode, string Label, bool IsNew)>();
                if (!string.IsNullOrWhiteSpace(it.MatchedKodeBarang))
                    matchOpts.Add((it.MatchedKodeBarang, $"[{it.MatchScore}%] {it.MatchedNamaBarang} ({it.MatchedKodeBarang})", false));

                if (it.Candidates is not null)
                {
                    foreach (var c in it.Candidates)
                    {
                        if (matchOpts.Any(o => string.Equals(o.Kode, c.KodeBarang, StringComparison.OrdinalIgnoreCase))) continue;
                        matchOpts.Add((c.KodeBarang, $"[{c.Score}%] {c.NamaBarang} ({c.KodeBarang})", false));
                    }
                }
                matchOpts.Add((null, $"[Buat Produk Baru] {it.RawName}", true));

                var chk = new CheckBox
                {
                    IsChecked = true,
                    MinWidth = 0,
                    Padding = new Thickness(0),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                chk.Checked += (_, _) => RecalculateTotals();
                chk.Unchecked += (_, _) => RecalculateTotals();

                var rawTxt = new TextBlock
                {
                    Text = it.RawName,
                    FontSize = 12,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    MaxLines = 2,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                ToolTipService.SetToolTip(rawTxt, it.RawName);

                var badgeColor = status switch
                {
                    "auto" => ColorHelper.FromArgb(255, 46, 125, 50),
                    "review" => ColorHelper.FromArgb(255, 237, 108, 2),
                    _ => ColorHelper.FromArgb(255, 2, 136, 209)
                };
                var badgeLabel = status switch
                {
                    "auto" => "Cocok",
                    "review" => "Cek",
                    _ => "Baru"
                };
                var badge = new Border
                {
                    Background = new SolidColorBrush(badgeColor),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 2, 6, 2),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = badgeLabel,
                        FontSize = 10,
                        Foreground = new SolidColorBrush(Colors.White),
                        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
                    }
                };

                var matchCombo = new ComboBox
                {
                    ItemsSource = matchOpts.Select(o => o.Label).ToList(),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    FontSize = 11
                };
                matchCombo.SelectedIndex = (status == "new" || string.IsNullOrWhiteSpace(it.MatchedKodeBarang))
                    ? matchOpts.FindIndex(o => o.IsNew)
                    : 0;

                // Group options for new products
                var groupOpts = new List<GroupOptionEntry>();
                foreach (var g in _groups)
                {
                    groupOpts.Add(new GroupOptionEntry
                    {
                        KodeKelompok = g.KodeKelompok,
                        KodeDivisi = g.KodeDivisi,
                        Label = g.NamaKelompok,
                        IsCreateGroup = false
                    });
                }

                var suggestedName = string.IsNullOrWhiteSpace(it.SuggestedGroupName) ? null : it.SuggestedGroupName.Trim();
                if (suggestedName is not null && !groupOpts.Any(g => string.Equals(g.Label, suggestedName, StringComparison.OrdinalIgnoreCase)))
                {
                    groupOpts.Insert(0, new GroupOptionEntry
                    {
                        KodeDivisi = it.MatchedKodeDivisi ?? _divisions.FirstOrDefault()?.KodeDivisi ?? "01",
                        Label = $"[+ Buat Baru] {suggestedName}",
                        IsCreateGroup = true,
                        NewGroupName = suggestedName,
                        IsCustomInput = false
                    });
                }

                groupOpts.Add(new GroupOptionEntry
                {
                    KodeDivisi = it.MatchedKodeDivisi ?? _divisions.FirstOrDefault()?.KodeDivisi ?? "01",
                    Label = "[+ Kelompok Baru Lain...]",
                    IsCreateGroup = true,
                    IsCustomInput = true
                });

                var groupCombo = new ComboBox
                {
                    ItemsSource = groupOpts.Select(o => o.Label).ToList(),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    FontSize = 11
                };

                int defaultGrpIdx = 0;
                if (!it.IsNewGroup && !string.IsNullOrWhiteSpace(it.MatchedKodeKelompok))
                {
                    var found = groupOpts.FindIndex(g => !g.IsCreateGroup && string.Equals(g.KodeKelompok, it.MatchedKodeKelompok, StringComparison.OrdinalIgnoreCase));
                    if (found >= 0) defaultGrpIdx = found;
                }
                else if (suggestedName is not null)
                {
                    var foundSug = groupOpts.FindIndex(g => g.IsCreateGroup && !g.IsCustomInput && string.Equals(g.NewGroupName, suggestedName, StringComparison.OrdinalIgnoreCase));
                    if (foundSug >= 0) defaultGrpIdx = foundSug;
                }
                if (groupOpts.Count > 0) groupCombo.SelectedIndex = defaultGrpIdx;

                var customGrpNameBox = new TextBox
                {
                    PlaceholderText = "Nama kelompok baru...",
                    FontSize = 11,
                    Text = suggestedName ?? string.Empty
                };
                var customDivCombo = new ComboBox
                {
                    ItemsSource = _divisions.Select(d => d.NamaDivisi).ToList(),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    FontSize = 11,
                    PlaceholderText = "Divisi"
                };
                if (_divisions.Count > 0)
                {
                    var divIdx = _divisions.FindIndex(d => string.Equals(d.KodeDivisi, it.MatchedKodeDivisi, StringComparison.OrdinalIgnoreCase));
                    customDivCombo.SelectedIndex = Math.Max(0, divIdx);
                }

                var customGrpPanel = new StackPanel
                {
                    Spacing = 4,
                    Visibility = Visibility.Collapsed,
                    Children = { customGrpNameBox, customDivCombo }
                };

                var groupContainer = new StackPanel
                {
                    Spacing = 4,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children = { groupCombo, customGrpPanel }
                };

                var qtyBox = new NumberBox
                {
                    Value = (double)(it.Qty > 0 ? it.Qty : 1m),
                    Minimum = 0.01,
                    SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden,
                    FontSize = 11.5,
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                var priceBox = new NumberBox
                {
                    Value = (double)Math.Max(0m, it.UnitPrice),
                    Minimum = 0,
                    SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden,
                    FontSize = 11.5,
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                var discBox = new NumberBox
                {
                    Value = (double)Math.Max(0m, it.DiscountRp),
                    Minimum = 0,
                    SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden,
                    FontSize = 11.5,
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                var subTxt = new TextBlock
                {
                    FontSize = 12,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var holder = new RowControlHolder
                {
                    IncludeChk = chk,
                    MatchCombo = matchCombo,
                    MatchOptions = matchOpts,
                    GroupContainer = groupContainer,
                    GroupCombo = groupCombo,
                    GroupOptions = groupOpts,
                    CustomGroupPanel = customGrpPanel,
                    CustomGroupNameBox = customGrpNameBox,
                    CustomDivisionCombo = customDivCombo,
                    QtyBox = qtyBox,
                    PriceBox = priceBox,
                    DiscBox = discBox,
                    SubtotalText = subTxt,
                    Source = it
                };

                void SyncGroupVisibility()
                {
                    bool isNewProduct = holder.MatchCombo.SelectedIndex >= 0
                                        && holder.MatchCombo.SelectedIndex < holder.MatchOptions.Count
                                        && holder.MatchOptions[holder.MatchCombo.SelectedIndex].IsNew;
                    holder.GroupContainer.Opacity = isNewProduct ? 1.0 : 0.4;
                    holder.GroupCombo.IsEnabled = isNewProduct;
                    bool showCustom = isNewProduct
                                      && holder.GroupCombo.SelectedIndex >= 0
                                      && holder.GroupCombo.SelectedIndex < holder.GroupOptions.Count
                                      && holder.GroupOptions[holder.GroupCombo.SelectedIndex].IsCustomInput;
                    holder.CustomGroupPanel.Visibility = showCustom ? Visibility.Visible : Visibility.Collapsed;
                }

                matchCombo.SelectionChanged += (_, _) => SyncGroupVisibility();
                groupCombo.SelectionChanged += (_, _) => SyncGroupVisibility();
                qtyBox.ValueChanged += (_, _) => RecalculateTotals();
                priceBox.ValueChanged += (_, _) => RecalculateTotals();
                discBox.ValueChanged += (_, _) => RecalculateTotals();

                SyncGroupVisibility();

                var grid = new Grid { ColumnSpacing = 8, Padding = new Thickness(6, 4, 6, 4) };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(62) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });

                grid.Children.Add(chk);
                Grid.SetColumn(rawTxt, 1); grid.Children.Add(rawTxt);
                Grid.SetColumn(badge, 2); grid.Children.Add(badge);
                Grid.SetColumn(matchCombo, 3); grid.Children.Add(matchCombo);
                Grid.SetColumn(groupContainer, 4); grid.Children.Add(groupContainer);
                Grid.SetColumn(qtyBox, 5); grid.Children.Add(qtyBox);
                Grid.SetColumn(priceBox, 6); grid.Children.Add(priceBox);
                Grid.SetColumn(discBox, 7); grid.Children.Add(discBox);
                Grid.SetColumn(subTxt, 8); grid.Children.Add(subTxt);

                var rowBorder = new Border
                {
                    BorderBrush = new SolidColorBrush(ColorHelper.FromArgb(24, 15, 23, 42)),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Padding = new Thickness(0, 0, 0, 4),
                    Child = grid
                };
                ItemsPanel.Children.Add(rowBorder);
                _rowControls.Add(holder);
            }

            MatchSummaryText.Text = $"Total {_parsed.Items.Count} item: {cntAuto} Cocok Otomatis · {cntReview} Perlu Cek · {cntNew} Produk Baru";
        }
        finally
        {
            _isInitializing = false;
        }
        RecalculateTotals();
    }

    private void TotalsBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (!_isInitializing) RecalculateTotals();
    }

    private void RecalculateTotals()
    {
        decimal itemsTotal = 0m;
        foreach (var h in _rowControls)
        {
            decimal qty = SafeDec(h.QtyBox.Value, 1m);
            decimal price = SafeDec(h.PriceBox.Value, 0m);
            decimal disc = SafeDec(h.DiscBox.Value, 0m);
            decimal sub = Math.Max(0m, qty * price - disc);
            h.SubtotalText.Text = $"Rp {sub.ToString("N0", IdCulture)}";
            if (h.IncludeChk.IsChecked == true)
                itemsTotal += sub;
        }

        decimal potFaktur = SafeDec(DiscountTotalBox.Value, 0m);
        decimal biayaLain = SafeDec(BiayaLainBox.Value, 0m);
        decimal grandTotal = Math.Max(0m, itemsTotal - potFaktur + biayaLain);

        SubtotalSummaryText.Text = $"Subtotal Item: Rp {itemsTotal.ToString("N0", IdCulture)} · Potongan: -Rp {potFaktur.ToString("N0", IdCulture)} · Biaya Lain: +Rp {biayaLain.ToString("N0", IdCulture)}";
        GrandTotalSummaryText.Text = $"Grand Total: Rp {grandTotal.ToString("N0", IdCulture)}";
    }

    private static decimal SafeDec(double val, decimal fallback) =>
        double.IsNaN(val) || double.IsInfinity(val) ? fallback : Math.Max(0m, (decimal)val);

    public ReceiptReviewResult BuildResult()
    {
        bool createSup = false;
        string? existingSup = null;
        if (SupplierCombo.SelectedIndex >= 0 && SupplierCombo.SelectedIndex < _supplierOptions.Count)
        {
            var picked = _supplierOptions[SupplierCombo.SelectedIndex];
            createSup = picked.IsCreateNew;
            existingSup = picked.IsCreateNew ? null : picked.Kode;
        }

        var cb = (PaymentCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Tunai";
        decimal itemsTotal = 0m;
        var items = new List<ReceiptReviewItemChoice>();

        foreach (var h in _rowControls)
        {
            if (h.IncludeChk.IsChecked != true) continue;
            var pickedMatch = h.MatchCombo.SelectedIndex >= 0 && h.MatchCombo.SelectedIndex < h.MatchOptions.Count
                ? h.MatchOptions[h.MatchCombo.SelectedIndex]
                : h.MatchOptions[^1];

            decimal qty = Math.Max(0.01m, SafeDec(h.QtyBox.Value, 1m));
            decimal price = SafeDec(h.PriceBox.Value, 0m);
            decimal disc = SafeDec(h.DiscBox.Value, 0m);
            itemsTotal += Math.Max(0m, qty * price - disc);

            string? divKode = h.Source.MatchedKodeDivisi;
            string? kelKode = h.Source.MatchedKodeKelompok;
            bool createGrp = false;
            string? newGrpName = null;

            if (pickedMatch.IsNew && h.GroupCombo.SelectedIndex >= 0 && h.GroupCombo.SelectedIndex < h.GroupOptions.Count)
            {
                var g = h.GroupOptions[h.GroupCombo.SelectedIndex];
                if (g.IsCustomInput)
                {
                    var typed = h.CustomGroupNameBox.Text?.Trim();
                    if (!string.IsNullOrWhiteSpace(typed))
                    {
                        createGrp = true;
                        newGrpName = typed;
                    }
                    if (h.CustomDivisionCombo.SelectedIndex >= 0 && h.CustomDivisionCombo.SelectedIndex < _divisions.Count)
                        divKode = _divisions[h.CustomDivisionCombo.SelectedIndex].KodeDivisi;
                    kelKode = null;
                }
                else if (g.IsCreateGroup)
                {
                    createGrp = true;
                    newGrpName = g.NewGroupName;
                    divKode = g.KodeDivisi ?? divKode;
                    kelKode = null;
                }
                else
                {
                    createGrp = false;
                    kelKode = g.KodeKelompok;
                    divKode = string.IsNullOrWhiteSpace(g.KodeDivisi) ? divKode : g.KodeDivisi;
                }
            }

            items.Add(new ReceiptReviewItemChoice(
                Include: true,
                Source: h.Source,
                SelectedKodeBarang: pickedMatch.Kode,
                CreateNew: pickedMatch.IsNew,
                Qty: qty,
                UnitPrice: price,
                DiscountRp: disc,
                KodeDivisi: divKode,
                KodeKelompok: kelKode,
                CreateGroup: createGrp,
                NewGroupName: newGrpName));
        }

        decimal potFaktur = SafeDec(DiscountTotalBox.Value, 0m);
        decimal biayaLain = SafeDec(BiayaLainBox.Value, 0m);
        decimal bayar = SafeDec(BayarBox.Value, 0m);
        decimal grandTotal = Math.Max(0m, itemsTotal - potFaktur + biayaLain);

        return new ReceiptReviewResult(
            CreateNewSupplier: createSup,
            ExistingKodePemasok: existingSup,
            SupplierName: _parsed.SupplierName,
            SupplierAddress: _parsed.SupplierAddress,
            SupplierPhone: _parsed.SupplierPhone,
            InvoiceNumber: string.IsNullOrWhiteSpace(InvoiceNoBox.Text) ? null : InvoiceNoBox.Text.Trim(),
            CaraBayar: cb,
            DiscountTotal: potFaktur,
            BiayaLain: biayaLain,
            Bayar: bayar,
            GrandTotal: grandTotal,
            JatuhTempo: string.IsNullOrWhiteSpace(DueDateBox.Text) ? null : DueDateBox.Text.Trim(),
            Items: items);
    }
}
