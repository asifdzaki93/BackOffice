using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUI3Template.Infrastructure.Api.Models;

namespace WinUI3Template.Views.Dialogs;

public sealed partial class CustomerBulkOptionsDialog : ContentDialog
{
    private readonly List<string> _codes;
    public CustomerBulkOptionsRequest? ResultRequest { get; private set; }

    public CustomerBulkOptionsDialog(List<string> codes)
    {
        _codes = codes;
        InitializeComponent();
        SubtitleText.Text = $"{codes.Count:N0} pelanggan dipilih. Centang hanya opsi yang ingin diubah — semua tercatat di USR_LOG.";
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var req = new CustomerBulkOptionsRequest { Codes = _codes };
        bool any = false;
        if (ChkLevel.IsChecked == true && CmbLevel.SelectedItem is ComboBoxItem l) { req.Plevel = l.Content?.ToString(); any = true; }
        if (ChkPoin.IsChecked == true && CmbPoin.SelectedItem is ComboBoxItem p) { req.StPoin = p.Tag?.ToString() == "1" ? 1 : 0; any = true; }
        if (ChkDiskon.IsChecked == true && CmbDiskon.SelectedItem is ComboBoxItem d) { req.StDiskon = d.Tag?.ToString() == "1" ? 1 : 0; any = true; }

        if (!any)
        {
            args.Cancel = true;
            ErrorText.Text = "Centang minimal 1 opsi untuk diubah.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
        ResultRequest = req;
    }
}

