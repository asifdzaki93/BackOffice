using System.ComponentModel;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Dialogs;

namespace BackOffice.Views.Dialogs;

public sealed partial class CustomerEditorDialog : ContentDialog
{
    public CustomerEditorDialogViewModel ViewModel { get; }
    public UpsertCustomerRequest? ResultRequest => ViewModel.ResultRequest;
    public string? PendingPhotoPath => ViewModel.PendingPhotoPath;
    public bool RemovePhotoRequested => ViewModel.RemovePhotoRequested;

    public CustomerEditorDialog(IKasirApiClient apiClient)
    {
        ViewModel = new CustomerEditorDialogViewModel(apiClient);
        InitializeComponent();
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        Closed += (_, _) => ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
    }

    public Task InitializeAsync(CustomerListItemDto? existing = null) => ViewModel.InitializeAsync(existing);

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(CustomerEditorDialogViewModel.PhotoSourceUrl)) return;
        UpdatePhotoVisual();
    }

    private void UpdatePhotoVisual()
    {
        if (string.IsNullOrWhiteSpace(ViewModel.PhotoSourceUrl))
        {
            MemberPhotoImage.Source = null;
            NoImageHint.Visibility = Visibility.Visible;
            return;
        }
        MemberPhotoImage.Source = SafeImageHelper.FromUrlOrPath(ViewModel.PhotoSourceUrl);
        NoImageHint.Visibility = MemberPhotoImage.Source is null ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void PickPhoto_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = await Ioc.Default.GetRequiredService<IFilePickerService>()
                .PickOpenFileAsync(".jpg", ".jpeg", ".png");
            if (!string.IsNullOrEmpty(path))
                ViewModel.SetPickedPhoto(path);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "CustomerEditorDialog.PickPhoto_Click failed");
        }
    }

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
