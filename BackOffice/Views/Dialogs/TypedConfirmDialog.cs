using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BackOffice.Views.Dialogs;

/// <summary>
/// Dialog konfirmasi aman ("Type-to-Confirm") untuk aksi massal berisiko tinggi
/// seperti Hapus, Nonaktifkan, atau Ubah Harga banyak barang sekaligus.
/// Tombol aksi baru aktif bila pengguna mengetik angka jumlah barang yang tepat.
/// </summary>
public static class TypedConfirmDialog
{
    public static async Task<bool> ConfirmCountAsync(
        XamlRoot xamlRoot,
        string title,
        string message,
        int expectedCount,
        string confirmButtonText = "Lanjutkan",
        string? warningNote = null)
    {
        var expected = expectedCount.ToString();

        var panel = new StackPanel { Spacing = 10, MinWidth = 380 };
        panel.Children.Add(new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 13
        });

        if (!string.IsNullOrWhiteSpace(warningNote))
        {
            panel.Children.Add(new InfoBar
            {
                IsOpen = true,
                IsClosable = false,
                Severity = InfoBarSeverity.Warning,
                Message = warningNote
            });
        }

        panel.Children.Add(new TextBlock
        {
            Text = $"Ketik {expected} untuk melanjutkan:",
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            FontSize = 12
        });

        var inputBox = new TextBox
        {
            PlaceholderText = expected,
            InputScope = new Microsoft.UI.Xaml.Input.InputScope
            {
                Names = { new Microsoft.UI.Xaml.Input.InputScopeName(Microsoft.UI.Xaml.Input.InputScopeNameValue.Number) }
            }
        };
        panel.Children.Add(inputBox);

        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Title = title,
            Content = panel,
            PrimaryButtonText = confirmButtonText,
            CloseButtonText = "Batal",
            DefaultButton = ContentDialogButton.Close,
            IsPrimaryButtonEnabled = false
        };

        inputBox.TextChanged += (_, _) =>
        {
            dialog.IsPrimaryButtonEnabled = string.Equals(inputBox.Text?.Trim(), expected, StringComparison.Ordinal);
        };

        var result = await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default
            .GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>()
            .ShowDialogAsync(App.MainWindow, dialog, 420);
        return result == ContentDialogResult.Primary;
    }
}

