using System.Collections.ObjectModel;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;
using BackOffice.Views.Dialogs;

namespace BackOffice.Controls;

public sealed partial class EmployeesTabView : UserControl
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private IKasirApiClient? _api;
    private readonly ObservableCollection<EmployeeListItemDto> _rows = [];
    private readonly ObservableCollection<FilterOption> _roles = [new("", "Semua Jabatan")];
    private readonly HashSet<string> _selectedCodes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, EmployeeListItemDto> _selectedCache = new(StringComparer.OrdinalIgnoreCase);
    private EmployeeListItemDto? _previewItem;
    private string _sortBy = "nama";
    private string _sortDir = "asc";
    private string _searchQuery = string.Empty;
    private string _lastFilterSignature = string.Empty;
    private bool _initializing;

    public event Action<string>? OpenSalesForCashierRequested;
    public event Action<string>? StatusChanged;
    public event Action<string>? ErrorOccurred;

    public EmployeesTabView()
    {
        InitializeComponent();
        EmployeesList.ItemsSource = _rows;
        RoleFilterCombo.ItemsSource = _roles;
        _initializing = true;
        RoleFilterCombo.SelectedIndex = 0;
        _initializing = false;
    }

    public async Task LoadAsync(IKasirApiClient apiClient, string? searchQuery = null)
    {
        _api = apiClient;
        if (searchQuery is not null) _searchQuery = searchQuery;
        var sumTask = _api.GetEmployeesSummaryAsync();
        await RefreshListAsync();
        var sum = await sumTask;
        if (sum.Success && sum.Data is { } s)
        {
            KpiTotalText.Text = s.Total.ToString("N0", IdCulture);
            KpiActiveSubText.Text = $"{s.Aktif:N0} aktif";
            KpiInactiveText.Text = s.Nonaktif.ToString("N0", IdCulture);
            KpiKomisiText.Text = s.WithCommission.ToString("N0", IdCulture);

            _initializing = true;
            var prev = (RoleFilterCombo.SelectedItem as FilterOption)?.Kode ?? string.Empty;
            _roles.Clear();
            _roles.Add(new("", "Semua Jabatan"));
            foreach (var r in s.Roles) _roles.Add(new(r, r));
            RoleFilterCombo.SelectedItem = _roles.FirstOrDefault(x => string.Equals(x.Kode, prev, StringComparison.OrdinalIgnoreCase)) ?? _roles[0];
            _initializing = false;
        }
    }

    private async Task RefreshListAsync()
    {
        if (_api is null) return;
        var jab = (RoleFilterCombo.SelectedItem as FilterOption)?.Kode;
        var st = (StatusFilterCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();

        var filterSig = $"{_searchQuery?.Trim()}|{jab}|{st}";
        if (!string.Equals(_lastFilterSignature, filterSig, StringComparison.OrdinalIgnoreCase))
        {
            _lastFilterSignature = filterSig;
            ClearSelectionInternal();
        }

        var res = await _api.GetEmployeesAsync(_searchQuery, string.IsNullOrEmpty(jab) ? null : jab, st, _sortBy, _sortDir);
        if (!res.Success || res.Data is null) { ErrorOccurred?.Invoke(res.Error ?? "Gagal memuat data karyawan."); return; }
        _rows.Clear();
        foreach (var item in res.Data) _rows.Add(item);
        SyncSelectAllState();
    }

    public async Task OpenEditorAsync(EmployeeListItemDto? existing = null)
    {
        if (_api is null) return;
        var dlg = new EmployeeEditorDialog(_api) { XamlRoot = XamlRoot };
        await dlg.InitializeAsync(existing);
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary && dlg.ResultRequest is not null)
        {
            var res = await _api.UpsertEmployeeAsync(dlg.ResultRequest);
            if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menyimpan karyawan."); return; }
            if (!string.IsNullOrWhiteSpace(dlg.PendingPhotoPath))
                await _api.UploadEmployeeImageAsync(dlg.ResultRequest.KodeKaryawan, dlg.PendingPhotoPath);
            else if (dlg.RemovePhotoRequested)
                await _api.DeleteEmployeeImageAsync(dlg.ResultRequest.KodeKaryawan);
            StatusChanged?.Invoke($"Karyawan {dlg.ResultRequest.KodeKaryawan} tersimpan (USR_LOG).");
            await LoadAsync(_api, _searchQuery);
        }
    }

    private async void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _api is null) return;
        if (ReferenceEquals(sender, SortFilterCombo) && SortFilterCombo.SelectedItem is ComboBoxItem si && si.Tag is string tag)
        {
            var parts = tag.Split(':');
            _sortBy = parts[0]; _sortDir = parts.Length > 1 ? parts[1] : "asc";
        }
        await RefreshListAsync();
    }

    private async void SortHeader_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string col)
        {
            if (_sortBy == col) _sortDir = _sortDir == "asc" ? "desc" : "asc";
            else { _sortBy = col; _sortDir = "asc"; }
            await RefreshListAsync();
        }
    }

    private async void ResetFilter_Click(object sender, RoutedEventArgs e)
    {
        _initializing = true;
        _searchQuery = string.Empty;
        RoleFilterCombo.SelectedIndex = 0;
        StatusFilterCombo.SelectedIndex = 0;
        SortFilterCombo.SelectedIndex = 0;
        _sortBy = "nama"; _sortDir = "asc";
        _initializing = false;
        await RefreshListAsync();
    }

    private async void EmployeesList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not EmployeeListItemDto p || _api is null) return;
        _previewItem = p;
        PreviewPanel.Visibility = Visibility.Visible;
        PvNamaText.Text = p.NamaKaryawan;
        PvKodeText.Text = p.KodeKaryawan;
        PvStatusBadge.Text = p.StatusText;
        PvJabatanText.Text = $"Jabatan: {(string.IsNullOrWhiteSpace(p.Jabatan) ? "-" : p.Jabatan)}";
        PvAlamatText.Text = $"{(string.IsNullOrWhiteSpace(p.Alamat) ? "-" : p.Alamat)}{(string.IsNullOrWhiteSpace(p.Kota) ? "" : $", {p.Kota}")}";
        PvTelpText.Text = $"Telp/HP: {p.KontakText}";
        PvEmailText.Text = $"Email: {(string.IsNullOrWhiteSpace(p.Email) ? "-" : p.Email)}";
        PvTglLahirText.Text = $"Tgl. Lahir: {(p.TglLahir.HasValue ? p.TglLahir.Value.ToString("dd MMM yyyy", IdCulture) : "-")}";
        PvKomisiText.Text = $"Komisi: {p.KomisiText}";
        if (p.HasGambar)
        {
            PvPhotoImage.Source = SafeImageHelper.FromUrlOrPath($"{_api.GetEmployeeImageUrl(p.KodeKaryawan)}?t={DateTime.Now.Ticks}");
            PvNoPhotoIcon.Visibility = PvPhotoImage.Source is null ? Visibility.Visible : Visibility.Collapsed;
        }
        else { PvPhotoImage.Source = null; PvNoPhotoIcon.Visibility = Visibility.Visible; }

        await LoadEmployeeDetailAsync(p.KodeKaryawan);
    }

    private async Task LoadEmployeeDetailAsync(string kode)
    {
        if (_api is null) return;
        PvPointsList.Children.Clear();
        var det = await _api.GetEmployeeDetailAsync(kode);
        if (!det.Success || det.Data is null) return;

        var d = det.Data;
        PvTxCountText.Text = d.TotalTransaksi.ToString("N0", IdCulture);
        PvOmzetText.Text = $"Rp {d.TotalOmzet.ToString("N0", IdCulture)}";
        PvEstKomisiText.Text = $"Rp {d.EstimasiKomisi.ToString("N0", IdCulture)}";
        PvPoinText.Text = d.TotalPoinJual.ToString("N0", IdCulture);

        if (d.RecentPoints.Count == 0)
        {
            PvPointsList.Children.Add(new TextBlock { FontSize = 11, Opacity = 0.65, Text = "Belum ada riwayat poin jual." });
            return;
        }
        foreach (var pt in d.RecentPoints.Take(6))
        {
            var row = new Grid();
            row.Children.Add(new TextBlock { FontSize = 11, Text = $"{pt.TglText} · {pt.Uraian}", TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 56, 0) });
            row.Children.Add(new TextBlock { HorizontalAlignment = HorizontalAlignment.Right, FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Text = pt.JmlText });
            PvPointsList.Children.Add(row);
        }
    }

    private async void AdjustPoints_Click(object sender, RoutedEventArgs e)
    {
        if (_previewItem is null || _api is null) return;
        var jmlBox = new NumberBox { Header = "Jumlah Poin (+ tambah / - kurang)", Value = 1 };
        var urBox = new TextBox { Header = "Keterangan / Uraian", PlaceholderText = "Misal: Bonus target bulanan" };
        var panel = new StackPanel { Spacing = 8, Children = { jmlBox, urBox } };
        var dlg = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Input Poin Jual — {_previewItem.NamaKaryawan}",
            Content = panel,
            PrimaryButtonText = "Simpan",
            CloseButtonText = "Batal"
        };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
        {
            var jml = double.IsNaN(jmlBox.Value) ? 0m : (decimal)jmlBox.Value;
            var res = await _api.AdjustEmployeePointsAsync(_previewItem.KodeKaryawan, new EmployeePointAdjustRequest
            {
                Jml = jml,
                Uraian = string.IsNullOrWhiteSpace(urBox.Text) ? "Koreksi Manual Poin" : urBox.Text.Trim()
            });
            if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menyimpan poin jual."); return; }
            StatusChanged?.Invoke($"Poin jual {_previewItem.KodeKaryawan} diperbarui (USR_LOG).");
            await LoadEmployeeDetailAsync(_previewItem.KodeKaryawan);
        }
    }

    private async void ResetPointsSingle_Click(object sender, RoutedEventArgs e)
    {
        if (_previewItem is null || _api is null) return;
        if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Reset Poin Jual Karyawan", $"Yakin mereset saldo poin jual {_previewItem.NamaKaryawan} ({_previewItem.KodeKaryawan}) menjadi 0?", 1, "Reset Poin")) return;
        var res = await _api.ResetEmployeePointsAsync(new ResetPointsRequest { Codes = [_previewItem.KodeKaryawan], Alasan = "Reset manual dari detail karyawan" });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal mereset poin jual."); return; }
        StatusChanged?.Invoke($"Poin jual {_previewItem.KodeKaryawan} direset (USR_LOG).");
        await LoadEmployeeDetailAsync(_previewItem.KodeKaryawan);
    }

    private void ClosePreview_Click(object sender, RoutedEventArgs e) => PreviewPanel.Visibility = Visibility.Collapsed;
    private void ViewCashierSales_Click(object sender, RoutedEventArgs e) { if (_previewItem is not null) OpenSalesForCashierRequested?.Invoke(_previewItem.KodeKaryawan); }
    private async void EmployeesList_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) { if (_previewItem is not null) await OpenEditorAsync(_previewItem); }
    private async void EditPreview_Click(object sender, RoutedEventArgs e) { if (_previewItem is not null) await OpenEditorAsync(_previewItem); }

    private async void DeletePreview_Click(object sender, RoutedEventArgs e)
    {
        if (_previewItem is null || _api is null) return;
        if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus / Nonaktifkan Karyawan", $"Yakin menghapus atau menonaktifkan {_previewItem.NamaKaryawan} ({_previewItem.KodeKaryawan})?", 1, "Proses")) return;
        var res = await _api.DeleteEmployeeAsync(_previewItem.KodeKaryawan);
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menghapus karyawan."); return; }
        PreviewPanel.Visibility = Visibility.Collapsed;
        StatusChanged?.Invoke($"Karyawan {_previewItem.KodeKaryawan} diproses (USR_LOG).");
        await LoadAsync(_api, _searchQuery);
    }

    // Multiple Select
    private void RowCheck_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox chk && chk.Tag is EmployeeListItemDto d)
            chk.IsChecked = _selectedCodes.Contains(d.KodeKaryawan);
    }

    private void RowCheck_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox chk && chk.Tag is EmployeeListItemDto d)
        {
            if (chk.IsChecked == true) { _selectedCodes.Add(d.KodeKaryawan); _selectedCache[d.KodeKaryawan] = d; }
            else { _selectedCodes.Remove(d.KodeKaryawan); _selectedCache.Remove(d.KodeKaryawan); }
            UpdateBulkBar();
            SyncSelectAllState();
        }
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        bool all = SelectAllChk.IsChecked == true;
        foreach (var d in _rows)
        {
            if (all) { _selectedCodes.Add(d.KodeKaryawan); _selectedCache[d.KodeKaryawan] = d; }
            else { _selectedCodes.Remove(d.KodeKaryawan); _selectedCache.Remove(d.KodeKaryawan); }
        }
        foreach (var item in EmployeesList.Items)
        {
            if (EmployeesList.ContainerFromItem(item) is ListViewItem lvi && FindCheckBox(lvi) is { } cb && cb.Tag is EmployeeListItemDto dto)
                cb.IsChecked = _selectedCodes.Contains(dto.KodeKaryawan);
        }
        UpdateBulkBar();
    }

    private void ClearSelection_Click(object sender, RoutedEventArgs e) => ClearSelectionInternal();

    private void ClearSelectionInternal()
    {
        _selectedCodes.Clear();
        _selectedCache.Clear();
        SelectAllChk.IsChecked = false;
        UpdateBulkBar();
        foreach (var item in EmployeesList.Items)
            if (EmployeesList.ContainerFromItem(item) is ListViewItem lvi && FindCheckBox(lvi) is { } cb) cb.IsChecked = false;
    }

    private void UpdateBulkBar()
    {
        BulkBar.Visibility = _selectedCodes.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        BulkCountText.Text = $"{_selectedCodes.Count:N0} karyawan dipilih";
    }

    private void SyncSelectAllState()
    {
        if (_rows.Count == 0) { SelectAllChk.IsChecked = false; return; }
        int cnt = _rows.Count(r => _selectedCodes.Contains(r.KodeKaryawan));
        SelectAllChk.IsChecked = cnt == 0 ? false : cnt == _rows.Count ? true : null;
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
        if (_api is null || _selectedCodes.Count == 0) return;
        var jnsCombo = new ComboBox { Header = "Jenis Komisi", SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        jnsCombo.Items.Add("Per Faktur Jual");
        jnsCombo.Items.Add("Per Item Barang");
        var komBox = new NumberBox { Header = "Persentase Komisi (%)", Minimum = 0, Maximum = 100, Value = 0 };
        var panel = new StackPanel { Spacing = 8, Children = { jnsCombo, komBox } };
        var dlg = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Ubah Skema Komisi Massal ({_selectedCodes.Count:N0} karyawan)",
            Content = panel,
            PrimaryButtonText = "Terapkan",
            CloseButtonText = "Batal"
        };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
        {
            var res = await _api.BulkEmployeeCommissionAsync(new EmployeeBulkCommissionRequest
            {
                Codes = _selectedCodes.ToList(),
                JnsKomisi = jnsCombo.SelectedItem?.ToString() ?? "Per Faktur Jual",
                Komisi = double.IsNaN(komBox.Value) ? 0m : (decimal)komBox.Value
            });
            if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal mengubah komisi massal."); return; }
            StatusChanged?.Invoke($"Komisi {res.Data?.Affected ?? 0} karyawan diperbarui (USR_LOG).");
            ClearSelectionInternal();
            await LoadAsync(_api, _searchQuery);
        }
    }

    private async void BulkResetPoints_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || _selectedCodes.Count == 0) return;
        if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Reset Poin Jual Massal", $"Yakin mereset saldo poin jual untuk {_selectedCodes.Count:N0} karyawan terpilih?", _selectedCodes.Count, "Reset Poin")) return;
        var res = await _api.ResetEmployeePointsAsync(new ResetPointsRequest { Codes = _selectedCodes.ToList(), Alasan = "Reset massal karyawan" });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal mereset poin jual massal."); return; }
        StatusChanged?.Invoke($"Poin jual {res.Data?.Affected ?? 0} karyawan direset (USR_LOG).");
        ClearSelectionInternal();
        if (_previewItem is not null) await LoadEmployeeDetailAsync(_previewItem.KodeKaryawan);
    }

    private async void BulkActivate_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || _selectedCodes.Count == 0) return;
        var res = await _api.BulkEmployeeStatusAsync(new PartnerBulkStatusRequest { Codes = _selectedCodes.ToList(), Aktif = true });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal mengaktifkan massal."); return; }
        StatusChanged?.Invoke($"{res.Data?.Affected ?? 0} karyawan diaktifkan (USR_LOG).");
        ClearSelectionInternal();
        await LoadAsync(_api, _searchQuery);
    }

    private async void BulkDeactivate_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || _selectedCodes.Count == 0) return;
        if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Nonaktifkan Karyawan Massal", $"Yakin menonaktifkan {_selectedCodes.Count:N0} karyawan terpilih?", _selectedCodes.Count, "Nonaktifkan")) return;
        var res = await _api.BulkEmployeeStatusAsync(new PartnerBulkStatusRequest { Codes = _selectedCodes.ToList(), Aktif = false });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menonaktifkan massal."); return; }
        StatusChanged?.Invoke($"{res.Data?.Affected ?? 0} karyawan dinonaktifkan (USR_LOG).");
        ClearSelectionInternal();
        await LoadAsync(_api, _searchQuery);
    }

    private async void BulkDelete_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || _selectedCodes.Count == 0) return;
        if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus / Nonaktifkan Karyawan Massal", $"Yakin memproses hapus / nonaktifkan {_selectedCodes.Count:N0} karyawan terpilih?", _selectedCodes.Count, "Proses")) return;
        var res = await _api.BulkDeleteEmployeesAsync(new PartnerBulkDeleteRequest { Codes = _selectedCodes.ToList() });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menghapus massal."); return; }
        StatusChanged?.Invoke($"Selesai: {res.Data?.Deleted ?? 0} dihapus, {res.Data?.Deactivated ?? 0} dinonaktifkan (USR_LOG).");
        ClearSelectionInternal();
        await LoadAsync(_api, _searchQuery);
    }

    private async void BulkExportCsv_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedCodes.Count == 0) return;
        var sb = new System.Text.StringBuilder("Kode,Nama,Jabatan,Kota,Telp,HP,Email,Jenis Komisi,Komisi %,Status\n");
        foreach (var k in _selectedCache.Values)
            sb.AppendLine($"\"{k.KodeKaryawan}\",\"{k.NamaKaryawan}\",\"{k.Jabatan}\",\"{k.Kota}\",\"{k.NoTlp}\",\"{k.NoHp}\",\"{k.Email}\",\"{k.JnsKomisi}\",{k.Komisi},{k.StatusText}");
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SIMPOSBackOffice"); Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"karyawan_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
        await File.WriteAllTextAsync(path, sb.ToString(), System.Text.Encoding.UTF8);
        StatusChanged?.Invoke($"CSV disimpan: {path}");
    }
}
