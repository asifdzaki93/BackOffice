using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using BackOffice.Core.Contracts.Services;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Controls;
using BackOffice.Views.Dialogs;

namespace BackOffice.Controls;

public sealed partial class CustomersTabView : UserControl
{
    public CustomersTabViewModel ViewModel { get; } = new();
    private IKasirApiClient? _api;
    private bool _initializing;

    public event Action<string, string?>? OpenSalesRequested;
    public event Action<string>? StatusChanged;
    public event Action<string>? ErrorOccurred;

    public CustomersTabView()
    {
        InitializeComponent();
        ViewModel.StatusChanged += msg => StatusChanged?.Invoke(msg);
        ViewModel.ErrorOccurred += msg => ErrorOccurred?.Invoke(msg);
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        Unloaded += (_, _) => ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CustomersTabViewModel.PvPhotoUrl))
        {
            if (string.IsNullOrWhiteSpace(ViewModel.PvPhotoUrl))
            {
                PvPhotoImage.Source = null;
                PvNoPhotoIcon.Visibility = Visibility.Visible;
            }
            else
            {
                PvPhotoImage.Source = SafeImageHelper.FromUrlOrPath(ViewModel.PvPhotoUrl);
                PvNoPhotoIcon.Visibility = PvPhotoImage.Source is null ? Visibility.Visible : Visibility.Collapsed;
            }
        }
    }

    public async Task LoadAsync(IKasirApiClient apiClient, string? searchQuery = null)
    {
        _api = apiClient;
        _initializing = true;
        try
        {
            await ViewModel.LoadAsync(apiClient, searchQuery);
        }
        finally
        {
            _initializing = false;
        }
    }

    public async Task OpenEditorAsync(CustomerListItemDto? existing = null)
    {
        if (_api is null) return;
        var dlg = new CustomerEditorDialog(_api) { XamlRoot = XamlRoot };
        await dlg.InitializeAsync(existing);
        if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary && dlg.ResultRequest is not null)
            await ViewModel.SaveCustomerAsync(dlg.ResultRequest, dlg.PendingPhotoPath, dlg.RemovePhotoRequested);
    }

    private async void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _api is null) return;
        try
        {
            ViewModel.MemberStatusTag = (MemberStatusCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "all";
            ViewModel.StatusTag = (StatusFilterCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "all";
            if (ReferenceEquals(sender, SortFilterCombo) && SortFilterCombo.SelectedItem is ComboBoxItem si && si.Tag is string tag)
            {
                var parts = tag.Split(':');
                ViewModel.SortBy = parts[0];
                ViewModel.SortDir = parts.Length > 1 ? parts[1] : "asc";
            }
            await ViewModel.RefreshListAsync();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.Filter_Changed failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void SortHeader_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not string col) return;
        try
        {
            ViewModel.ToggleSort(col);
            await ViewModel.RefreshListAsync();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.SortHeader_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void ResetFilter_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _initializing = true;
            ViewModel.ResetFilters();
            MemberStatusCombo.SelectedIndex = 0;
            StatusFilterCombo.SelectedIndex = 0;
            SortFilterCombo.SelectedIndex = 0;
            _initializing = false;
            await ViewModel.RefreshListAsync();
        }
        catch (Exception ex) { _initializing = false; Serilog.Log.Error(ex, "CustomersTabView.ResetFilter_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void KpiAll_Click(object sender, RoutedEventArgs e) 
    {
        try { await SetMemberFilterAsync(0); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "CustomersTabView.KpiAll_Click failed");
            ErrorOccurred?.Invoke(ex.Message);
        }
    }
    private async void KpiPoints_Click(object sender, RoutedEventArgs e) 
    {
        try { await SetMemberFilterAsync(4); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "CustomersTabView.KpiPoints_Click failed");
            ErrorOccurred?.Invoke(ex.Message);
        }
    }
    private async void KpiExpired_Click(object sender, RoutedEventArgs e) 
    {
        try { await SetMemberFilterAsync(3); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "CustomersTabView.KpiExpired_Click failed");
            ErrorOccurred?.Invoke(ex.Message);
        }
    }
    private async void KpiDebt_Click(object sender, RoutedEventArgs e) 
    {
        try { await SetMemberFilterAsync(5); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "CustomersTabView.KpiDebt_Click failed");
            ErrorOccurred?.Invoke(ex.Message);
        }
    }

    private async Task SetMemberFilterAsync(int idx)
    {
        try
        {
            MemberStatusCombo.SelectedIndex = idx;
            ViewModel.MemberStatusTag = (MemberStatusCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "all";
            await ViewModel.RefreshListAsync();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.SetMemberFilterAsync failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void CustomersList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not CustomerListItemDto item) return;
        try { await ViewModel.LoadPreviewAsync(item); }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.CustomersList_ItemClick failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private void RecentTx_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string nt } && ViewModel.PreviewItem is { } p)
            OpenSalesRequested?.Invoke(p.KodePelanggan, nt);
    }

    private void ClosePreview_Click(object sender, RoutedEventArgs e) => ViewModel.IsPreviewOpen = false;
    private void ViewAllSales_Click(object sender, RoutedEventArgs e) { if (ViewModel.PreviewItem is { } p) OpenSalesRequested?.Invoke(p.KodePelanggan, null); }

    private async void CustomersList_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        try { if (ViewModel.PreviewItem is { } p) await OpenEditorAsync(p); }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.CustomersList_DoubleTapped failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void EditPreview_Click(object sender, RoutedEventArgs e)
    {
        try { if (ViewModel.PreviewItem is { } p) await OpenEditorAsync(p); }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.EditPreview_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void PrintCardPreview_Click(object sender, RoutedEventArgs e)
    {
        try { if (ViewModel.PreviewItem is { } p) await ViewModel.PrintMemberCardsAsync([p.KodePelanggan]); }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.PrintCardPreview_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void DeletePreview_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.PreviewItem is not { } p) return;
        try
        {
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus / Nonaktifkan Pelanggan", $"Yakin menghapus atau menonaktifkan {p.NamaPelanggan} ({p.KodePelanggan})?", 1, "Proses")) return;
            await ViewModel.DeletePreviewAsync();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.DeletePreview_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private void RowCheck_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { Tag: CustomerListItemDto c } chk)
            chk.IsChecked = ViewModel.IsSelected(c.KodePelanggan);
    }

    private void RowCheck_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { Tag: CustomerListItemDto c } chk)
            ViewModel.SetItemSelected(c, chk.IsChecked == true);
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.SelectAll(SelectAllChk.IsChecked == true);
        SyncVisibleCheckBoxes();
    }

    private void ClearSelection_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ClearSelection();
        SyncVisibleCheckBoxes();
    }

    private void SyncVisibleCheckBoxes()
    {
        foreach (var item in CustomersList.Items)
            if (CustomersList.ContainerFromItem(item) is ListViewItem lvi && FindCheckBox(lvi) is { Tag: CustomerListItemDto d } cb)
                cb.IsChecked = ViewModel.IsSelected(d.KodePelanggan);
    }

    private static CheckBox? FindCheckBox(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var c = VisualTreeHelper.GetChild(parent, i);
            if (c is CheckBox cb) return cb;
            var f = FindCheckBox(c);
            if (f is not null) return f;
        }
        return null;
    }

    private async void BulkMemberCards_Click(object sender, RoutedEventArgs e)
    {
        try { await ViewModel.PrintMemberCardsAsync(ViewModel.GetSelectedCodes()); }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.BulkMemberCards_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void BulkOptions_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || ViewModel.SelectedCount == 0) return;
        try
        {
            var dlg = new CustomerBulkOptionsDialog(ViewModel.GetSelectedCodes()) { XamlRoot = XamlRoot };
            if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary && dlg.ResultRequest is not null)
            {
                if (await ViewModel.BulkUpdateOptionsAsync(dlg.ResultRequest))
                    SyncVisibleCheckBoxes();
            }
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.BulkOptions_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void BulkActivate_Click(object sender, RoutedEventArgs e)
    {
        try { if (await ViewModel.BulkSetStatusAsync(true)) SyncVisibleCheckBoxes(); }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.BulkActivate_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void BulkDeactivate_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedCount == 0) return;
        try
        {
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Nonaktifkan Pelanggan Massal", $"Yakin menonaktifkan {ViewModel.SelectedCount:N0} pelanggan terpilih?", ViewModel.SelectedCount, "Nonaktifkan")) return;
            if (await ViewModel.BulkSetStatusAsync(false)) SyncVisibleCheckBoxes();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.BulkDeactivate_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void BulkDelete_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedCount == 0) return;
        try
        {
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus / Nonaktifkan Pelanggan Massal", $"Yakin memproses hapus / nonaktifkan {ViewModel.SelectedCount:N0} pelanggan terpilih?\nPelanggan dengan riwayat transaksi akan dinonaktifkan.", ViewModel.SelectedCount, "Proses")) return;
            if (await ViewModel.BulkDeleteAsync()) SyncVisibleCheckBoxes();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.BulkDelete_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private void BulkExport_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || ViewModel.SelectedCount == 0) return;
        var menu = new MenuFlyout();
        var pdf = new MenuFlyoutItem { Text = "Ekspor ke PDF Siap Cetak" };
        pdf.Click += async (_, _) =>
        {
            try { await ViewModel.ExportPdfAsync(); }
            catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.ExportPdf failed"); ErrorOccurred?.Invoke(ex.Message); }
        };
        var csv = new MenuFlyoutItem { Text = "Ekspor ke CSV (Excel)" };
        csv.Click += async (_, _) =>
        {
            try { await ViewModel.ExportCsvAsync(); }
            catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.ExportCsv failed"); ErrorOccurred?.Invoke(ex.Message); }
        };
        menu.Items.Add(pdf);
        menu.Items.Add(csv);
        if (sender is FrameworkElement fe) menu.ShowAt(fe);
    }

    private async void LoyaltyHistory_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.PreviewItem is not { } p) return;
        try
        {
            var d = await ViewModel.GetLoyaltyHistoryAsync(p.KodePelanggan);
            if (d is null) return;
            var idCulture = CultureInfo.GetCultureInfo("id-ID");
            var expText = d.Expired.HasValue ? d.Expired.Value.ToString("dd MMM yyyy", idCulture) : "Tidak dibatasi";
            var panel = new StackPanel { Spacing = 8, MinWidth = 420 };
            panel.Children.Add(new Border
            {
                Padding = new Thickness(10),
                CornerRadius = new CornerRadius(6),
                Background = ThemeBrushHelper.ResolveBrush("CardSubtleBrush", ThemeBrushHelper.GetEffectiveTheme(this)),
                Child = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Text = $"Saldo: {d.SaldoPoin:N0} poin (≈ Rp {d.EstimasiNilaiPoin.ToString("N0", idCulture)})" },
                        new TextBlock { FontSize = 11, Opacity = 0.75, Text = $"Nilai 1 poin = Rp {d.NilaiSatuPoin.ToString("N0", idCulture)} · Expired: {expText}{(d.IsExpired ? " (KADALUARSA)" : "")}" }
                    }
                }
            });

            if (d.Entries.Count == 0)
            {
                panel.Children.Add(new TextBlock { FontSize = 12, Opacity = 0.7, Text = "Belum ada riwayat penukaran poin, voucher, atau hadiah." });
            }
            else
            {
                var list = new StackPanel { Spacing = 4 };
                foreach (var it in d.Entries)
                {
                    var row = new Grid();
                    row.Children.Add(new StackPanel
                    {
                        Margin = new Thickness(0, 0, 100, 0),
                        Children =
                        {
                            new TextBlock { FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Text = $"{it.Jenis} · {it.NoTrans}" },
                            new TextBlock { FontSize = 11, Opacity = 0.75, Text = $"{it.TglText} · {it.Keterangan}", TextTrimming = TextTrimming.CharacterEllipsis }
                        }
                    });
                    row.Children.Add(new TextBlock { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Text = it.NilaiText });
                    list.Children.Add(row);
                }
                panel.Children.Add(new ScrollViewer { MaxHeight = 320, Content = list });
            }

            var dlg = new ContentDialog { XamlRoot = XamlRoot, Title = $"Riwayat Loyalitas — {p.NamaPelanggan}", Content = panel, CloseButtonText = "Tutup" };
            await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg);
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.LoyaltyHistory_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void ExtendExpiredSingle_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.PreviewItem is not { } p) return;
        try { await ExtendExpiredForCodesAsync([p.KodePelanggan], p.NamaPelanggan); }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.ExtendExpiredSingle_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void BulkExtendExpired_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedCount == 0) return;
        try { await ExtendExpiredForCodesAsync(ViewModel.GetSelectedCodes(), $"{ViewModel.SelectedCount:N0} pelanggan"); }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.BulkExtendExpired_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async Task ExtendExpiredForCodesAsync(List<string> codes, string label)
    {
        var monthsBox = new ComboBox { Header = "Tambahan Masa Berlaku", SelectedIndex = 1, HorizontalAlignment = HorizontalAlignment.Stretch };
        monthsBox.Items.Add(new ComboBoxItem { Content = "+6 Bulan", Tag = "6" });
        monthsBox.Items.Add(new ComboBoxItem { Content = "+12 Bulan (1 Tahun)", Tag = "12" });
        monthsBox.Items.Add(new ComboBoxItem { Content = "+24 Bulan (2 Tahun)", Tag = "24" });
        var dlg = new ContentDialog { XamlRoot = XamlRoot, Title = $"Perpanjang Expired — {label}", Content = monthsBox, PrimaryButtonText = "Perpanjang", CloseButtonText = "Batal" };
        if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
        {
            int months = int.TryParse((monthsBox.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var m) ? m : 12;
            if (await ViewModel.ExtendExpiredAsync(codes, months)) SyncVisibleCheckBoxes();
        }
    }

    private async void ResetPointsSingle_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.PreviewItem is not { } p) return;
        try
        {
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Reset Poin Pelanggan", $"Yakin mereset saldo poin {p.NamaPelanggan} ({p.Poin:N0} poin) menjadi 0?", 1, "Reset Poin")) return;
            await ViewModel.ResetPointsAsync([p.KodePelanggan], "Reset manual dari detail pelanggan");
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.ResetPointsSingle_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void BulkResetPoints_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedCount == 0) return;
        try
        {
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Reset Poin Pelanggan Massal", $"Yakin mereset saldo poin menjadi 0 untuk {ViewModel.SelectedCount:N0} pelanggan terpilih?", ViewModel.SelectedCount, "Reset Poin")) return;
            if (await ViewModel.ResetPointsAsync(ViewModel.GetSelectedCodes(), "Reset massal pelanggan")) SyncVisibleCheckBoxes();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "CustomersTabView.BulkResetPoints_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }
}
