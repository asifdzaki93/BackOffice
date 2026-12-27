using Microsoft.UI.Xaml.Controls;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.Views.Dialogs;

public sealed partial class ItemPromoEditorDialog : ContentDialog
{
    private readonly string _kodeBarang;

    public ItemPromoEditorDialog(string kodeBarang, IEnumerable<string> existingPromoLines)
    {
        _kodeBarang = kodeBarang;
        InitializeComponent();
        Title = $"Promo Barang — {kodeBarang}";
        StartDatePicker.Date = DateTimeOffset.Now;
        EndDatePicker.Date = DateTimeOffset.Now.AddDays(30);

        var lines = existingPromoLines.ToList();
        if (lines.Count == 0)
        {
            ActivePromosPanel.Children.Add(new TextBlock { FontSize = 12, Opacity = 0.7, Text = "Belum ada promo qty aktif untuk barang ini." });
        }
        else
        {
            foreach (var line in lines)
                ActivePromosPanel.Children.Add(new TextBlock { FontSize = 12, Text = line, TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap });
        }
    }

    public PromoQtyRequest BuildRequest()
    {
        var jns = (JenisCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Persentase";
        var op = (OperatorCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? ">=";
        var val = double.IsNaN(ValueBox.Value) ? 0m : (decimal)ValueBox.Value;
        return new PromoQtyRequest
        {
            KodeBarang = _kodeBarang,
            Operator = op,
            Jumlah = double.IsNaN(QtyBox.Value) ? 1m : (decimal)QtyBox.Value,
            JenisDiskon = jns,
            PotonganPersen = jns == "Persentase" ? val.ToString("0.##") : "0",
            PotonganRp = jns == "Rupiah" ? val : 0m,
            HargaSatuan = jns == "Harga Satuan" ? val : 0m,
            DariTgl = StartDatePicker.Date.Date,
            SampaiTgl = EndDatePicker.Date.Date
        };
    }
}

