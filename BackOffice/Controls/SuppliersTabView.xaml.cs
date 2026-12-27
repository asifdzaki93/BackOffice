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

public sealed partial class SuppliersTabView : UserControl
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private IKasirApiClient? _api;
    private readonly ObservableCollection<SupplierListItemDto> _rows = [];
    private readonly ObservableCollection<FilterOption> _cities = [new("", "Semua Kota")];
    private readonly HashSet<string> _selectedCodes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SupplierListItemDto> _selectedCache = new(StringComparer.OrdinalIgnoreCase);
    private SupplierListItemDto? _previewItem;
    private string _sortBy = "nama";
    private string _sortDir = "asc";
    private string _searchQuery = string.Empty;
    private string _lastFilterSignature = string.Empty;
    private bool _initializing;

    public event Action<string>? ViewItemsForSupplierRequested;
    public event Action<string, string?>? OpenPurchaseRequested;
    public event Action<string>? StatusChanged;
    public event Action<string>? ErrorOccurred;

    public SuppliersTabView()
    {
        InitializeComponent();
        SuppliersList.ItemsSource = _rows;
        CityFilterCombo.ItemsSource = _cities;
        _initializing = true;
        CityFilterCombo.SelectedIndex = 0;
        _initializing = false;
    }

    public async Task LoadAsync(IKasirApiClient apiClient, string? searchQuery = null)
    {
        _api = apiClient;
        if (searchQuery is not null) _searchQuery = searchQuery;

        var summaryTask = _api.GetSuppliersSummaryAsync();
        await RefreshListAsync();

        var sum = await summaryTask;
        if (sum.Success && sum.Data is { } s)
        {
            KpiTotalText.Text = s.Total.ToString("N0", IdCulture);
            KpiActiveSubText.Text = $"{s.Aktif:N0} aktif · {s.Nonaktif:N0} nonaktif";
            KpiDebtCountText.Text = s.WithDebt.ToString("N0", IdCulture);
            KpiTotalHutangText.Text = $"Rp {s.TotalHutang.ToString("N0", IdCulture)}";
            KpiTotalLimitSubText.Text = $"Limit: Rp {s.TotalCreditLimit.ToString("N0", IdCulture)}";
            KpiTotalSkuText.Text = s.TotalSkuSupplied.ToString("N0", IdCulture);
            KpiCitySubText.Text = $"{s.DistinctCities:N0} kota";

            _initializing = true;
            var prev = (CityFilterCombo.SelectedItem as FilterOption)?.Kode ?? string.Empty;
            _cities.Clear();
            _cities.Add(new("", "Semua Kota"));
            foreach (var c in s.Cities) _cities.Add(new(c, c));
            CityFilterCombo.SelectedItem = _cities.FirstOrDefault(x => string.Equals(x.Kode, prev, StringComparison.OrdinalIgnoreCase)) ?? _cities[0];
            _initializing = false;
        }
    }

    private async Task RefreshListAsync()
    {
        if (_api is null) return;
        var kota = (CityFilterCombo.SelectedItem as FilterOption)?.Kode;
        var status = (StatusFilterCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        var debt = (DebtFilterCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();

        var filterSig = $"{_searchQuery?.Trim()}|{kota}|{status}|{debt}";
        if (!string.Equals(_lastFilterSignature, filterSig, StringComparison.OrdinalIgnoreCase))
        {
            _lastFilterSignature = filterSig;
            ClearSelectionInternal();
        }

        var res = await _api.GetSuppliersAsync(_searchQuery, string.IsNullOrEmpty(kota) ? null : kota, status, debt, _sortBy, _sortDir);
        if (!res.Success || res.Data is null) { ErrorOccurred?.Invoke(res.Error ?? "Gagal memuat data pemasok."); return; }

        _rows.Clear();
        foreach (var item in res.Data) _rows.Add(item);
        SyncSelectAllState();
    }

    public async Task OpenEditorAsync(SupplierListItemDto? existing = null)
    {
        if (_api is null) return;
        var dlg = new SupplierEditorDialog(_api) { XamlRoot = XamlRoot };
        await dlg.InitializeAsync(existing);
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary && dlg.ResultRequest is not null)
        {
            var res = await _api.UpsertSupplierAsync(dlg.ResultRequest);
            if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menyimpan pemasok."); return; }
            StatusChanged?.Invoke($"Pemasok {dlg.ResultRequest.KodePemasok} tersimpan (tercatat di USR_LOG).");
            await LoadAsync(_api, _searchQuery);
        }
    }

    private async void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _api is null) return;
        if (ReferenceEquals(sender, SortFilterCombo) && SortFilterCombo.SelectedItem is ComboBoxItem si && si.Tag is string tag)
        {
            var parts = tag.Split(':');
            _sortBy = parts[0];
            _sortDir = parts.Length > 1 ? parts[1] : "asc";
        }
        await RefreshListAsync();
    }

    private async void SortHeader_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string col)
        {
            if (_sortBy == col) _sortDir = _sortDir == "asc" ? "desc" : "asc";
            else { _sortBy = col; _sortDir = col is "hutang" or "limit" or "sku" ? "desc" : "asc"; }
            await RefreshListAsync();
        }
    }

    private async void ResetFilter_Click(object sender, RoutedEventArgs e)
    {
        _initializing = true;
        _searchQuery = string.Empty;
        CityFilterCombo.SelectedIndex = 0;
        StatusFilterCombo.SelectedIndex = 0;
        DebtFilterCombo.SelectedIndex = 0;
        SortFilterCombo.SelectedIndex = 0;
        _sortBy = "nama"; _sortDir = "asc";
        _initializing = false;
        await RefreshListAsync();
    }

    private async void KpiAll_Click(object sender, RoutedEventArgs e) => await ResetFilterAndLoad();
    private async void KpiDebt_Click(object sender, RoutedEventArgs e)
    {
        DebtFilterCombo.SelectedIndex = 1;
        await RefreshListAsync();
    }

    private async Task ResetFilterAndLoad()
    {
        _initializing = true;
        DebtFilterCombo.SelectedIndex = 0;
        StatusFilterCombo.SelectedIndex = 0;
        _initializing = false;
        await RefreshListAsync();
    }

    private async void SuppliersList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not SupplierListItemDto item || _api is null) return;
        _previewItem = item;
        ShowPreview(item, null);
        var det = await _api.GetSupplierDetailAsync(item.KodePemasok);
        if (det.Success && det.Data is not null)
            ShowPreview(det.Data.Profile, det.Data.RecentTransactions);
    }

    private void ShowPreview(SupplierListItemDto p, List<SupplierRecentTxDto>? recent)
    {
        PreviewPanel.Visibility = Visibility.Visible;
        PvNamaText.Text = p.NamaPemasok;
        PvKodeText.Text = p.KodePemasok;
        PvStatusBadge.Text = p.StatusText;
        PvAlamatText.Text = string.IsNullOrWhiteSpace(p.Alamat) ? "Alamat: -" : p.Alamat;
        PvKotaText.Text = $"Kota: {(string.IsNullOrWhiteSpace(p.Kota) ? "-" : p.Kota)}";
        PvTelpText.Text = $"Telp/HP: {p.KontakText}";
        PvEmailText.Text = $"Email: {(string.IsNullOrWhiteSpace(p.Email) ? "-" : p.Email)}";
        PvTglLahirText.Text = $"Tgl. Lahir: {(p.TglLahir.HasValue ? p.TglLahir.Value.ToString("dd MMM yyyy", IdCulture) : "-")}";
        PvSkuText.Text = p.SkuCount.ToString("N0", IdCulture);
        PvPoText.Text = p.TotalPoCount.ToString("N0", IdCulture);
        PvLimitText.Text = p.BatasKreditText;
        PvHutangText.Text = p.SisaHutangText;
        PvLastTxText.Text = p.TglBeliAkhir.HasValue ? p.TglBeliAkhir.Value.ToString("dd MMM yyyy", IdCulture) : "-";

        PvRecentList.Children.Clear();
        if (recent is { Count: > 0 })
        {
            foreach (var tx in recent)
            {
                var btn = new Button
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(8, 5, 8, 5),
                    Background = ThemeBrushHelper.ResolveBrush("CardSubtleBrush", ThemeBrushHelper.GetEffectiveTheme(this)),
                    BorderThickness = new Thickness(0),
                    CornerRadius = new CornerRadius(5),
                    Content = new TextBlock { FontSize = 11, Text = tx.SummaryText, TextTrimming = TextTrimming.CharacterEllipsis },
                    Tag = tx.NoTrans
                };
                ToolTipService.SetToolTip(btn, $"Klik untuk membuka PO {tx.NoTrans} di halaman Pembelian");
                btn.Click += (s, _) =>
                {
                    if (s is Button b && b.Tag is string nt && _previewItem is not null)
                        OpenPurchaseRequested?.Invoke(_previewItem.KodePemasok, nt);
                };
                PvRecentList.Children.Add(btn);
            }
        }
        else
        {
            PvRecentList.Children.Add(new TextBlock { FontSize = 11, Opacity = 0.65, Text = "Belum ada riwayat pembelian." });
        }
    }

    private void ClosePreview_Click(object sender, RoutedEventArgs e) => PreviewPanel.Visibility = Visibility.Collapsed;
    private async void SuppliersList_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) { if (_previewItem is not null) await OpenEditorAsync(_previewItem); }
    private async void EditPreview_Click(object sender, RoutedEventArgs e) { if (_previewItem is not null) await OpenEditorAsync(_previewItem); }
    private void ViewSupplierItems_Click(object sender, RoutedEventArgs e) { if (_previewItem is not null) ViewItemsForSupplierRequested?.Invoke(_previewItem.KodePemasok); }
    private void ViewAllPo_Click(object sender, RoutedEventArgs e) { if (_previewItem is not null) OpenPurchaseRequested?.Invoke(_previewItem.KodePemasok, null); }

    private async void DeletePreview_Click(object sender, RoutedEventArgs e)
    {
        if (_previewItem is null || _api is null) return;
        bool ok = await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus / Nonaktifkan Pemasok", $"Yakin menghapus atau menonaktifkan {_previewItem.NamaPemasok} ({_previewItem.KodePemasok})?", 1, "Proses");
        if (!ok) return;
        var res = await _api.DeleteSupplierAsync(_previewItem.KodePemasok);
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menghapus pemasok."); return; }
        PreviewPanel.Visibility = Visibility.Collapsed;
        StatusChanged?.Invoke($"Pemasok {_previewItem.KodePemasok} diproses (USR_LOG).");
        await LoadAsync(_api, _searchQuery);
    }

    // Multiple Select
    private void RowCheck_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox chk && chk.Tag is SupplierListItemDto s)
            chk.IsChecked = _selectedCodes.Contains(s.KodePemasok);
    }

    private void RowCheck_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox chk && chk.Tag is SupplierListItemDto s)
        {
            if (chk.IsChecked == true) { _selectedCodes.Add(s.KodePemasok); _selectedCache[s.KodePemasok] = s; }
            else { _selectedCodes.Remove(s.KodePemasok); _selectedCache.Remove(s.KodePemasok); }
            UpdateBulkBar();
            SyncSelectAllState();
        }
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        bool all = SelectAllChk.IsChecked == true;
        foreach (var s in _rows)
        {
            if (all) { _selectedCodes.Add(s.KodePemasok); _selectedCache[s.KodePemasok] = s; }
            else { _selectedCodes.Remove(s.KodePemasok); _selectedCache.Remove(s.KodePemasok); }
        }
        foreach (var item in SuppliersList.Items)
        {
            if (SuppliersList.ContainerFromItem(item) is ListViewItem lvi)
            {
                var chk = FindCheckBox(lvi);
                if (chk is not null && chk.Tag is SupplierListItemDto d) chk.IsChecked = _selectedCodes.Contains(d.KodePemasok);
            }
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
        foreach (var item in SuppliersList.Items)
            if (SuppliersList.ContainerFromItem(item) is ListViewItem lvi && FindCheckBox(lvi) is { } cb) cb.IsChecked = false;
    }

    private void UpdateBulkBar()
    {
        BulkBar.Visibility = _selectedCodes.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        BulkCountText.Text = $"{_selectedCodes.Count:N0} pemasok dipilih";
    }

    private void SyncSelectAllState()
    {
        if (_rows.Count == 0) { SelectAllChk.IsChecked = false; return; }
        int cnt = _rows.Count(r => _selectedCodes.Contains(r.KodePemasok));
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

    private async void BulkActivate_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || _selectedCodes.Count == 0) return;
        var res = await _api.BulkSupplierStatusAsync(new PartnerBulkStatusRequest { Codes = _selectedCodes.ToList(), Aktif = true });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal mengaktifkan massal."); return; }
        StatusChanged?.Invoke($"{res.Data?.Affected ?? 0} pemasok diaktifkan (USR_LOG).");
        ClearSelection_Click(sender, e);
        await LoadAsync(_api, _searchQuery);
    }

    private async void BulkDeactivate_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || _selectedCodes.Count == 0) return;
        if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Nonaktifkan Pemasok Massal", $"Yakin menonaktifkan {_selectedCodes.Count:N0} pemasok terpilih?", _selectedCodes.Count, "Nonaktifkan")) return;
        var res = await _api.BulkSupplierStatusAsync(new PartnerBulkStatusRequest { Codes = _selectedCodes.ToList(), Aktif = false });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menonaktifkan massal."); return; }
        StatusChanged?.Invoke($"{res.Data?.Affected ?? 0} pemasok dinonaktifkan (USR_LOG).");
        ClearSelection_Click(sender, e);
        await LoadAsync(_api, _searchQuery);
    }

    private async void BulkDelete_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || _selectedCodes.Count == 0) return;
        if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus / Nonaktifkan Pemasok Massal", $"Yakin memproses hapus / nonaktifkan {_selectedCodes.Count:N0} pemasok terpilih?\nPemasok dengan riwayat pembelian/barang akan dinonaktifkan.", _selectedCodes.Count, "Proses")) return;
        var res = await _api.BulkDeleteSuppliersAsync(new PartnerBulkDeleteRequest { Codes = _selectedCodes.ToList() });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal memproses hapus massal."); return; }
        StatusChanged?.Invoke($"Selesai: {res.Data?.Deleted ?? 0} dihapus, {res.Data?.Deactivated ?? 0} dinonaktifkan (USR_LOG).");
        ClearSelection_Click(sender, e);
        await LoadAsync(_api, _searchQuery);
    }

    private void BulkExport_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || _selectedCodes.Count == 0) return;
        var menu = new MenuFlyout();
        var pdf = new MenuFlyoutItem { Text = "Ekspor ke PDF Siap Cetak" };
        pdf.Click += async (_, _) =>
        {
            var res = await _api.DownloadSuppliersPdfAsync(new PartnersExportPdfRequest { Codes = _selectedCodes.ToList() });
            if (!res.Success || res.Data is null) { ErrorOccurred?.Invoke(res.Error ?? "Gagal ekspor PDF."); return; }
            var dir = Path.Combine(Path.GetTempPath(), "SIMPOSBackOffice"); Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, $"pemasok_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
            await File.WriteAllBytesAsync(path, res.Data);
            PrinterPrintHelper.OpenPdf(path);
        };
        var csv = new MenuFlyoutItem { Text = "Ekspor ke CSV (Excel)" };
        csv.Click += async (_, _) =>
        {
            var sb = new System.Text.StringBuilder("Kode,Nama,Alamat,Kota,Telp,HP,Email,Batas Kredit,Sisa Hutang,SKU,Status\n");
            foreach (var s in _selectedCache.Values)
                sb.AppendLine($"\"{s.KodePemasok}\",\"{s.NamaPemasok}\",\"{s.Alamat}\",\"{s.Kota}\",\"{s.NoTlp}\",\"{s.NoHp}\",\"{s.Email}\",{s.BatasKredit},{s.SisaHutang},{s.SkuCount},{s.StatusText}");
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SIMPOSBackOffice"); Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, $"pemasok_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            await File.WriteAllTextAsync(path, sb.ToString(), System.Text.Encoding.UTF8);
            StatusChanged?.Invoke($"CSV disimpan: {path}");
        };
        menu.Items.Add(pdf);
        menu.Items.Add(csv);
        if (sender is FrameworkElement fe) menu.ShowAt(fe);
    }
}

