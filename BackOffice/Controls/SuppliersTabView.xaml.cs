using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using BackOffice.Core.Contracts.Services;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Controls;
using BackOffice.Views.Dialogs;

namespace BackOffice.Controls;

public sealed partial class SuppliersTabView : UserControl
{
    public SuppliersTabViewModel ViewModel { get; } = new();
    private IKasirApiClient? _api;
    private bool _initializing;

    public event Action<string>? ViewItemsForSupplierRequested;
    public event Action<string, string?>? OpenPurchaseRequested;
    public event Action<string>? StatusChanged;
    public event Action<string>? ErrorOccurred;

    public SuppliersTabView()
    {
        InitializeComponent();
        ViewModel.StatusChanged += msg => StatusChanged?.Invoke(msg);
        ViewModel.ErrorOccurred += msg => ErrorOccurred?.Invoke(msg);
    }

    public async Task LoadAsync(IKasirApiClient apiClient, string? searchQuery = null)
    {
        _api = apiClient;
        _initializing = true;
        try { await ViewModel.LoadAsync(apiClient, searchQuery); }
        finally { _initializing = false; }
    }

    public async Task OpenEditorAsync(SupplierListItemDto? existing = null)
    {
        if (_api is null) return;
        var dlg = new SupplierEditorDialog(_api) { XamlRoot = XamlRoot };
        await dlg.InitializeAsync(existing);
        if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary && dlg.ResultRequest is not null)
            await ViewModel.SaveSupplierAsync(dlg.ResultRequest);
    }

    private async void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _api is null) return;
        try
        {
            ViewModel.StatusTag = (StatusFilterCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "all";
            ViewModel.DebtTag = (DebtFilterCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "all";
            if (ReferenceEquals(sender, SortFilterCombo) && SortFilterCombo.SelectedItem is ComboBoxItem si && si.Tag is string tag)
            {
                var parts = tag.Split(':');
                ViewModel.SortBy = parts[0];
                ViewModel.SortDir = parts.Length > 1 ? parts[1] : "asc";
            }
            await ViewModel.RefreshListAsync();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "SuppliersTabView.Filter_Changed failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void SortHeader_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string col }) return;
        try { ViewModel.ToggleSort(col); await ViewModel.RefreshListAsync(); }
        catch (Exception ex) { Serilog.Log.Error(ex, "SuppliersTabView.SortHeader_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void ResetFilter_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _initializing = true;
            ViewModel.ResetFilters();
            StatusFilterCombo.SelectedIndex = 0;
            DebtFilterCombo.SelectedIndex = 0;
            SortFilterCombo.SelectedIndex = 0;
            _initializing = false;
            await ViewModel.RefreshListAsync();
        }
        catch (Exception ex) { _initializing = false; Serilog.Log.Error(ex, "SuppliersTabView.ResetFilter_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void KpiAll_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _initializing = true;
            DebtFilterCombo.SelectedIndex = 0;
            StatusFilterCombo.SelectedIndex = 0;
            ViewModel.DebtTag = "all";
            ViewModel.StatusTag = "all";
            _initializing = false;
            await ViewModel.RefreshListAsync();
        }
        catch (Exception ex) { _initializing = false; Serilog.Log.Error(ex, "SuppliersTabView.KpiAll_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void KpiDebt_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            DebtFilterCombo.SelectedIndex = 1;
            ViewModel.DebtTag = "debt";
            await ViewModel.RefreshListAsync();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "SuppliersTabView.KpiDebt_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void SuppliersList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not SupplierListItemDto item) return;
        try { await ViewModel.LoadPreviewAsync(item); }
        catch (Exception ex) { Serilog.Log.Error(ex, "SuppliersTabView.SuppliersList_ItemClick failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private void RecentTx_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string nt } && ViewModel.PreviewItem is { } p)
            OpenPurchaseRequested?.Invoke(p.KodePemasok, nt);
    }

    private void ClosePreview_Click(object sender, RoutedEventArgs e) => ViewModel.IsPreviewOpen = false;
    private void ViewSupplierItems_Click(object sender, RoutedEventArgs e) { if (ViewModel.PreviewItem is { } p) ViewItemsForSupplierRequested?.Invoke(p.KodePemasok); }
    private void ViewAllPo_Click(object sender, RoutedEventArgs e) { if (ViewModel.PreviewItem is { } p) OpenPurchaseRequested?.Invoke(p.KodePemasok, null); }

    private async void SuppliersList_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        try { if (ViewModel.PreviewItem is { } p) await OpenEditorAsync(p); }
        catch (Exception ex) { Serilog.Log.Error(ex, "SuppliersTabView.SuppliersList_DoubleTapped failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void EditPreview_Click(object sender, RoutedEventArgs e)
    {
        try { if (ViewModel.PreviewItem is { } p) await OpenEditorAsync(p); }
        catch (Exception ex) { Serilog.Log.Error(ex, "SuppliersTabView.EditPreview_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void DeletePreview_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.PreviewItem is not { } p) return;
        try
        {
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus / Nonaktifkan Pemasok", $"Yakin menghapus atau menonaktifkan {p.NamaPemasok} ({p.KodePemasok})?", 1, "Proses")) return;
            await ViewModel.DeletePreviewAsync();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "SuppliersTabView.DeletePreview_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private void RowCheck_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { Tag: SupplierListItemDto s } chk)
            chk.IsChecked = ViewModel.IsSelected(s.KodePemasok);
    }

    private void RowCheck_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { Tag: SupplierListItemDto s } chk)
            ViewModel.SetItemSelected(s, chk.IsChecked == true);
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
        foreach (var item in SuppliersList.Items)
            if (SuppliersList.ContainerFromItem(item) is ListViewItem lvi && FindCheckBox(lvi) is { Tag: SupplierListItemDto d } cb)
                cb.IsChecked = ViewModel.IsSelected(d.KodePemasok);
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

    private async void BulkActivate_Click(object sender, RoutedEventArgs e)
    {
        try { if (await ViewModel.BulkSetStatusAsync(true)) SyncVisibleCheckBoxes(); }
        catch (Exception ex) { Serilog.Log.Error(ex, "SuppliersTabView.BulkActivate_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void BulkDeactivate_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedCount == 0) return;
        try
        {
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Nonaktifkan Pemasok Massal", $"Yakin menonaktifkan {ViewModel.SelectedCount:N0} pemasok terpilih?", ViewModel.SelectedCount, "Nonaktifkan")) return;
            if (await ViewModel.BulkSetStatusAsync(false)) SyncVisibleCheckBoxes();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "SuppliersTabView.BulkDeactivate_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void BulkDelete_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedCount == 0) return;
        try
        {
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus / Nonaktifkan Pemasok Massal", $"Yakin memproses hapus / nonaktifkan {ViewModel.SelectedCount:N0} pemasok terpilih?\nPemasok dengan riwayat pembelian/barang akan dinonaktifkan.", ViewModel.SelectedCount, "Proses")) return;
            if (await ViewModel.BulkDeleteAsync()) SyncVisibleCheckBoxes();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "SuppliersTabView.BulkDelete_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private void BulkExport_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || ViewModel.SelectedCount == 0) return;
        var menu = new MenuFlyout();
        var pdf = new MenuFlyoutItem { Text = "Ekspor ke PDF Siap Cetak" };
        pdf.Click += async (_, _) =>
        {
            try { await ViewModel.ExportPdfAsync(); }
            catch (Exception ex) { Serilog.Log.Error(ex, "SuppliersTabView.ExportPdf failed"); ErrorOccurred?.Invoke(ex.Message); }
        };
        var csv = new MenuFlyoutItem { Text = "Ekspor ke CSV (Excel)" };
        csv.Click += async (_, _) =>
        {
            try { await ViewModel.ExportCsvAsync(); }
            catch (Exception ex) { Serilog.Log.Error(ex, "SuppliersTabView.ExportCsv failed"); ErrorOccurred?.Invoke(ex.Message); }
        };
        menu.Items.Add(pdf);
        menu.Items.Add(csv);
        if (sender is FrameworkElement fe) menu.ShowAt(fe);
    }
}
