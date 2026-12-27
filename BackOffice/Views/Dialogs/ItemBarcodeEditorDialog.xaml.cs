using Microsoft.UI.Xaml.Controls;

namespace BackOffice.Views.Dialogs;

public sealed partial class ItemBarcodeEditorDialog : ContentDialog
{
    public int Copies => Math.Clamp((int)Math.Round(double.IsNaN(CopiesBox.Value) ? 1 : CopiesBox.Value), 1, 500);

    public ItemBarcodeEditorDialog(string name, string plu, string barcode, string priceText)
    {
        InitializeComponent();
        ItemNameText.Text = name;
        PluText.Text = $"PLU: {plu}";
        BarcodeText.Text = $"EAN / Barcode: {barcode}";
        PriceText.Text = priceText;
    }
}

