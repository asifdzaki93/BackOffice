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
    bool CreateNew);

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
    string? JatuhTempo,
    List<ReceiptReviewItemChoice> Items);

public sealed partial class ReceiptScanReviewDialog : ContentDialog
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly ReceiptParseResponseDto _parsed;
    private readonly List<(string Kode, string Label, bool IsCreateNew)> _supplierOptions = [];
    private readonly List<(CheckBox Chk, ComboBox CandCombo, List<(string? Kode, string Label, bool IsNew)> Options, ReceiptParsedItemDto Source)> _rowControls = [];

    public ReceiptScanReviewDialog(ReceiptParseResponseDto parsed)
    {
        _parsed = parsed;
        InitializeComponent();
        Populate();
    }

    private void Populate()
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

        PaymentSummaryText.Text =
            $"Diskon: Rp {_parsed.DiscountTotal.ToString("N0", IdCulture)}  ·  Biaya Lain: Rp {_parsed.BiayaLain.ToString("N0", IdCulture)}  ·  Bayar: Rp {_parsed.Bayar.ToString("N0", IdCulture)}  ·  Total Nota: Rp {_parsed.GrandTotal.ToString("N0", IdCulture)}";

        int cntAuto = 0, cntReview = 0, cntNew = 0;
        ItemsPanel.Children.Clear();
        _rowControls.Clear();

        foreach (var it in _parsed.Items)
        {
            var status = (it.MatchStatus ?? (it.IsNewItem ? "new" : "auto")).ToLowerInvariant();
            if (status == "auto") cntAuto++;
            else if (status == "review") cntReview++;
            else cntNew++;

            var opts = new List<(string? Kode, string Label, bool IsNew)>();
            if (!string.IsNullOrWhiteSpace(it.MatchedKodeBarang))
                opts.Add((it.MatchedKodeBarang, $"[{it.MatchScore}%] {it.MatchedNamaBarang} ({it.MatchedKodeBarang})", false));

            if (it.Candidates is not null)
            {
                foreach (var c in it.Candidates)
                {
                    if (opts.Any(o => string.Equals(o.Kode, c.KodeBarang, StringComparison.OrdinalIgnoreCase))) continue;
                    opts.Add((c.KodeBarang, $"[{c.Score}%] {c.NamaBarang} ({c.KodeBarang})", false));
                }
            }
            opts.Add((null, $"[Buat Produk Baru] {it.RawName}", true));

            var chk = new CheckBox { IsChecked = true, MinWidth = 0, Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var rawTxt = new TextBlock { Text = it.RawName, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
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
                "review" => "Perlu Cek",
                _ => "Baru"
            };
            var badge = new Border
            {
                Background = new SolidColorBrush(badgeColor),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = badgeLabel, FontSize = 10, Foreground = new SolidColorBrush(Colors.White), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }
            };

            var combo = new ComboBox
            {
                ItemsSource = opts.Select(o => o.Label).ToList(),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                FontSize = 11
            };
            combo.SelectedIndex = (status == "new" || string.IsNullOrWhiteSpace(it.MatchedKodeBarang))
                ? opts.FindIndex(o => o.IsNew)
                : 0;

            var qtyTxt = new TextBlock { Text = $"{it.Qty:0.##}", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var priceTxt = new TextBlock { Text = $"Rp {it.UnitPrice.ToString("N0", IdCulture)}", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

            var grid = new Grid { ColumnSpacing = 8, Padding = new Thickness(6, 4, 6, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(78) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.5, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });

            grid.Children.Add(chk);
            Grid.SetColumn(rawTxt, 1); grid.Children.Add(rawTxt);
            Grid.SetColumn(badge, 2); grid.Children.Add(badge);
            Grid.SetColumn(combo, 3); grid.Children.Add(combo);
            Grid.SetColumn(qtyTxt, 4); grid.Children.Add(qtyTxt);
            Grid.SetColumn(priceTxt, 5); grid.Children.Add(priceTxt);

            ItemsPanel.Children.Add(grid);
            _rowControls.Add((chk, combo, opts, it));
        }

        MatchSummaryText.Text = $"Total {_parsed.Items.Count} item: {cntAuto} Cocok Otomatis · {cntReview} Perlu Konfirmasi · {cntNew} Produk Baru";
    }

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
        var items = new List<ReceiptReviewItemChoice>();
        foreach (var (chk, combo, opts, src) in _rowControls)
        {
            if (chk.IsChecked != true) continue;
            var picked = combo.SelectedIndex >= 0 && combo.SelectedIndex < opts.Count ? opts[combo.SelectedIndex] : opts[^1];
            items.Add(new ReceiptReviewItemChoice(true, src, picked.Kode, picked.IsNew));
        }

        return new ReceiptReviewResult(
            createSup,
            existingSup,
            _parsed.SupplierName,
            _parsed.SupplierAddress,
            _parsed.SupplierPhone,
            string.IsNullOrWhiteSpace(InvoiceNoBox.Text) ? null : InvoiceNoBox.Text.Trim(),
            cb,
            _parsed.DiscountTotal,
            _parsed.BiayaLain,
            _parsed.Bayar,
            string.IsNullOrWhiteSpace(DueDateBox.Text) ? null : DueDateBox.Text.Trim(),
            items);
    }
}

