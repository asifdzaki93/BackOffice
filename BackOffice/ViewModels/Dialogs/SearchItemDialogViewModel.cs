using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.ViewModels.Dialogs;

public sealed class SearchItemRowVm
{
    private static readonly CultureInfo Id = CultureInfo.GetCultureInfo("id-ID");

    public ScannedItemDto Dto { get; }
    public decimal QtyTerjual { get; }
    public bool PrioritizePurchasePrice { get; }

    public string NamaBarang => Dto.NamaBarang;
    public string KodeBarang => Dto.KodeBarang;
    public string Satuan => Dto.SatuanDasar;
    public string StokText => $"{Dto.StokAkhir:0.##}";
    public string HargaText => $"Rp {(PrioritizePurchasePrice ? Dto.HrgBeli : Dto.HrgJualDasar).ToString("N0", Id)}";
    public bool HasQtyTerjual => QtyTerjual > 0m;
    public string QtyTerjualBadge => $"Terjual {QtyTerjual:0.##}";

    public SearchItemRowVm(ScannedItemDto dto, decimal qtyTerjual = 0m, bool prioritizePurchasePrice = true)
    {
        Dto = dto;
        QtyTerjual = qtyTerjual;
        PrioritizePurchasePrice = prioritizePurchasePrice;
    }
}

public sealed record SearchItemUnitRowVm(string Label, string HargaText);

public sealed record SearchItemGudangRowVm(string KodeGudang, string StokText);

public sealed partial class SearchItemDialogViewModel : ObservableObject, IDisposable
{
    private static readonly CultureInfo Id = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _api;
    private readonly bool _prioritizePurchasePrice;
    private readonly CancellationTokenSource _dialogCts = new();
    private CancellationTokenSource? _searchCts;
    private CancellationTokenSource? _detailCts;
    private string? _filterSupplierCode;
    private string? _filterSupplierName;
    private bool _suppressSupplierFilterSearch;

    [ObservableProperty] private string _query = string.Empty;
    [ObservableProperty] private SearchItemRowVm? _selectedRow;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private bool _onlySelectedSupplier;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    [ObservableProperty] private string _listSectionHeader = "PRODUK TERLARIS (30 HARI TERAKHIR)";
    [ObservableProperty] private bool _hasSelection;
    [ObservableProperty] private string _previewTitle = "Pilih barang untuk melihat rincian";
    [ObservableProperty] private string _previewCodeMeta = "Gunakan panah ↑/↓ untuk navigasi cepat, Enter untuk memilih barang.";
    [ObservableProperty] private string _previewPrice = string.Empty;
    [ObservableProperty] private string _previewSecondaryPrice = string.Empty;
    [ObservableProperty] private bool _hasPreviewSecondaryPrice;
    [ObservableProperty] private string _previewStokText = "-";
    [ObservableProperty] private string _previewTerjualText = string.Empty;
    [ObservableProperty] private bool _hasPreviewTerjual;
    [ObservableProperty] private string? _productImageUrl;
    [ObservableProperty] private bool _hasProductImage;
    [ObservableProperty] private string _previewBarcodeText = string.Empty;
    [ObservableProperty] private bool _hasPreviewBarcode;
    [ObservableProperty] private string _previewHppText = string.Empty;
    [ObservableProperty] private bool _hasPreviewHpp;
    [ObservableProperty] private string _previewMinMaxText = "-";
    [ObservableProperty] private string _previewExpText = "-";
    [ObservableProperty] private string _previewLokasiText = string.Empty;
    [ObservableProperty] private bool _hasPreviewLokasi;
    [ObservableProperty] private bool _hasNoGudangRows = true;

    public string LastCompletedQuery { get; private set; } = "__UNSET__";

    public bool ConsignmentOnly { get; }
    public bool CanFilterBySupplier => ConsignmentOnly && !string.IsNullOrWhiteSpace(_filterSupplierCode);
    public string SupplierFilterLabel => string.IsNullOrWhiteSpace(_filterSupplierName) ? "Hanya pemasok terpilih" : $"Hanya {_filterSupplierName}";
    public string EmptyStateSubtitle => ConsignmentOnly
        ? "Belum ada produk konsinyasi yang cocok. Pastikan barang ditandai Konsinyasi di Master Barang."
        : "Coba kata kunci nama, kode, atau barcode lain.";
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public string PriceColumnHeader => _prioritizePurchasePrice ? "Harga Beli" : "Harga Jual";
    public string HeroPriceLabel => _prioritizePurchasePrice ? "HARGA BELI" : "HARGA JUAL";

    public ObservableCollection<SearchItemRowVm> Results { get; } = [];
    public ObservableCollection<SearchItemUnitRowVm> UnitRows { get; } = [];
    public ObservableCollection<SearchItemGudangRowVm> GudangRows { get; } = [];
    public ScannedItemDto? CommittedItem { get; private set; }

    public SearchItemDialogViewModel(
        IKasirApiClient api,
        bool prioritizePurchasePrice = true,
        bool consignmentOnly = false,
        string? filterSupplierCode = null,
        string? filterSupplierName = null)
    {
        _api = api;
        _prioritizePurchasePrice = prioritizePurchasePrice;
        ConsignmentOnly = consignmentOnly;
        _filterSupplierCode = string.IsNullOrWhiteSpace(filterSupplierCode) ? null : filterSupplierCode.Trim();
        _filterSupplierName = string.IsNullOrWhiteSpace(filterSupplierName) ? null : filterSupplierName.Trim();
        _listSectionHeader = consignmentOnly
            ? "PRODUK KONSINYASI TERLARIS (30 HARI TERAKHIR)"
            : "PRODUK TERLARIS (30 HARI TERAKHIR)";
    }

    partial void OnOnlySelectedSupplierChanged(bool value)
    {
        if (_suppressSupplierFilterSearch) return;
        _ = SearchAsync();
    }

    public void ResetForSession(string? initialQuery, string? supplierCode, string? supplierName)
    {
        CommittedItem = null;
        _filterSupplierCode = string.IsNullOrWhiteSpace(supplierCode) ? null : supplierCode.Trim();
        _filterSupplierName = string.IsNullOrWhiteSpace(supplierName) ? null : supplierName.Trim();
        _suppressSupplierFilterSearch = true;
        OnlySelectedSupplier = false;
        _suppressSupplierFilterSearch = false;
        LastCompletedQuery = "__UNSET__";
        Query = initialQuery?.Trim() ?? string.Empty;
        ErrorMessage = null;
        OnPropertyChanged(nameof(CanFilterBySupplier));
        OnPropertyChanged(nameof(SupplierFilterLabel));
    }

    private static string FormatRp(decimal v) => $"Rp {v.ToString("N0", Id)}";

    partial void OnSelectedRowChanged(SearchItemRowVm? value)
    {
        _detailCts?.Cancel();
        _detailCts?.Dispose();
        _detailCts = null;

        if (value is null)
        {
            HasSelection = false;
            PreviewTitle = "Pilih barang untuk melihat rincian";
            PreviewCodeMeta = "Gunakan panah ↑/↓ untuk navigasi cepat, Enter untuk memilih barang.";
            PreviewPrice = string.Empty;
            PreviewSecondaryPrice = string.Empty;
            HasPreviewSecondaryPrice = false;
            PreviewStokText = "-";
            PreviewTerjualText = string.Empty;
            HasPreviewTerjual = false;
            ProductImageUrl = null;
            HasProductImage = false;
            PreviewBarcodeText = string.Empty;
            HasPreviewBarcode = false;
            PreviewHppText = string.Empty;
            HasPreviewHpp = false;
            PreviewMinMaxText = "-";
            PreviewExpText = "-";
            PreviewLokasiText = string.Empty;
            HasPreviewLokasi = false;
            UnitRows.Clear();
            GudangRows.Clear();
            HasNoGudangRows = true;
            return;
        }

        var it = value.Dto;
        var primaryPrice = _prioritizePurchasePrice ? it.HrgBeli : it.HrgJualDasar;
        var secondary = _prioritizePurchasePrice && it.HrgJualDasar > 0m
            ? $"Harga Jual: {FormatRp(it.HrgJualDasar)}"
            : (!_prioritizePurchasePrice && it.HrgBeli > 0m
                ? $"Harga Beli: {FormatRp(it.HrgBeli)}"
                : string.Empty);

        HasSelection = true;
        PreviewTitle = it.NamaBarang;
        PreviewCodeMeta = $"Kode: {it.KodeBarang}  •  Satuan: {it.SatuanDasar}";
        PreviewPrice = $"{FormatRp(primaryPrice)} / {it.SatuanDasar}";
        PreviewSecondaryPrice = secondary;
        HasPreviewSecondaryPrice = !string.IsNullOrWhiteSpace(secondary);
        PreviewStokText = $"{it.StokAkhir:0.##} {it.SatuanDasar}";
        HasPreviewTerjual = value.QtyTerjual > 0m;
        PreviewTerjualText = HasPreviewTerjual ? $"Terjual {value.QtyTerjual:0.##} (30 hr)" : string.Empty;

        _ = LoadDetailAsync(it);
    }

    private async Task LoadDetailAsync(ScannedItemDto it)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(_dialogCts.Token);
        _detailCts = linked;
        try
        {
            var imgUrl = _api.GetItemImageUrl(it.KodeBarang);
            ProductImageUrl = imgUrl;
            HasProductImage = !string.IsNullOrWhiteSpace(imgUrl);

            PreviewBarcodeText = string.Empty;
            HasPreviewBarcode = false;
            PreviewHppText = string.Empty;
            HasPreviewHpp = false;
            PreviewMinMaxText = "-";
            PreviewExpText = "-";
            PreviewLokasiText = string.Empty;
            HasPreviewLokasi = false;

            UnitRows.Clear();
            var detailRes = await _api.GetItemDetailAsync(it.KodeBarang, linked.Token);
            if (linked.Token.IsCancellationRequested) return;

            if (detailRes.Success && detailRes.Data is not null)
            {
                var d = detailRes.Data;
                var barcode = TryReadJsonString(d.Item, "BARCODE", "barcode");
                if (!string.IsNullOrWhiteSpace(barcode))
                {
                    PreviewBarcodeText = $"Barcode: {barcode}";
                    HasPreviewBarcode = true;
                }

                var hpp = TryReadJsonDecimal(d.Item, "HPP", "hpp");
                if (hpp > 0m)
                {
                    PreviewHppText = $"HPP: {FormatRp(hpp)}";
                    HasPreviewHpp = true;
                }

                var stokMin = TryReadJsonDecimal(d.Item, "STOK_MIN", "stokMin");
                var stokMaks = TryReadJsonDecimal(d.Item, "STOK_MAKS", "stokMaks");
                PreviewMinMaxText = $"{stokMin:0.##} / {stokMaks:0.##}";

                var expRaw = TryReadJsonString(d.Item, "EXP_DATE", "expDate");
                if (!string.IsNullOrWhiteSpace(expRaw))
                {
                    var datePart = expRaw.Split('T')[0];
                    PreviewExpText = DateTime.TryParse(datePart, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
                        ? dt.ToString("dd/MM/yyyy")
                        : datePart;
                }

                var rak = TryReadJsonString(d.Item, "KODE_RAK", "kodeRak");
                var div = TryReadJsonString(d.Item, "DIVISI", "divisi");
                var kel = TryReadJsonString(d.Item, "KELOMPOK", "kelompok");
                var locParts = new List<string>();
                if (!string.IsNullOrWhiteSpace(rak)) locParts.Add($"Rak {rak}");
                if (!string.IsNullOrWhiteSpace(div) || !string.IsNullOrWhiteSpace(kel))
                    locParts.Add($"{div}/{kel}".Trim('/'));
                if (locParts.Count > 0)
                {
                    PreviewLokasiText = string.Join(" · ", locParts);
                    HasPreviewLokasi = true;
                }

                var baseSat = TryReadJsonString(d.Item, "SATUAN", "satuan");
                if (string.IsNullOrWhiteSpace(baseSat)) baseSat = it.SatuanDasar;
                var basePrice = TryReadJsonDecimal(d.Item, "HRG_JUAL", "hrgJual");
                if (basePrice <= 0m) basePrice = it.HrgJualDasar;
                UnitRows.Add(new SearchItemUnitRowVm(baseSat, FormatRp(basePrice)));

                foreach (var conv in d.KonversiSatuan)
                {
                    var sat = TryReadDictString(conv, "KODE_SATUAN", "kodeSatuan");
                    if (string.IsNullOrWhiteSpace(sat)) continue;
                    var jml = Math.Max(1m, TryReadDictDecimal(conv, "JML_KONVERSI", "jmlKonversi"));
                    var hrg = TryReadDictDecimal(conv, "HRG_PERSATUAN", "hrgPersatuan");
                    var label = jml > 1m ? $"{sat} ({jml:0.##})" : sat;
                    UnitRows.Add(new SearchItemUnitRowVm(label, FormatRp(hrg)));
                }
            }
            else
            {
                UnitRows.Add(new SearchItemUnitRowVm(it.SatuanDasar, FormatRp(it.HrgJualDasar)));
            }

            GudangRows.Clear();
            var gRes = await _api.GetRowsAsync($"/api/inventory/gudang-stock?q={Uri.EscapeDataString(it.KodeBarang)}&limit=100", linked.Token);
            if (linked.Token.IsCancellationRequested) return;

            if (gRes.Success && gRes.Data is not null)
            {
                foreach (var row in gRes.Data)
                {
                    var rowKode = ReadRowString(row, "KODE_BARANG", "kodeBarang", "");
                    if (!string.Equals(rowKode, it.KodeBarang, StringComparison.OrdinalIgnoreCase)) continue;
                    var gudang = ReadRowString(row, "KODE_GUDANG", "kodeGudang", "-");
                    var stok = ReadRowDecimal(row, "STOK_AKHIR", "stokAkhir");
                    GudangRows.Add(new SearchItemGudangRowVm(gudang, $"{stok:0.##}"));
                }
            }
            HasNoGudangRows = GudangRows.Count == 0;
        }
        catch (OperationCanceledException)
        {
            // Ignore cancellation when user moves selection or closes dialog
        }
        finally
        {
            if (_detailCts == linked)
                _detailCts = null;
        }
    }

    [RelayCommand]
    public async Task SearchAsync()
    {
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(_dialogCts.Token);
        _searchCts = linked;

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var trimmed = Query?.Trim() ?? string.Empty;
            var extraParams = string.Empty;
            if (ConsignmentOnly)
                extraParams += "&konsinyasi=1";
            if (CanFilterBySupplier && OnlySelectedSupplier && !string.IsNullOrWhiteSpace(_filterSupplierCode))
                extraParams += $"&pemasok={Uri.EscapeDataString(_filterSupplierCode)}";

            ApiResponse<List<DataRowItem>> res;
            if (string.IsNullOrEmpty(trimmed))
            {
                ListSectionHeader = ConsignmentOnly
                    ? "PRODUK KONSINYASI TERLARIS (30 HARI TERAKHIR)"
                    : "PRODUK TERLARIS (30 HARI TERAKHIR)";
                res = await _api.GetRowsAsync($"/api/pos/top-items?limit=45&days=30{extraParams}", linked.Token);
                if (!res.Success || res.Data is null || res.Data.Count == 0)
                    res = await _api.GetRowsAsync($"/api/master/items?limit=45{extraParams}", linked.Token);
            }
            else
            {
                ListSectionHeader = ConsignmentOnly
                    ? $"HASIL PENCARIAN KONSINYASI \"{trimmed}\""
                    : $"HASIL PENCARIAN \"{trimmed}\"";
                res = await _api.GetRowsAsync($"/api/master/items?limit=45&q={Uri.EscapeDataString(trimmed)}{extraParams}", linked.Token);
            }

            if (linked.Token.IsCancellationRequested) return;

            Results.Clear();
            if (res.Success && res.Data is not null)
            {
                foreach (var r in res.Data)
                {
                    var kd = ReadRowString(r, "KODE_BARANG", "kodeBarang", "");
                    if (string.IsNullOrWhiteSpace(kd)) continue;
                    var nm = ReadRowString(r, "NAMA_BARANG", "namaBarang", kd);
                    var sat = ReadRowString(r, "SATUAN", "satuan", "PCS");
                    var item = new ScannedItemDto
                    {
                        KodeBarang = kd,
                        NamaBarang = nm,
                        SatuanDasar = sat,
                        SatuanJual = sat,
                        HrgBeli = ReadRowDecimal(r, "HRG_BELI", "hrgBeli"),
                        HrgJualDasar = ReadRowDecimal(r, "HRG_JUAL", "hrgJual"),
                        StokAkhir = ReadRowDecimal(r, "STOK_AKHIR", "stokAkhir")
                    };
                    var qtyTerjual = ReadRowDecimal(r, "QTY_TERJUAL", "qtyTerjual");
                    Results.Add(new SearchItemRowVm(item, qtyTerjual, _prioritizePurchasePrice));
                }
            }
            else if (!res.Success && !string.IsNullOrWhiteSpace(res.Error))
            {
                ErrorMessage = res.Error;
            }

            IsEmpty = Results.Count == 0;
            LastCompletedQuery = trimmed;
            SelectedRow = Results.FirstOrDefault();
        }
        catch (OperationCanceledException)
        {
            // Ignore cancellation
        }
        finally
        {
            if (_searchCts == linked)
                _searchCts = null;
            IsBusy = false;
        }
    }

    public void CommitSelection()
    {
        if (SelectedRow is not null)
            CommittedItem = SelectedRow.Dto;
    }

    public void Dispose()
    {
        _dialogCts.Cancel();
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        _detailCts?.Cancel();
        _detailCts?.Dispose();
        _dialogCts.Dispose();
    }

    private static string ReadRowString(DataRowItem row, string primaryKey, string fallbackKey, string defaultValue)
    {
        var val = row.GetString(primaryKey, "");
        if (!string.IsNullOrWhiteSpace(val)) return val;
        val = row.GetString(fallbackKey, "");
        return string.IsNullOrWhiteSpace(val) ? defaultValue : val;
    }

    private static decimal ReadRowDecimal(DataRowItem row, string primaryKey, string fallbackKey)
    {
        var val = row.GetDecimal(primaryKey);
        return val != 0m ? val : row.GetDecimal(fallbackKey);
    }

    private static string TryReadJsonString(JsonElement obj, string primaryKey, string fallbackKey)
    {
        if (obj.ValueKind != JsonValueKind.Object) return string.Empty;
        foreach (var prop in obj.EnumerateObject())
        {
            if (prop.Name.Equals(primaryKey, StringComparison.OrdinalIgnoreCase) ||
                prop.Name.Equals(fallbackKey, StringComparison.OrdinalIgnoreCase))
            {
                return prop.Value.ValueKind switch
                {
                    JsonValueKind.String => prop.Value.GetString()?.Trim() ?? string.Empty,
                    JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
                    _ => prop.Value.ToString().Trim()
                };
            }
        }
        return string.Empty;
    }

    private static decimal TryReadJsonDecimal(JsonElement obj, string primaryKey, string fallbackKey)
    {
        if (obj.ValueKind != JsonValueKind.Object) return 0m;
        foreach (var prop in obj.EnumerateObject())
        {
            if (prop.Name.Equals(primaryKey, StringComparison.OrdinalIgnoreCase) ||
                prop.Name.Equals(fallbackKey, StringComparison.OrdinalIgnoreCase))
            {
                if (prop.Value.ValueKind == JsonValueKind.Number && prop.Value.TryGetDecimal(out var d))
                    return d;
                if (decimal.TryParse(prop.Value.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
                    return parsed;
                return 0m;
            }
        }
        return 0m;
    }

    private static string TryReadDictString(Dictionary<string, object?> dict, string primaryKey, string fallbackKey)
    {
        foreach (var kv in dict)
        {
            if (kv.Key.Equals(primaryKey, StringComparison.OrdinalIgnoreCase) ||
                kv.Key.Equals(fallbackKey, StringComparison.OrdinalIgnoreCase))
            {
                if (kv.Value is null) return string.Empty;
                if (kv.Value is JsonElement je)
                {
                    return je.ValueKind switch
                    {
                        JsonValueKind.String => je.GetString()?.Trim() ?? string.Empty,
                        JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
                        _ => je.ToString().Trim()
                    };
                }
                return kv.Value.ToString()?.Trim() ?? string.Empty;
            }
        }
        return string.Empty;
    }

    private static decimal TryReadDictDecimal(Dictionary<string, object?> dict, string primaryKey, string fallbackKey)
    {
        foreach (var kv in dict)
        {
            if (kv.Key.Equals(primaryKey, StringComparison.OrdinalIgnoreCase) ||
                kv.Key.Equals(fallbackKey, StringComparison.OrdinalIgnoreCase))
            {
                if (kv.Value is null) return 0m;
                if (kv.Value is JsonElement je)
                {
                    if (je.ValueKind == JsonValueKind.Number && je.TryGetDecimal(out var d))
                        return d;
                    return decimal.TryParse(je.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var p) ? p : 0m;
                }
                if (kv.Value is decimal dec) return dec;
                if (kv.Value is int i) return i;
                if (kv.Value is long l) return l;
                if (kv.Value is double dbl) return (decimal)dbl;
                return decimal.TryParse(kv.Value.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0m;
            }
        }
        return 0m;
    }
}

