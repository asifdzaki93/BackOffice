using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Dialogs;

namespace BackOffice.Views.Dialogs;

public sealed partial class BulkPricingDialog : ContentDialog
{
    public BulkPricingDialogViewModel ViewModel { get; }
    public BulkOperationResultDto? AppliedResult => ViewModel.AppliedResult;

    public BulkPricingDialog(IKasirApiClient apiClient, List<string> codes)
    {
        ViewModel = new BulkPricingDialogViewModel(apiClient, codes);
        InitializeComponent();
        ViewModel.Applied += OnApplied;
        Closed += (_, _) => ViewModel.Applied -= OnApplied;
    }

    private void OnApplied() => Hide();
    private void Close_Click(object sender, RoutedEventArgs e) => Hide();
}
