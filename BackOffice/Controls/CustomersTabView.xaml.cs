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

public sealed partial class CustomersTabView : UserControl
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private IKasirApiClient? _api;
    private readonly ObservableCollection<CustomerListItemDto> _rows = [];
    private readonly ObservableCollection<FilterOption> _cities = [new("", "Semua Kota")];
    private readonly ObservableCollection<FilterOption> _levels = [new("", "Semua Level")];
    private readonly HashSet<string> _selectedCodes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CustomerListItemDto> _selectedCache = new(StringComparer.OrdinalIgnoreCase);
    private CustomerListItemDto? _previewItem;
    private string _sortBy = "nama";
    private string _sortDir = "asc";
    private string _searchQuery = string.Empty;
    private string _lastFilterSignature = string.Empty;
    private bool _initializing;

    public event Action<string, string?>? OpenSalesRequested;
    public event Action<string>? StatusChanged;
    public event Action<string>? ErrorOccurred;

    public CustomersTabView()
    {
        InitializeComponent();
        CustomersList.ItemsSource = _rows;
        CityFilterCombo.ItemsSource = _cities;
        LevelFilterCombo.ItemsSource = _levels;
        _initializing = true;
        CityFilterCombo.SelectedIndex = 0;
        LevelFilterCombo.SelectedIndex = 0;
        _initializing = false;
    }

    public async Task LoadAsync(IKasirApiClient apiClient, string? searchQuery = null)
    {
        _api = apiClient;
        if (searchQuery is not null) _searchQuery = searchQuery;

        var summaryTask = _api.GetCustomersSummaryAsync();
        await RefreshListAsync();

        var sum = await summaryTask;
        if (sum.Success && sum.Data is { } s)
        {
            KpiTotalText.Text = s.Total.ToString("N0", IdCulture);
            KpiActiveSubText.Text = $"{s.Aktif:N0} aktif · {s.Nonaktif:N0} nonaktif";
            KpiTotalPointsText.Text = s.TotalPoints.ToString("N0", IdCulture);
            KpiWithPointsSubText.Text = $"{s.WithPoints:N0} member berpoin";
            KpiExpText.Text = (s.ExpiringSoon + s.Expired).ToString("N0", IdCulture);
            KpiExpSubText.Text = $"{s.Expired:N0} expired · {s.ExpiringSoon:N0} segera";
            KpiPiutangText.Text = $"Rp {s.TotalPiutang.ToString("N0", IdCulture)}";
            KpiPiutangSubText.Text = $"{s.WithReceivable:N0} pelanggan";

            _initializing = true;
            var prevCity = (CityFilterCombo.SelectedItem as FilterOption)?.Kode ?? string.Empty;
            _cities.Clear();
            _cities.Add(new("", "Semua Kota"));
            foreach (var c in s.Cities) _cities.Add(new(c, c));
            CityFilterCombo.SelectedItem = _cities.FirstOrDefault(x => string.Equals(x.Kode, prevCity, StringComparison.OrdinalIgnoreCase)) ?? _cities[0];

            var prevLvl = (LevelFilterCombo.SelectedItem as FilterOption)?.Kode ?? string.Empty;
            _levels.Clear();
            _levels.Add(new("", "Semua Level"));
            foreach (var l in s.Levels) _levels.Add(new(l, l));
            LevelFilterCombo.SelectedItem = _levels.FirstOrDefault(x => string.Equals(x.Kode, prevLvl, StringComparison.OrdinalIgnoreCase)) ?? _levels[0];
            _initializing = false;
        }
    }

    private async Task RefreshListAsync()
    {
        if (_api is null) return;
        var kota = (CityFilterCombo.SelectedItem as FilterOption)?.Kode;
        var lvl = (LevelFilterCombo.SelectedItem as FilterOption)?.Kode;
        var mstat = (MemberStatusCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        var status = (StatusFilterCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();

        var filterSig = $"{_searchQuery?.Trim()}|{kota}|{lvl}|{mstat}|{status}";
        if (!string.Equals(_lastFilterSignature, filterSig, StringComparison.OrdinalIgnoreCase))
        {
            _lastFilterSignature = filterSig;
            ClearSelectionInternal();
        }

        var res = await _api.GetCustomersAsync(_searchQuery, string.IsNullOrEmpty(kota) ? null : kota, string.IsNullOrEmpty(lvl) ? null : lvl, mstat, status, _sortBy, _sortDir);
        if (!res.Success || res.Data is null) { ErrorOccurred?.Invoke(res.Error ?? "Gagal memuat data pelanggan."); return; }

        _rows.Clear();
        foreach (var item in res.Data) _rows.Add(item);
        SyncSelectAllState();
    }

    public async Task OpenEditorAsync(CustomerListItemDto? existing = null)
    {
        if (_api is null) return;
        var dlg = new CustomerEditorDialog(_api) { XamlRoot = XamlRoot };
        await dlg.InitializeAsync(existing);
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary && dlg.ResultRequest is not null)
        {
            var res = await _api.UpsertCustomerAsync(dlg.ResultRequest);
            if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menyimpan pelanggan."); return; }

            if (!string.IsNullOrWhiteSpace(dlg.PendingPhotoPath))
                await _api.UploadCustomerImageAsync(dlg.ResultRequest.KodePelanggan, dlg.PendingPhotoPath);
            else if (dlg.RemovePhotoRequested)
                await _api.DeleteCustomerImageAsync(dlg.ResultRequest.KodePelanggan);

            StatusChanged?.Invoke($"Pelanggan {dlg.ResultRequest.KodePelanggan} tersimpan (tercatat di USR_LOG).");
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
            else { _sortBy = col; _sortDir = col is "poin" or "limit" or "belanja" ? "desc" : "asc"; }
            await RefreshListAsync();
        }
    }

    private async void ResetFilter_Click(object sender, RoutedEventArgs e)
    {
        _initializing = true;
        _searchQuery = string.Empty;
        CityFilterCombo.SelectedIndex = 0;
        LevelFilterCombo.SelectedIndex = 0;
        MemberStatusCombo.SelectedIndex = 0;
        StatusFilterCombo.SelectedIndex = 0;
        SortFilterCombo.SelectedIndex = 0;
        _sortBy = "nama"; _sortDir = "asc";
        _initializing = false;
        await RefreshListAsync();
    }

    private async void KpiAll_Click(object sender, RoutedEventArgs e) => await SetMemberFilter(0);
    private async void KpiPoints_Click(object sender, RoutedEventArgs e) => await SetMemberFilter(4);
    private async void KpiExpired_Click(object sender, RoutedEventArgs e) => await SetMemberFilter(3);
    private async void KpiDebt_Click(object sender, RoutedEventArgs e) => await SetMemberFilter(5);
    private async Task SetMemberFilter(int idx)
    {
        MemberStatusCombo.SelectedIndex = idx;
        await RefreshListAsync();
    }

    private async void CustomersList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not CustomerListItemDto item || _api is null) return;
        _previewItem = item;
        ShowPreview(item, null);
        var det = await _api.GetCustomerDetailAsync(item.KodePelanggan);
        if (det.Success && det.Data is not null)
            ShowPreview(det.Data.Profile, det.Data.RecentTransactions);
    }

    private void ShowPreview(CustomerListItemDto p, List<CustomerRecentTxDto>? recent)
    {
        PreviewPanel.Visibility = Visibility.Visible;
        PvNamaText.Text = p.NamaPelanggan;
        PvKodeText.Text = string.IsNullOrWhiteSpace(p.KodePelanggan2) ? p.KodePelanggan : $"{p.KodePelanggan} · BC: {p.KodePelanggan2}";
        PvStatusBadge.Text = p.StatusText;

        var flags = new List<string> { p.Plevel };
        if (p.StPoin == 1) flags.Add("Aktif Poin");
        if (p.StDiskon == 1) flags.Add("Aktif Diskon");
        PvFlagsText.Text = string.Join(" · ", flags);

        if (p.HasGambar && _api is not null)
        {
            PvPhotoImage.Source = SafeImageHelper.FromUrlOrPath($"{_api.GetCustomerImageUrl(p.KodePelanggan)}?t={DateTime.Now.Ticks}");
            PvNoPhotoIcon.Visibility = PvPhotoImage.Source is null ? Visibility.Visible : Visibility.Collapsed;
        }
        else
        {
            PvPhotoImage.Source = null;
            PvNoPhotoIcon.Visibility = Visibility.Visible;
        }

        PvAlamatText.Text = $"{(string.IsNullOrWhiteSpace(p.Alamat) ? "-" : p.Alamat)}{(string.IsNullOrWhiteSpace(p.Kota) ? "" : $", {p.Kota}")}";
        PvTelpText.Text = $"Telp/HP: {p.KontakText}";
        PvEmailText.Text = $"Email: {(string.IsNullOrWhiteSpace(p.Email) ? "-" : p.Email)}";
        PvDaftarExpText.Text = $"Daftar: {(p.TglDaftar?.ToString("dd/MM/yy") ?? "-")} · Exp: {p.ExpiredText}";
        PvLevelPoinText.Text = $"{p.Plevel} · {p.PoinText} poin";
        PvBelanjaText.Text = p.TotalBelanjaText;
        PvTxCountText.Text = $"{p.TotalTransCount:N0} transaksi";
        PvPiutangText.Text = p.SisaPiutangText;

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
                ToolTipService.SetToolTip(btn, $"Klik untuk membuka struk {tx.NoTrans} di halaman Penjualan");
                btn.Click += (s, _) =>
                {
                    if (s is Button b && b.Tag is string nt && _previewItem is not null)
                        OpenSalesRequested?.Invoke(_previewItem.KodePelanggan, nt);
                };
                PvRecentList.Children.Add(btn);
            }
        }
        else
        {
            PvRecentList.Children.Add(new TextBlock { FontSize = 11, Opacity = 0.65, Text = "Belum ada riwayat transaksi." });
        }
    }

    private void ClosePreview_Click(object sender, RoutedEventArgs e) => PreviewPanel.Visibility = Visibility.Collapsed;
    private void ViewAllSales_Click(object sender, RoutedEventArgs e) { if (_previewItem is not null) OpenSalesRequested?.Invoke(_previewItem.KodePelanggan, null); }
    private async void CustomersList_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) { if (_previewItem is not null) await OpenEditorAsync(_previewItem); }
    private async void EditPreview_Click(object sender, RoutedEventArgs e) { if (_previewItem is not null) await OpenEditorAsync(_previewItem); }

    private async void PrintCardPreview_Click(object sender, RoutedEventArgs e)
    {
        if (_previewItem is null || _api is null) return;
        await PrintMemberCardsAsync([_previewItem.KodePelanggan]);
    }

    private async Task PrintMemberCardsAsync(List<string> codes)
    {
        if (_api is null || codes.Count == 0) return;
        var settings = BackOffice.Infrastructure.Models.BarcodePrinterSettings.Load();
        var res = await _api.DownloadMemberCardsPdfAsync(new MemberCardPdfRequest { Codes = codes, StoreName = settings.StoreName });
        if (!res.Success || res.Data is null) { ErrorOccurred?.Invoke(res.Error ?? "Gagal membuat PDF Kartu Member."); return; }
        var dir = Path.Combine(Path.GetTempPath(), "SIMPOSBackOffice"); Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"kartu_member_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
        await File.WriteAllBytesAsync(path, res.Data);
        PrinterPrintHelper.OpenPdf(path);
    }

    private async void DeletePreview_Click(object sender, RoutedEventArgs e)
    {
        if (_previewItem is null || _api is null) return;
        if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus / Nonaktifkan Pelanggan", $"Yakin menghapus atau menonaktifkan {_previewItem.NamaPelanggan} ({_previewItem.KodePelanggan})?", 1, "Proses")) return;
        var res = await _api.DeleteCustomerAsync(_previewItem.KodePelanggan);
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menghapus pelanggan."); return; }
        PreviewPanel.Visibility = Visibility.Collapsed;
        StatusChanged?.Invoke($"Pelanggan {_previewItem.KodePelanggan} diproses (USR_LOG).");
        await LoadAsync(_api, _searchQuery);
    }

    // Multiple Select
    private void RowCheck_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox chk && chk.Tag is CustomerListItemDto c)
            chk.IsChecked = _selectedCodes.Contains(c.KodePelanggan);
    }

    private void RowCheck_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox chk && chk.Tag is CustomerListItemDto c)
        {
            if (chk.IsChecked == true) { _selectedCodes.Add(c.KodePelanggan); _selectedCache[c.KodePelanggan] = c; }
            else { _selectedCodes.Remove(c.KodePelanggan); _selectedCache.Remove(c.KodePelanggan); }
            UpdateBulkBar();
            SyncSelectAllState();
        }
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        bool all = SelectAllChk.IsChecked == true;
        foreach (var c in _rows)
        {
            if (all) { _selectedCodes.Add(c.KodePelanggan); _selectedCache[c.KodePelanggan] = c; }
            else { _selectedCodes.Remove(c.KodePelanggan); _selectedCache.Remove(c.KodePelanggan); }
        }
        foreach (var item in CustomersList.Items)
            if (CustomersList.ContainerFromItem(item) is ListViewItem lvi && FindCheckBox(lvi) is { Tag: CustomerListItemDto d } cb)
                cb.IsChecked = _selectedCodes.Contains(d.KodePelanggan);
        UpdateBulkBar();
    }

    private void ClearSelection_Click(object sender, RoutedEventArgs e) => ClearSelectionInternal();

    private void ClearSelectionInternal()
    {
        _selectedCodes.Clear();
        _selectedCache.Clear();
        SelectAllChk.IsChecked = false;
        UpdateBulkBar();
        foreach (var item in CustomersList.Items)
            if (CustomersList.ContainerFromItem(item) is ListViewItem lvi && FindCheckBox(lvi) is { } cb) cb.IsChecked = false;
    }

    private void UpdateBulkBar()
    {
        BulkBar.Visibility = _selectedCodes.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        BulkCountText.Text = $"{_selectedCodes.Count:N0} pelanggan dipilih";
    }

    private void SyncSelectAllState()
    {
        if (_rows.Count == 0) { SelectAllChk.IsChecked = false; return; }
        int cnt = _rows.Count(r => _selectedCodes.Contains(r.KodePelanggan));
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

    private async void BulkMemberCards_Click(object sender, RoutedEventArgs e) => await PrintMemberCardsAsync(_selectedCodes.ToList());

    private async void BulkOptions_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || _selectedCodes.Count == 0) return;
        var dlg = new CustomerBulkOptionsDialog(_selectedCodes.ToList()) { XamlRoot = XamlRoot };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary && dlg.ResultRequest is not null)
        {
            var res = await _api.BulkCustomerOptionsAsync(dlg.ResultRequest);
            if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal ubah opsi member massal."); return; }
            StatusChanged?.Invoke($"{res.Data?.Affected ?? 0} pelanggan diperbarui (USR_LOG).");
            ClearSelection_Click(sender, e);
            await LoadAsync(_api, _searchQuery);
        }
    }

    private async void BulkActivate_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || _selectedCodes.Count == 0) return;
        var res = await _api.BulkCustomerStatusAsync(new PartnerBulkStatusRequest { Codes = _selectedCodes.ToList(), Aktif = true });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal mengaktifkan massal."); return; }
        StatusChanged?.Invoke($"{res.Data?.Affected ?? 0} pelanggan diaktifkan (USR_LOG).");
        ClearSelection_Click(sender, e);
        await LoadAsync(_api, _searchQuery);
    }

    private async void BulkDeactivate_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || _selectedCodes.Count == 0) return;
        if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Nonaktifkan Pelanggan Massal", $"Yakin menonaktifkan {_selectedCodes.Count:N0} pelanggan terpilih?", _selectedCodes.Count, "Nonaktifkan")) return;
        var res = await _api.BulkCustomerStatusAsync(new PartnerBulkStatusRequest { Codes = _selectedCodes.ToList(), Aktif = false });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menonaktifkan massal."); return; }
        StatusChanged?.Invoke($"{res.Data?.Affected ?? 0} pelanggan dinonaktifkan (USR_LOG).");
        ClearSelection_Click(sender, e);
        await LoadAsync(_api, _searchQuery);
    }

    private async void BulkDelete_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || _selectedCodes.Count == 0) return;
        if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Hapus / Nonaktifkan Pelanggan Massal", $"Yakin memproses hapus / nonaktifkan {_selectedCodes.Count:N0} pelanggan terpilih?\nPelanggan dengan riwayat transaksi akan dinonaktifkan.", _selectedCodes.Count, "Proses")) return;
        var res = await _api.BulkDeleteCustomersAsync(new PartnerBulkDeleteRequest { Codes = _selectedCodes.ToList() });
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
            var res = await _api.DownloadCustomersPdfAsync(new PartnersExportPdfRequest { Codes = _selectedCodes.ToList() });
            if (!res.Success || res.Data is null) { ErrorOccurred?.Invoke(res.Error ?? "Gagal ekspor PDF."); return; }
            var dir = Path.Combine(Path.GetTempPath(), "SIMPOSBackOffice"); Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, $"pelanggan_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
            await File.WriteAllBytesAsync(path, res.Data);
            PrinterPrintHelper.OpenPdf(path);
        };
        var csv = new MenuFlyoutItem { Text = "Ekspor ke CSV (Excel)" };
        csv.Click += async (_, _) =>
        {
            var sb = new System.Text.StringBuilder("Kode,Barcode,Nama,Alamat,Kota,HP,Level,Poin,Expired,Batas Kredit,Total Belanja,Piutang,Status\n");
            foreach (var c in _selectedCache.Values)
                sb.AppendLine($"\"{c.KodePelanggan}\",\"{c.KodePelanggan2}\",\"{c.NamaPelanggan}\",\"{c.Alamat}\",\"{c.Kota}\",\"{c.KontakText}\",\"{c.Plevel}\",{c.Poin},\"{c.ExpiredText}\",{c.BatasKredit},{c.TotalBelanja},{c.SisaPiutang},{c.StatusText}");
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SIMPOSBackOffice"); Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, $"pelanggan_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            await File.WriteAllTextAsync(path, sb.ToString(), System.Text.Encoding.UTF8);
            StatusChanged?.Invoke($"CSV disimpan: {path}");
        };
        menu.Items.Add(pdf);
        menu.Items.Add(csv);
        if (sender is FrameworkElement fe) menu.ShowAt(fe);
    }

    private async void LoyaltyHistory_Click(object sender, RoutedEventArgs e)
    {
        if (_previewItem is null || _api is null) return;
        var res = await _api.GetCustomerLoyaltyHistoryAsync(_previewItem.KodePelanggan);
        if (!res.Success || res.Data is null) { ErrorOccurred?.Invoke(res.Error ?? "Gagal memuat riwayat loyalitas."); return; }
        var d = res.Data;
        var panel = new StackPanel { Spacing = 8, MinWidth = 420 };
        var idCulture = CultureInfo.GetCultureInfo("id-ID");
        var expText = d.Expired.HasValue ? d.Expired.Value.ToString("dd MMM yyyy", idCulture) : "Tidak dibatasi";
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

        var dlg = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Riwayat Loyalitas — {_previewItem.NamaPelanggan}",
            Content = panel,
            CloseButtonText = "Tutup"
        };
        await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg);
    }

    private async void ExtendExpiredSingle_Click(object sender, RoutedEventArgs e)
    {
        if (_previewItem is null || _api is null) return;
        await ExtendExpiredForCodesAsync([_previewItem.KodePelanggan], _previewItem.NamaPelanggan);
    }

    private async void BulkExtendExpired_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || _selectedCodes.Count == 0) return;
        await ExtendExpiredForCodesAsync(_selectedCodes.ToList(), $"{_selectedCodes.Count:N0} pelanggan");
    }

    private async Task ExtendExpiredForCodesAsync(List<string> codes, string label)
    {
        if (_api is null) return;
        var monthsBox = new ComboBox { Header = "Tambahan Masa Berlaku", SelectedIndex = 1, HorizontalAlignment = HorizontalAlignment.Stretch };
        monthsBox.Items.Add(new ComboBoxItem { Content = "+6 Bulan", Tag = "6" });
        monthsBox.Items.Add(new ComboBoxItem { Content = "+12 Bulan (1 Tahun)", Tag = "12" });
        monthsBox.Items.Add(new ComboBoxItem { Content = "+24 Bulan (2 Tahun)", Tag = "24" });
        var dlg = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Perpanjang Expired — {label}",
            Content = monthsBox,
            PrimaryButtonText = "Perpanjang",
            CloseButtonText = "Batal"
        };
        if (await CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<BackOffice.Core.Contracts.Services.IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
        {
            int months = int.TryParse((monthsBox.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var m) ? m : 12;
            var res = await _api.ExtendCustomerExpiredAsync(new ExtendExpiredRequest { Codes = codes, AddMonths = months });
            if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal memperpanjang masa berlaku."); return; }
            StatusChanged?.Invoke($"Masa berlaku {res.Data?.Affected ?? 0} pelanggan diperpanjang +{months} bulan (USR_LOG).");
            ClearSelectionInternal();
            await LoadAsync(_api, _searchQuery);
        }
    }

    private async void ResetPointsSingle_Click(object sender, RoutedEventArgs e)
    {
        if (_previewItem is null || _api is null) return;
        if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Reset Poin Pelanggan", $"Yakin mereset saldo poin {_previewItem.NamaPelanggan} ({_previewItem.Poin:N0} poin) menjadi 0?", 1, "Reset Poin")) return;
        var res = await _api.ResetCustomerPointsAsync(new ResetPointsRequest { Codes = [_previewItem.KodePelanggan], Alasan = "Reset manual dari detail pelanggan" });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal mereset poin pelanggan."); return; }
        StatusChanged?.Invoke($"Poin {_previewItem.KodePelanggan} direset ke 0 (USR_LOG).");
        await LoadAsync(_api, _searchQuery);
    }

    private async void BulkResetPoints_Click(object sender, RoutedEventArgs e)
    {
        if (_api is null || _selectedCodes.Count == 0) return;
        if (!await TypedConfirmDialog.ConfirmCountAsync(XamlRoot, "Reset Poin Pelanggan Massal", $"Yakin mereset saldo poin menjadi 0 untuk {_selectedCodes.Count:N0} pelanggan terpilih?", _selectedCodes.Count, "Reset Poin")) return;
        var res = await _api.ResetCustomerPointsAsync(new ResetPointsRequest { Codes = _selectedCodes.ToList(), Alasan = "Reset massal pelanggan" });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal mereset poin massal."); return; }
        StatusChanged?.Invoke($"Poin {res.Data?.Affected ?? 0} pelanggan direset ke 0 (USR_LOG).");
        ClearSelectionInternal();
        await LoadAsync(_api, _searchQuery);
    }
}

