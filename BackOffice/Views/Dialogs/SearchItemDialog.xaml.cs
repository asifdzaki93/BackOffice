using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.Views.Dialogs;

public sealed partial class SearchItemDialog : ContentDialog
{
    public ScannedItemDto? SelectedItem { get; private set; }

    public SearchItemDialog(
        IKasirApiClient api,
        bool prioritizePurchasePrice = true,
        bool consignmentOnly = false,
        string? supplierCode = null,
        string? supplierName = null)
    {
        InitializeComponent();
        SearchPanel.Initialize(api, prioritizePurchasePrice, consignmentOnly, supplierCode, supplierName);
        if (consignmentOnly)
            Title = "Cari Barang Konsinyasi [F10]";

        SearchPanel.ItemCommitted += OnSearchItemCommitted;

        Opened += async (_, _) =>
        {
            SelectedItem = null;
            RootGrid.Width = Math.Min(1040.0, Math.Max(720.0, (XamlRoot?.Size.Width ?? 1160.0) - 100.0));
            await SearchPanel.ActivateAsync(supplierCode: supplierCode, supplierName: supplierName);
        };

        Closed += (_, _) =>
        {
            SearchPanel.ItemCommitted -= OnSearchItemCommitted;
            SearchPanel.Dispose();
        };
    }

    private void OnSearchItemCommitted(object? sender, ScannedItemDto picked)
    {
        SelectedItem = picked;
        Hide();
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        SelectedItem = SearchPanel.CommitCurrentSelection();
        if (SelectedItem is null)
            args.Cancel = true;
    }
}
