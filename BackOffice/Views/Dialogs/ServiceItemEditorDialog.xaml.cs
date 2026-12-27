using Microsoft.UI.Xaml.Controls;

namespace BackOffice.Views.Dialogs;

public sealed partial class ServiceItemEditorDialog : ContentDialog
{
    public string CodeValue => CodeBox.Text?.Trim() ?? string.Empty;
    public string NameValue => NameBox.Text?.Trim() ?? string.Empty;
    public decimal FeeValue => double.IsNaN(FeeBox.Value) ? 0m : (decimal)Math.Max(0, FeeBox.Value);

    public ServiceItemEditorDialog(string? initialCode = null, string? initialName = null, decimal initialFee = 0m, bool isEdit = false)
    {
        InitializeComponent();
        Title = isEdit ? "Ubah Jasa" : "Tambah Jasa";
        CodeBox.Text = initialCode ?? string.Empty;
        CodeBox.IsReadOnly = isEdit;
        NameBox.Text = initialName ?? string.Empty;
        FeeBox.Value = (double)Math.Max(0m, initialFee);
    }
}

