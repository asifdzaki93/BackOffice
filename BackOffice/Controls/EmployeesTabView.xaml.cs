using System.ComponentModel;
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

public sealed partial class EmployeesTabView : UserControl
{
    public EmployeesTabViewModel ViewModel { get; } = new();
    private IKasirApiClient? _api;
    private bool _initializing;

    public event Action<string>? OpenSalesForCashierRequested;
    public event Action<string>? StatusChanged;
    public event Action<string>? ErrorOccurred;

    public EmployeesTabView()
    {
        InitializeComponent();
        ViewModel.StatusChanged += msg => StatusChanged?.Invoke(msg);
        ViewModel.ErrorOccurred += msg => ErrorOccurred?.Invoke(msg);
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        Unloaded += (_, _) => ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(EmployeesTabViewModel.PvPhotoUrl)) return;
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

    public async Task LoadAsync(IKasirApiClient apiClient, string? searchQuery = null)
    {
        _api = apiClient;
        _initializing = true;
        try { await ViewModel.LoadAsync(apiClient, searchQuery); }
        finally { _initializing = false; }
    }

    public async Task OpenEditorAsync(EmployeeListItemDto? existing = null)
    {
        if (_api is null) return;
        var dlg = new EmployeeEditorDialog(_api) { XamlRoot = XamlRoot };
        await dlg.InitializeAsync(existing);
        if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary && dlg.ResultRequest is not null)
            await ViewModel.SaveEmployeeAsync(dlg.ResultRequest, dlg.PendingPhotoPath, dlg.RemovePhotoRequested);
    }

    private async void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _api is null) return;
        try
        {
            ViewModel.StatusTag = (StatusFilterCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "all";
            if (ReferenceEquals(sender, SortFilterCombo) && SortFilterCombo.SelectedItem is ComboBoxItem si && si.Tag is string tag)
            {
                var parts = tag.Split(':');
                ViewModel.SortBy = parts[0];
                ViewModel.SortDir = parts.Length > 1 ? parts[1] : "asc";
            }
            await ViewModel.RefreshListAsync();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "EmployeesTabView.Filter_Changed failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void SortHeader_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string col }) return;
        try { ViewModel.ToggleSort(col); await ViewModel.RefreshListAsync(); }
        catch (Exception ex) { Serilog.Log.Error(ex, "EmployeesTabView.SortHeader_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void ResetFilter_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _initializing = true;
            ViewModel.ResetFilters();
            StatusFilterCombo.SelectedIndex = 0;
            SortFilterCombo.SelectedIndex = 0;
            _initializing = false;
            await ViewModel.RefreshListAsync();
        }
        catch (Exception ex) { _initializing = false; Serilog.Log.Error(ex, "EmployeesTabView.ResetFilter_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void EmployeesList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not EmployeeListItemDto p) return;
        try { await ViewModel.LoadPreviewAsync(p); }
        catch (Exception ex) { Serilog.Log.Error(ex, "EmployeesTabView.EmployeesList_ItemClick failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void AdjustPoints_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.PreviewItem is not { } p) return;
        try
        {
            var jmlBox = new NumberBox { Header = "Jumlah Poin (+ tambah / - kurang)", Value = 1 };
            var urBox = new TextBox { Header = "Keterangan / Uraian", PlaceholderText = "Misal: Bonus target bulanan" };
            var dlg = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"Input Poin Jual — {p.NamaKaryawan}",
                Content = new StackPanel { Spacing = 8, Children = { jmlBox, urBox } },
                PrimaryButtonText = "Simpan",
                CloseButtonText = "Batal"
            };
            if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
                await ViewModel.AdjustPointsAsync(double.IsNaN(jmlBox.Value) ? 0m : (decimal)jmlBox.Value, urBox.Text);
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "EmployeesTabView.AdjustPoints_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void ResetPointsSingle_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.PreviewItem is not { } p) return;
        try
        {
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Reset Poin Jual Karyawan", $"Yakin mereset saldo poin jual {p.NamaKaryawan} ({p.KodeKaryawan}) menjadi 0?", 1, "Reset Poin")) return;
            await ViewModel.ResetPointsAsync([p.KodeKaryawan], "Reset manual dari detail karyawan");
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "EmployeesTabView.ResetPointsSingle_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private void ClosePreview_Click(object sender, RoutedEventArgs e) => ViewModel.IsPreviewOpen = false;
    private void ViewCashierSales_Click(object sender, RoutedEventArgs e) { if (ViewModel.PreviewItem is { } p) OpenSalesForCashierRequested?.Invoke(p.KodeKaryawan); }

    private async void EmployeesList_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        try { if (ViewModel.PreviewItem is { } p) await OpenEditorAsync(p); }
        catch (Exception ex) { Serilog.Log.Error(ex, "EmployeesTabView.EmployeesList_DoubleTapped failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void EditPreview_Click(object sender, RoutedEventArgs e)
    {
        try { if (ViewModel.PreviewItem is { } p) await OpenEditorAsync(p); }
        catch (Exception ex) { Serilog.Log.Error(ex, "EmployeesTabView.EditPreview_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void DeletePreview_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.PreviewItem is not { } p) return;
        try
        {
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus / Nonaktifkan Karyawan", $"Yakin menghapus atau menonaktifkan {p.NamaKaryawan} ({p.KodeKaryawan})?", 1, "Proses")) return;
            await ViewModel.DeletePreviewAsync();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "EmployeesTabView.DeletePreview_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private void RowCheck_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { Tag: EmployeeListItemDto d } chk)
            chk.IsChecked = ViewModel.IsSelected(d.KodeKaryawan);
    }

    private void RowCheck_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { Tag: EmployeeListItemDto d } chk)
            ViewModel.SetItemSelected(d, chk.IsChecked == true);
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
        foreach (var item in EmployeesList.Items)
            if (EmployeesList.ContainerFromItem(item) is ListViewItem lvi && FindCheckBox(lvi) is { Tag: EmployeeListItemDto d } cb)
                cb.IsChecked = ViewModel.IsSelected(d.KodeKaryawan);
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

    private async void BulkCommission_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedCount == 0) return;
        try
        {
            var jnsCombo = new ComboBox { Header = "Jenis Komisi", SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
            jnsCombo.Items.Add("Per Faktur Jual");
            jnsCombo.Items.Add("Per Item Barang");
            var komBox = new NumberBox { Header = "Persentase Komisi (%)", Minimum = 0, Maximum = 100, Value = 0 };
            var dlg = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"Ubah Skema Komisi Massal ({ViewModel.SelectedCount:N0} karyawan)",
                Content = new StackPanel { Spacing = 8, Children = { jnsCombo, komBox } },
                PrimaryButtonText = "Terapkan",
                CloseButtonText = "Batal"
            };
            if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
                if (await ViewModel.BulkUpdateCommissionAsync(jnsCombo.SelectedItem?.ToString() ?? "Per Faktur Jual", double.IsNaN(komBox.Value) ? 0m : (decimal)komBox.Value))
                    SyncVisibleCheckBoxes();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "EmployeesTabView.BulkCommission_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void BulkResetPoints_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedCount == 0) return;
        try
        {
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Reset Poin Jual Massal", $"Yakin mereset saldo poin jual untuk {ViewModel.SelectedCount:N0} karyawan terpilih?", ViewModel.SelectedCount, "Reset Poin")) return;
            if (await ViewModel.ResetPointsAsync(ViewModel.GetSelectedCodes(), "Reset massal karyawan")) SyncVisibleCheckBoxes();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "EmployeesTabView.BulkResetPoints_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void BulkActivate_Click(object sender, RoutedEventArgs e)
    {
        try { if (await ViewModel.BulkSetStatusAsync(true)) SyncVisibleCheckBoxes(); }
        catch (Exception ex) { Serilog.Log.Error(ex, "EmployeesTabView.BulkActivate_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void BulkDeactivate_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedCount == 0) return;
        try
        {
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Nonaktifkan Karyawan Massal", $"Yakin menonaktifkan {ViewModel.SelectedCount:N0} karyawan terpilih?", ViewModel.SelectedCount, "Nonaktifkan")) return;
            if (await ViewModel.BulkSetStatusAsync(false)) SyncVisibleCheckBoxes();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "EmployeesTabView.BulkDeactivate_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void BulkDelete_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedCount == 0) return;
        try
        {
            if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus / Nonaktifkan Karyawan Massal", $"Yakin memproses hapus / nonaktifkan {ViewModel.SelectedCount:N0} karyawan terpilih?", ViewModel.SelectedCount, "Proses")) return;
            if (await ViewModel.BulkDeleteAsync()) SyncVisibleCheckBoxes();
        }
        catch (Exception ex) { Serilog.Log.Error(ex, "EmployeesTabView.BulkDelete_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }

    private async void BulkExportCsv_Click(object sender, RoutedEventArgs e)
    {
        try { await ViewModel.ExportCsvAsync(); }
        catch (Exception ex) { Serilog.Log.Error(ex, "EmployeesTabView.BulkExportCsv_Click failed"); ErrorOccurred?.Invoke(ex.Message); }
    }
}
