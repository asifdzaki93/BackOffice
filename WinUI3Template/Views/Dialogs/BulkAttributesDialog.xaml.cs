using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUI3Template.Infrastructure.Api.Models;
using WinUI3Template.ViewModels.Pages;

namespace WinUI3Template.Views.Dialogs;

public sealed partial class BulkAttributesDialog : ContentDialog
{
    public BulkItemAttributesRequest? ResultRequest { get; private set; }
    private readonly List<string> _codes;

    public BulkAttributesDialog(
        List<string> codes,
        IEnumerable<FilterOption> divisions,
        IEnumerable<FilterOption> groups,
        IEnumerable<FilterOption> racks,
        IEnumerable<FilterOption> suppliers,
        IEnumerable<FilterOption> units)
    {
        _codes = codes;
        InitializeComponent();

        SubtitleText.Text = $"{codes.Count} barang dipilih · centang hanya atribut yang ingin diubah. Semua perubahan dicatat di USR_LOG.";

        CmbDivisi.ItemsSource = divisions.Where(o => !string.IsNullOrEmpty(o.Kode)).ToList();
        CmbKelompok.ItemsSource = groups.Where(o => !string.IsNullOrEmpty(o.Kode)).ToList();
        CmbRak.ItemsSource = racks.Where(o => !string.IsNullOrEmpty(o.Kode)).ToList();
        CmbPemasok.ItemsSource = suppliers.Where(o => !string.IsNullOrEmpty(o.Kode)).ToList();
        CmbSatuan.ItemsSource = units.Where(o => !string.IsNullOrEmpty(o.Kode)).ToList();

        if (CmbDivisi.Items.Count > 0) CmbDivisi.SelectedIndex = 0;
        if (CmbKelompok.Items.Count > 0) CmbKelompok.SelectedIndex = 0;
        if (CmbRak.Items.Count > 0) CmbRak.SelectedIndex = 0;
        if (CmbPemasok.Items.Count > 0) CmbPemasok.SelectedIndex = 0;
        if (CmbSatuan.Items.Count > 0) CmbSatuan.SelectedIndex = 0;
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var req = new BulkItemAttributesRequest { Codes = _codes };
        bool any = false;

        if (ChkDivisi.IsChecked == true && CmbDivisi.SelectedItem is FilterOption d) { req.Divisi = d.Kode; any = true; }
        if (ChkKelompok.IsChecked == true && CmbKelompok.SelectedItem is FilterOption k) { req.Kelompok = k.Kode; any = true; }
        if (ChkRak.IsChecked == true && CmbRak.SelectedItem is FilterOption r) { req.KodeRak = r.Kode; any = true; }
        if (ChkPemasok.IsChecked == true && CmbPemasok.SelectedItem is FilterOption s) { req.Pemasok = s.Kode; any = true; }
        if (ChkSatuan.IsChecked == true && CmbSatuan.SelectedItem is FilterOption u) { req.Satuan = u.Kode; any = true; }
        if (ChkJenis.IsChecked == true && CmbJenis.SelectedItem is ComboBoxItem j) { req.Jenis = j.Content?.ToString(); any = true; }
        if (ChkKonsinyasi.IsChecked == true) { req.Konsinyasi = ParseFlag(CmbKonsinyasi); any = true; }
        if (ChkCekFisik.IsChecked == true) { req.CekFisik = ParseFlag(CmbCekFisik); any = true; }
        if (ChkPoin.IsChecked == true) { req.StPoin = ParseFlag(CmbPoin); any = true; }
        if (ChkVoucher.IsChecked == true) { req.DptVoucher = ParseFlag(CmbVoucher); any = true; }

        if (!any)
        {
            args.Cancel = true;
            ErrorText.Text = "Centang minimal 1 atribut yang ingin diubah.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        ResultRequest = req;
    }

    private static int ParseFlag(ComboBox combo) =>
        (combo.SelectedItem as ComboBoxItem)?.Tag?.ToString() == "1" ? 1 : 0;
}

