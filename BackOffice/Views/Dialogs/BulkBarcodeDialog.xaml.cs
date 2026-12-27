using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Dialogs;

namespace BackOffice.Views.Dialogs;

public sealed partial class BulkBarcodeDialog : ContentDialog
{
    public BulkBarcodeDialogViewModel ViewModel { get; }

    public BulkBarcodeDialog(IKasirApiClient apiClient, IEnumerable<ItemDto> items, string initialTemplate = "pricetag_normal")
    {
        ViewModel = new BulkBarcodeDialogViewModel(apiClient, items, initialTemplate);
        InitializeComponent();

        ModeBar.SelectedItem = ViewModel.ActiveTemplate switch
        {
            "barcode_label" => ModeBarcode,
            "pricetag_compact" => ModePriceTagCompact,
            "pricetag_promo" => ModePriceTagPromo,
            _ => ModePriceTagNormal
        };
    }

    private void ModeBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (sender.SelectedItem?.Tag is string tag)
            ViewModel.SelectTemplate(tag);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Hide();
}
