using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Dialogs;

namespace BackOffice.Views.Dialogs;

public sealed partial class SupplierEditorDialog : ContentDialog
{
    public SupplierEditorDialogViewModel ViewModel { get; }
    public UpsertSupplierRequest? ResultRequest => ViewModel.ResultRequest;

    public SupplierEditorDialog(IKasirApiClient apiClient)
    {
        ViewModel = new SupplierEditorDialogViewModel(apiClient);
        InitializeComponent();
    }

    public Task InitializeAsync(SupplierListItemDto? existing = null) => ViewModel.InitializeAsync(existing);

    private void SaveAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (ViewModel.TryBuildRequest(out _))
            Hide();
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (!ViewModel.TryBuildRequest(out _))
            args.Cancel = true;
    }
}
