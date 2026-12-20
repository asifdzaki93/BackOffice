using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace WinUI3Template.Helpers;

/// <summary>
/// Mengonversi URL HTTP atau path file lokal menjadi ImageSource secara aman.
/// Menghindari crash XamlBindingHelper.ConvertValue (HRESULT -2147024809) saat
/// properti string? bernilai null atau kosong pada binding x:Bind Image.Source.
/// </summary>
public static class SafeImageHelper
{
    public static ImageSource? FromUrlOrPath(string? urlOrPath)
    {
        if (string.IsNullOrWhiteSpace(urlOrPath))
            return null;

        try
        {
            var trimmed = urlOrPath.Trim();
            if ((trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                 trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) &&
                Uri.TryCreate(trimmed, UriKind.Absolute, out var httpUri))
            {
                return new BitmapImage(httpUri);
            }

            if (File.Exists(trimmed))
                return new BitmapImage(new Uri(Path.GetFullPath(trimmed)));
        }
        catch
        {
            // Abaikan URL / file gambar tidak valid agar UI tetap berjalan stabil
        }

        return null;
    }
}

