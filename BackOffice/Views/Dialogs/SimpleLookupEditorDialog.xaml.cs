using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BackOffice.Views.Dialogs;

/// <summary>
/// Dialog XAML reusable untuk CRUD referensi sederhana di MasterPage (Divisi, Kelompok, Satuan, Gudang, Rak, Bank, Cabang).
/// </summary>
public sealed partial class SimpleLookupEditorDialog : ContentDialog
{
    public string CodeValue => CodeBox.Text?.Trim() ?? string.Empty;
    public string NameValue => NameBox.Text?.Trim() ?? string.Empty;
    public string ExtraValue => ExtraBox.Text?.Trim() ?? string.Empty;

    public SimpleLookupEditorDialog(
        string title,
        string codeLabel,
        string nameLabel,
        string? initialCode = null,
        string? initialName = null,
        bool isEdit = false,
        string? extraLabel = null,
        string? initialExtra = null)
    {
        InitializeComponent();
        Title = title;
        CodeBox.Header = codeLabel;
        CodeBox.Text = initialCode ?? string.Empty;
        CodeBox.IsReadOnly = isEdit;
        NameBox.Header = nameLabel;
        NameBox.Text = initialName ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(extraLabel))
        {
            ExtraBox.Header = extraLabel;
            ExtraBox.Text = initialExtra ?? string.Empty;
            ExtraBox.Visibility = Visibility.Visible;
        }
    }
}

