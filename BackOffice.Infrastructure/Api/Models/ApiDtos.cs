using System.Text.Json;
using System.Text.Json.Serialization;

namespace BackOffice.Infrastructure.Api.Models;

public enum ApiErrorKind
{
    None,
    NetworkOffline,
    ApiUnreachable,
    DatabaseDisconnected,
    Unauthorized,
    ServerError
}

public sealed class ApiResponse<T>
{
    public bool Success { get; set; }
    public T? Data { get; set; }
    public PagedMeta? Meta { get; set; }
    public string? Error { get; set; }

    [JsonIgnore]
    public ApiErrorKind ErrorKind { get; set; } = ApiErrorKind.None;
}

public sealed class PagedMeta
{
    public int Total { get; set; }
    public int Page { get; set; }
    public int Limit { get; set; }
    public int TotalPages { get; set; }
    public bool HasMore { get; set; }

    // Summary fields for Sales
    public decimal TotalPenjualan { get; set; }
    public decimal TotalTunai { get; set; }
    public int CountTunai { get; set; }
    public decimal TotalNonTunai { get; set; }
    public int CountNonTunai { get; set; }
    public decimal TotalKredit { get; set; }
    public int CountKredit { get; set; }

    // Summary fields for Purchasing
    public int PoCount { get; set; }
    public int ReceivedCount { get; set; }
    public decimal TotalBeli { get; set; }
    public decimal TotalHutang { get; set; }

    // Summary fields for Reports
    public int Displayed { get; set; }
    public string? ReportTitle { get; set; }
    public string? Subtitle { get; set; }
    public string? Kpi1Title { get; set; }
    public string? Kpi1Value { get; set; }
    public string? Kpi1Sub { get; set; }
    public string? Kpi2Title { get; set; }
    public string? Kpi2Value { get; set; }
    public string? Kpi2Sub { get; set; }
    public string? Kpi3Title { get; set; }
    public string? Kpi3Value { get; set; }
    public string? Kpi3Sub { get; set; }
    public string? Kpi4Title { get; set; }
    public string? Kpi4Value { get; set; }
    public string? Kpi4Sub { get; set; }
    public double Kpi3Progress { get; set; }
    public bool ShowKpi3Progress { get; set; }
    public string? ChartTitle { get; set; }
    public string? ChartSubtitle { get; set; }
    public string? PrimarySeriesLabel { get; set; }
    public string? SecondarySeriesLabel { get; set; }
    public bool ShowLineSeries { get; set; } = true;
    public bool IsCurrencyChart { get; set; } = true;
    public string? BreakdownTitle { get; set; }
    public string? Footnote { get; set; }
    public string? CategoryPieTitle { get; set; }
    public List<ReportChartPointDto>? ChartPoints { get; set; }
    public List<ReportBreakdownDto>? Breakdowns { get; set; }
    public List<ReportPieSliceDto>? CategoryPie { get; set; }
}

public sealed class ReportChartPointDto
{
    public string Label { get; set; } = string.Empty;
    public decimal BarValue { get; set; }
    public decimal LineValue { get; set; }
}

public sealed class ReportBreakdownDto
{
    public string Name { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string AmountText { get; set; } = string.Empty;
    public string PercentText { get; set; } = string.Empty;
    public double ProgressPercent { get; set; }
}

public sealed class ReportPieSliceDto
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public string ValueText { get; set; } = string.Empty;
    public string PercentText { get; set; } = string.Empty;
    public double Percent { get; set; }
    public bool IsOther { get; set; }
}

// ==================== AUTH & APP ====================

public sealed class LoginRequest
{
    public string UsrId { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public sealed class LoginResponse
{
    public string Token { get; set; } = string.Empty;
    public UserInfoDto User { get; set; } = new();
    public List<UserMenuDto> Menus { get; set; } = [];
}

public sealed class UserInfoDto
{
    public string UsrId { get; set; } = string.Empty;
    public string KodeKaryawan { get; set; } = string.Empty;
    public string NamaKaryawan { get; set; } = string.Empty;
    public string UsrLevel { get; set; } = string.Empty;
}

public sealed class UserMenuDto
{
    public string IdMenu { get; set; } = string.Empty;
    public string? NamaMenu { get; set; }
    public string? Keterangan { get; set; }
    public int Tampil { get; set; }
}

public sealed class ChangePasswordRequest
{
    public string NewPassword { get; set; } = string.Empty;
}

public sealed class HealthResponse
{
    public string Status { get; set; } = string.Empty;
    public string? ApiVersion { get; set; }
    public bool TunnelEnabled { get; set; }
    public bool TunnelConnected { get; set; }
    public string? TunnelStatus { get; set; }
    public string? PublicUrl { get; set; }
    public string? FirebirdVersion { get; set; }
    public string? Database { get; set; }
    public JsonElement? ServerDate { get; set; }
}

public sealed class VerifySupervisorResponse
{
    public bool Authorized { get; set; }
    public bool Verified { get; set; }
    public string SupervisorId { get; set; } = string.Empty;
    public string SupervisorCode { get; set; } = string.Empty;
    public string SupervisorName { get; set; } = string.Empty;
    public string Level { get; set; } = string.Empty;
    public string? Message { get; set; }
}

public sealed class AppSettingsDto
{
    [JsonPropertyName("NAMA_PERUSAHAAN")]
    public string? NamaPerusahaan { get; set; }

    [JsonPropertyName("ALAMAT")]
    public string? Alamat { get; set; }

    [JsonPropertyName("TELP")]
    public string? Telp { get; set; }

    [JsonPropertyName("UPDATE_HRGJUAL")]
    public int UpdateHrgJual { get; set; }
}

// ==================== DASHBOARD & REPORTS ====================

public sealed class DashboardSummaryDto
{
    public string Tanggal { get; set; } = string.Empty;
    public int TotalTransaksiHariIni { get; set; }
    public decimal OmzetHariIni { get; set; }
    public decimal LabaKotorHariIni { get; set; }
    public int TotalBarangAktif { get; set; }
    public int BarangStokMinimum { get; set; }
    public decimal TotalPiutang { get; set; }
    public decimal TotalHutang { get; set; }
}

// ==================== MASTER DATA ====================

public sealed class ItemDto
{
    private static readonly System.Globalization.CultureInfo IdCulture = System.Globalization.CultureInfo.GetCultureInfo("id-ID");

    [JsonPropertyName("BID")]
    public int Bid { get; set; }

    [JsonPropertyName("KODE_BARANG")]
    public string KodeBarang { get; set; } = string.Empty;

    [JsonPropertyName("KODE_CARI")]
    public string? KodeCari { get; set; }

    [JsonPropertyName("BARCODE")]
    public string? Barcode { get; set; }

    [JsonPropertyName("BARCODE2")]
    public string? Barcode2 { get; set; }

    [JsonPropertyName("NAMA_BARANG")]
    public string NamaBarang { get; set; } = string.Empty;

    [JsonPropertyName("ALIAS")]
    public string? Alias { get; set; }

    [JsonPropertyName("SATUAN")]
    public string? Satuan { get; set; }

    [JsonPropertyName("DIVISI")]
    public string? Divisi { get; set; }

    [JsonPropertyName("KELOMPOK")]
    public string? Kelompok { get; set; }

    [JsonPropertyName("PEMASOK")]
    public string? Pemasok { get; set; }

    [JsonPropertyName("KODE_RAK")]
    public string? KodeRak { get; set; }

    [JsonPropertyName("JENIS")]
    public string? Jenis { get; set; } = "Barang";

    [JsonPropertyName("THN_PRODUKSI")]
    public string? ThnProduksi { get; set; }

    [JsonPropertyName("STOK_MIN")]
    public decimal StokMin { get; set; }

    [JsonPropertyName("STOK_MAKS")]
    public decimal StokMaks { get; set; }

    [JsonPropertyName("JML_REORDER")]
    public decimal JmlReorder { get; set; }

    [JsonPropertyName("STOK_AWAL")]
    public decimal StokAwal { get; set; }

    [JsonPropertyName("STOK_MASUK")]
    public decimal StokMasuk { get; set; }

    [JsonPropertyName("STOK_KELUAR")]
    public decimal StokKeluar { get; set; }

    [JsonPropertyName("STOK_OPNAME")]
    public decimal StokOpname { get; set; }

    [JsonPropertyName("STOK_AKHIR")]
    public decimal StokAkhir { get; set; }

    [JsonPropertyName("HRG_BELI")]
    public decimal HrgBeli { get; set; }

    [JsonPropertyName("MARGIN")]
    public decimal Margin { get; set; }

    [JsonPropertyName("HRG_JUAL")]
    public decimal HrgJual { get; set; }

    [JsonPropertyName("HPP")]
    public decimal Hpp { get; set; }

    [JsonPropertyName("HRGTINGKAT1")]
    public decimal HrgTingkat1 { get; set; }

    [JsonPropertyName("NILAI_STOK")]
    public decimal NilaiStok { get; set; }

    [JsonPropertyName("CEKFISIK")]
    public int CekFisik { get; set; }

    [JsonPropertyName("DPT_VOUCHER")]
    public int DptVoucher { get; set; }

    [JsonPropertyName("STPOIN")]
    public int StPoin { get; set; }

    [JsonPropertyName("POIN")]
    public int Poin { get; set; }

    [JsonPropertyName("POIN_PENUKARAN")]
    public int PoinPenukaran { get; set; }

    [JsonPropertyName("KOMISI")]
    public int Komisi { get; set; }

    [JsonPropertyName("KONSINYASI")]
    public int Konsinyasi { get; set; }

    [JsonPropertyName("KETERANGAN")]
    public string? Keterangan { get; set; }

    [JsonPropertyName("TGL_BELI_AKHIR")]
    public DateTime? TglBeliAkhir { get; set; }

    [JsonPropertyName("TGL_JUAL_AKHIR")]
    public DateTime? TglJualAkhir { get; set; }

    [JsonPropertyName("AKTIF")]
    public int Aktif { get; set; } = 1;

    [JsonPropertyName("GAMBAR")]
    public string? Gambar { get; set; }

    [JsonPropertyName("EXP_DATE")]
    public DateTime? ExpDate { get; set; }

    public string StatusText => Aktif == 1 ? "Aktif" : "Nonaktif";
    public string JenisText => string.IsNullOrWhiteSpace(Jenis) ? "Barang" : Jenis;
    public string StokText => StokAkhir.ToString("N0", IdCulture);
    public string HrgBeliText => $"Rp {HrgBeli.ToString("N0", IdCulture)}";
    public string HrgJualText => $"Rp {HrgJual.ToString("N0", IdCulture)}";
    public string HppText => $"Rp {(Hpp > 0 ? Hpp : HrgBeli).ToString("N0", IdCulture)}";
    public string NilaiStokText => $"Rp {NilaiStok.ToString("N0", IdCulture)}";
    public string MarginText => $"{Margin.ToString("N1", IdCulture)}%";
    public string LabaText => $"Rp {(HrgJual - HrgBeli).ToString("N0", IdCulture)}";
}

public sealed class ItemDetailResponse
{
    public JsonElement Item { get; set; }
    public List<Dictionary<string, object?>> KonversiSatuan { get; set; } = [];
    public List<Dictionary<string, object?>> BundleComponents { get; set; } = [];
    public List<Dictionary<string, object?>> ActivePromos { get; set; } = [];
}

public sealed class UpsertItemRequest
{
    public string KodeBarang { get; set; } = string.Empty;
    public string? KodeCari { get; set; }
    public string? NamaBarang { get; set; }
    public string? Alias { get; set; }
    public string? Barcode { get; set; }
    public string? Barcode2 { get; set; }
    public string? Satuan { get; set; }
    public string? Divisi { get; set; }
    public string? Kelompok { get; set; }
    public string? Pemasok { get; set; }
    public string? KodeRak { get; set; }
    public string? Jenis { get; set; } = "Barang";
    public string? ThnProduksi { get; set; }
    public decimal JmlReorder { get; set; }
    public decimal HrgBeli { get; set; }
    public decimal? Margin { get; set; }
    public decimal HrgJual { get; set; }
    public decimal? Hpp { get; set; }
    public decimal StokMin { get; set; }
    public decimal StokMaks { get; set; }
    public string? Exp { get; set; }
    public string? Keterangan { get; set; }
    public int CekFisik { get; set; }
    public int DptVoucher { get; set; } = 1;
    public int StPoin { get; set; }
    public int Poin { get; set; }
    public int PoinPenukaran { get; set; }
    public int Komisi { get; set; }
    public int Konsinyasi { get; set; }
    public int Aktif { get; set; } = 1;
    public ItemPricingRequest? Pricing { get; set; }
    public List<UnitConversionRequest>? Units { get; set; }
    public List<BundleComponentRequest>? BundleComponents { get; set; }
}

public sealed class ItemPricingRequest
{
    public decimal Margin1 { get; set; }
    public decimal Margin2 { get; set; }
    public decimal Margin3 { get; set; }
    public decimal Margin4 { get; set; }
    public decimal Margin5 { get; set; }
    public decimal LevelHrg1 { get; set; }
    public decimal LevelHrg2 { get; set; }
    public decimal LevelHrg3 { get; set; }
    public decimal LevelHrg4 { get; set; }
    public decimal LevelHrg5 { get; set; }
    public decimal HrgTingkat1Min { get; set; }
    public decimal HrgTingkat1Max { get; set; }
    public decimal HrgTingkat1 { get; set; }
    public decimal HrgTingkat2Min { get; set; }
    public decimal HrgTingkat2Max { get; set; }
    public decimal HrgTingkat2 { get; set; }
    public decimal HrgTingkat3Min { get; set; }
    public decimal HrgTingkat3Max { get; set; }
    public decimal HrgTingkat3 { get; set; }
    public decimal HrgTingkat4Min { get; set; }
    public decimal HrgTingkat4Max { get; set; }
    public decimal HrgTingkat4 { get; set; }
    public decimal HrgTingkat5Min { get; set; }
    public decimal HrgTingkat5Max { get; set; }
    public decimal HrgTingkat5 { get; set; }
}

public sealed class NextPluDto
{
    public string KodeBarang { get; set; } = string.Empty;
    public string KodeCari { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public string Divisi { get; set; } = string.Empty;
    public string Kelompok { get; set; } = string.Empty;
}

public sealed class ItemsSummaryDto
{
    public int TotalSku { get; set; }
    public int TotalAktif { get; set; }
    public int LowStockCount { get; set; }
    public int ZeroStockCount { get; set; }
    public int KonsinyasiCount { get; set; }
    public decimal TotalAssetHpp { get; set; }
    public decimal TotalAssetBeli { get; set; }
    public decimal TotalAssetPositiveHpp { get; set; }
}

public sealed class LookupRefDto
{
    public string Kode { get; set; } = string.Empty;
    public string Nama { get; set; } = string.Empty;
    public string? ParentKode { get; set; }
}

public sealed class MasterEnumsDto
{
    public List<string> PaymentMethods { get; set; } = [];
    public List<string> PurchaseTerms { get; set; } = [];
    public List<string> MemberLevels { get; set; } = [];
    public List<string> ItemTypes { get; set; } = [];
    public List<string> Positions { get; set; } = [];
    public List<string> Shifts { get; set; } = [];
    public List<string> CashTypes { get; set; } = [];
    public List<string> PettyCashGroups { get; set; } = [];
    public List<string> CashGroups { get; set; } = [];
    public List<string> UserLevels { get; set; } = [];
}

public sealed class MasterLookupsDto
{
    public List<LookupRefDto> Divisions { get; set; } = [];
    public List<LookupRefDto> Groups { get; set; } = [];
    public List<LookupRefDto> Units { get; set; } = [];
    public List<LookupRefDto> Racks { get; set; } = [];
    public List<LookupRefDto> Suppliers { get; set; } = [];
    public MasterEnumsDto? Enums { get; set; }
    public int BarcodeSameAsCode { get; set; } = 1;
    public DateTime CatalogTimestampUtc { get; set; }
}

public sealed class ScannedItemDto
{
    public string KodeBarang { get; set; } = string.Empty;
    public string NamaBarang { get; set; } = string.Empty;
    public string MatchedCode { get; set; } = string.Empty;
    public string MatchSource { get; set; } = string.Empty;
    public string SatuanDasar { get; set; } = string.Empty;
    public string SatuanJual { get; set; } = string.Empty;
    public int JmlKonversi { get; set; } = 1;
    public decimal HrgBeli { get; set; }
    public decimal HrgJualDasar { get; set; }
    public decimal HrgJualSatuan { get; set; }
    public decimal StokAkhir { get; set; }
    public int Aktif { get; set; } = 1;
    public int Konsinyasi { get; set; }
    public string? Pemasok { get; set; }
    public string? Gambar { get; set; }
    public List<PriceLevelDto>? Levels { get; set; }
    public List<PriceTierDto>? Tiers { get; set; }
}

public sealed class PriceLevelDto
{
    public int Level { get; set; }
    public decimal Harga { get; set; }
    public decimal MinQty { get; set; }
}

public sealed class PriceTierDto
{
    public decimal QtyDari { get; set; }
    public decimal QtySampai { get; set; }
    public decimal Harga { get; set; }
}

public sealed class UnitConversionRequest
{
    public string KodeSatuan { get; set; } = string.Empty;
    public int JmlKonversi { get; set; } = 1;
    public decimal HrgPersatuan { get; set; }
    public string? SBarcode { get; set; }
}

public sealed class BundleComponentRequest
{
    public string KodeBarang { get; set; } = string.Empty;
    public decimal Jml { get; set; } = 1;
}

// ==================== SALES & RECEIVABLES ====================

public sealed class InstallmentPayRequest
{
    public int SetoranKe { get; set; } = 1;
    public decimal JmlBayar { get; set; }
    public decimal Potongan { get; set; }
    public decimal Denda { get; set; }
    public string? CaraBayar { get; set; }
    public DateTime? TglBayar { get; set; }
    public string? KodeBank { get; set; }
    public string? NoRef { get; set; }
    public string? Keterangan { get; set; }
    public bool AutoPostToCashBook { get; set; } = true;
    public string? CashBookGroup { get; set; }
}

// ==================== PURCHASING & GIRO ====================

public sealed class CreatePurchaseRequest
{
    public string KodePemasok { get; set; } = string.Empty;
    public string? NoFaktur { get; set; }
    public string CaraBayar { get; set; } = "Tunai";
    public string? Keterangan { get; set; }
    public string? KodeGudang { get; set; }
    public decimal Potongan { get; set; }
    public decimal BiayaLain { get; set; }
    public decimal JmlBayar { get; set; }
    public int JmlCicilan { get; set; }
    public string? JenisCicilan { get; set; } = "Bulanan";
    public DateTime? TglJatuhTempo { get; set; }
    public string? KodeBank { get; set; }
    public string? NoRef { get; set; }
    public decimal BiayaAdminPersen { get; set; }
    public decimal BiayaAdmin { get; set; }
    public string? NoBg { get; set; }
    public decimal JmlBg { get; set; }
    public DateTime? TglBg { get; set; }
    public bool IsOrderOnly { get; set; }
    public List<PurchaseItemRequest> Items { get; set; } = [];
}

public sealed class PurchaseItemRequest
{
    public string KodeBarang { get; set; } = string.Empty;
    public decimal Qty { get; set; }
    public decimal HargaBeli { get; set; }
    public decimal? HargaJual { get; set; }
    public decimal Diskon { get; set; }
    public DateTime? ExpDate { get; set; }
}

public sealed class SaleReturnRequest
{
    public string NoRefPenjualan { get; set; } = string.Empty;
    public string? KodeGudang { get; set; }
    public string? MetodeRefund { get; set; }
    public DateTime? TglRetur { get; set; }
    public string? Keterangan { get; set; }
    public List<QtyItemRequest> Items { get; set; } = [];
}

public sealed class PurchaseReturnRequest
{
    public string NoRefPembelian { get; set; } = string.Empty;
    public string? KodeGudang { get; set; }
    public string? MetodePenyelesaian { get; set; }
    public DateTime? TglRetur { get; set; }
    public string? Keterangan { get; set; }
    public List<QtyItemRequest> Items { get; set; } = [];
}

public sealed class QtyItemRequest
{
    public string KodeBarang { get; set; } = string.Empty;
    public decimal Qty { get; set; }
    public int? Urutan { get; set; }
    public string? SatuanJual { get; set; }
}

public sealed class ReceiveOrderRequest
{
    public string? KodeGudang { get; set; }
    public string? NoFaktur { get; set; }
    public string? CaraBayar { get; set; }
    public decimal? Potongan { get; set; }
    public decimal? BiayaLain { get; set; }
    public decimal? JmlBayar { get; set; }
    public int? JmlCicilan { get; set; }
    public string? JenisCicilan { get; set; } = "Bulanan";
    public DateTime? TglJatuhTempo { get; set; }
    public string? KodeBank { get; set; }
    public string? NoRef { get; set; }
    public decimal BiayaAdminPersen { get; set; }
    public decimal BiayaAdmin { get; set; }
    public string? NoBg { get; set; }
    public decimal JmlBg { get; set; }
    public DateTime? TglBg { get; set; }
    public string? Catatan { get; set; }
    public List<PurchaseItemRequest>? Items { get; set; }
}

public sealed class BatchReceivablePayItemDto
{
    public string Notrans { get; set; } = string.Empty;
    public int SetoranKe { get; set; } = 1;
    public decimal JmlBayar { get; set; }
    public decimal Potongan { get; set; }
    public decimal Denda { get; set; }
    public string? CaraBayar { get; set; }
    public DateTime? TglBayar { get; set; }
    public string? KodeBank { get; set; }
    public string? NoRef { get; set; }
    public string? Keterangan { get; set; }
}

public sealed class BatchReceivablePayRequestDto
{
    public List<BatchReceivablePayItemDto> Items { get; set; } = [];
    public bool AutoPostToCashBook { get; set; } = true;
    public string? CashBookGroup { get; set; }
}

public sealed class GiroClearRequestDto
{
    public DateTime? TglCair { get; set; }
    public bool AutoPostToCashBook { get; set; } = true;
    public string CashBookGroup { get; set; } = "Bank";
    public string? Catatan { get; set; }
}

public sealed class GiroRequest
{
    public string NoBg { get; set; } = string.Empty;
    public decimal JmlBg { get; set; }
    public DateTime JatuhTempo { get; set; } = DateTime.Today.AddDays(30);
    public string? NoRef { get; set; }
    public string? Keterangan { get; set; }
}

// ==================== INVENTORY, PROMO & VOUCHER ====================

public sealed class StockAdjustmentRequest
{
    public string? KodeGudang { get; set; }
    public string? Keterangan { get; set; }
    public List<StockAdjustmentItem> Items { get; set; } = [];
}

public sealed class StockAdjustmentItem
{
    public string KodeBarang { get; set; } = string.Empty;
    public decimal StokFisik { get; set; }
}

public sealed class WarehouseMutationRequest
{
    public string GudangAsal { get; set; } = string.Empty;
    public string GudangTujuan { get; set; } = string.Empty;
    public List<QtyItemRequest> Items { get; set; } = [];
}

public sealed class BranchMutationRequest
{
    public string Jenis { get; set; } = "Mutasi Keluar";
    public string KodeGudang { get; set; } = "GD01";
    public string CabangAsal { get; set; } = string.Empty;
    public string CabangTujuan { get; set; } = string.Empty;
    public string? Catatan { get; set; }
    public string? KodeReferensi { get; set; }
    public List<QtyItemRequest> Items { get; set; } = [];
}

public sealed class PromoQtyRequest
{
    public string KodeBarang { get; set; } = string.Empty;
    public string Operator { get; set; } = ">=";
    public decimal Jumlah { get; set; }
    public string JenisDiskon { get; set; } = "PERSENTASE";
    public decimal PotonganRp { get; set; }
    public string PotonganPersen { get; set; } = "0";
    public decimal HargaSatuan { get; set; }
    public string JenisPeriode { get; set; } = "Per Tanggal";
    public DateTime DariTgl { get; set; } = DateTime.Today;
    public DateTime SampaiTgl { get; set; } = DateTime.Today.AddDays(30);
    public string DariJam { get; set; } = "00:00:00";
    public string SampaiJam { get; set; } = "23:59:59";
    public int Status { get; set; } = 1;
}

public sealed class VoucherRequest
{
    public string KodeVoucher { get; set; } = string.Empty;
    public decimal Nilai { get; set; }
    public DateTime TglMulai { get; set; } = DateTime.Today;
    public DateTime TglAkhir { get; set; } = DateTime.Today.AddDays(30);
    public int Jml { get; set; } = 1;
    public int Status { get; set; } = 1;
}

// ==================== CASH, SHIFT & DEPOSIT ====================

public sealed class PettyCashRequest
{
    public string Kelompok { get; set; } = "Kantor";
    public string Jenis { get; set; } = "Masuk";
    public string Keterangan { get; set; } = string.Empty;
    public decimal Nominal { get; set; }
    public DateTime? Tgl { get; set; }
    public string? NoInvoice { get; set; }
    public string? JenisBiaya { get; set; }
    public string? JenisNeraca { get; set; }
    public string? KodePemasok { get; set; }
}

public sealed class PettyCashUpdateRequestDto
{
    public string Kelompok { get; set; } = "Kantor";
    public string Jenis { get; set; } = "Masuk";
    public string Keterangan { get; set; } = string.Empty;
    public decimal Nominal { get; set; }
    public DateTime? Tgl { get; set; }
    public string? NoInvoice { get; set; }
    public string? JenisBiaya { get; set; }
    public string? JenisNeraca { get; set; }
    public string? KodePemasok { get; set; }
    public string Alasan { get; set; } = string.Empty;
}

public sealed class CashTransferRequestDto
{
    public string FromKelompok { get; set; } = "Kantor";
    public string ToKelompok { get; set; } = "Bank";
    public decimal Nominal { get; set; }
    public string? Keterangan { get; set; }
    public DateTime? Tgl { get; set; }
}

public sealed class OpenShiftRequestDto
{
    public decimal SaldoAwal { get; set; }
    public string? Keterangan { get; set; }
}

public sealed class SetoranKasirRequest
{
    public string? Notrans { get; set; }
    public decimal SaldoAwal { get; set; }
    public decimal JmlSetor { get; set; }
    public decimal JmlTransTunai { get; set; }
    public string? Catatan { get; set; }
    public string? Keterangan { get; set; }
    public List<SetoranDenomItem> Denominations { get; set; } = [];
}

public sealed class SetoranDenomItem
{
    public string Jenis { get; set; } = "KERTAS";
    public decimal Nominal { get; set; }
    public int Jml { get; set; }
    public string? Keterangan { get; set; }
}

public sealed class AiConfigMaskedDto
{
    public bool Enabled { get; set; }
    public string SumopodBaseUrl { get; set; } = "https://ai.sumopod.com";
    public string SumopodModel { get; set; } = "gpt-4o-mini";
    public string SumopodVisionModel { get; set; } = "gpt-4o-mini";
    public bool HasSumopodKey { get; set; }
    public string SumopodKeyMasked { get; set; } = string.Empty;
    public bool HasTavilyKey { get; set; }
    public string TavilyKeyMasked { get; set; } = string.Empty;
}

public sealed class UpdateAiConfigDto
{
    public bool Enabled { get; set; }
    public string? SumopodBaseUrl { get; set; }
    public string? SumopodModel { get; set; }
    public string? SumopodVisionModel { get; set; }
    public string? SumopodApiKey { get; set; }
    public string? TavilyApiKey { get; set; }
    public bool ClearSumopodKey { get; set; }
    public bool ClearTavilyKey { get; set; }
}

public sealed class AiStatusDto
{
    public bool Enabled { get; set; }
    public bool HasSumopodKey { get; set; }
    public bool HasTavilyKey { get; set; }
    public string SumopodModel { get; set; } = string.Empty;
    public string SumopodVisionModel { get; set; } = string.Empty;
}

public sealed class AnalystHistoryTurnDto
{
    public string Role { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
}

public sealed class AnalystKpiDto
{
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Tone { get; set; } = "neutral";
}

public sealed class AnalystAuditMetaDto
{
    public string Period { get; set; } = string.Empty;
    public string ActiveFilters { get; set; } = string.Empty;
    public int SampleSizeN { get; set; }
}

public sealed class AnalystTableRowDto
{
    public List<string> Cells { get; set; } = [];
    public string BadgeTone { get; set; } = "neutral";
}

public sealed class AnalystSuggestedPoLineDto
{
    public string ItemId { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public int Qty { get; set; }
    public string Unit { get; set; } = "PCS";
    public decimal EstimatedUnitCost { get; set; }
}

public sealed class AnalystActionLinkDto
{
    public string Label { get; set; } = string.Empty;
    public string TargetRoute { get; set; } = string.Empty;
    public string? SubTarget { get; set; }
    public string? Glyph { get; set; }
}

public sealed class AnalystStructuredCardDto
{
    public string Title { get; set; } = string.Empty;
    public string ModeLabel { get; set; } = "Siap";
    public bool IsOfflineFallback { get; set; }
    public bool IsMutationRefused { get; set; }
    public List<string> DataQualityAlerts { get; set; } = [];
    public List<AnalystKpiDto> Kpis { get; set; } = [];
    public AnalystAuditMetaDto? AuditMeta { get; set; }
    public string VerifiedFacts { get; set; } = string.Empty;
    public string EstimatesAndProjections { get; set; } = string.Empty;
    public List<string> TableHeaders { get; set; } = [];
    public List<AnalystTableRowDto> TableRows { get; set; } = [];
    public string Recommendation { get; set; } = string.Empty;
    public string SuggestedPoSupplier { get; set; } = string.Empty;
    public List<AnalystSuggestedPoLineDto> SuggestedPoLines { get; set; } = [];
    public bool ShowOpnameAction { get; set; }
    public List<string> ToolsUsed { get; set; } = [];
    public List<AnalystActionLinkDto> SuggestedActions { get; set; } = [];
}

public sealed class AnalystPageContextDto
{
    public string PageKey { get; set; } = string.Empty;
    public string PageTitle { get; set; } = string.Empty;
    public string? ActiveTab { get; set; }
    public string? ActiveFilters { get; set; }
    public List<string> KpiSummary { get; set; } = [];
    public string? SelectedEntitySummary { get; set; }
    public List<string> VisibleRowsSample { get; set; } = [];
    public string? ReportKey { get; set; }
    public string? DateFrom { get; set; }
    public string? DateTo { get; set; }
    public string? DocumentType { get; set; }
    public string? DocumentRef { get; set; }
}

public sealed class AiAnalystChatRequestDto
{
    public string Message { get; set; } = string.Empty;
    public bool IncludeWebSearch { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int PeriodDays { get; set; } = 30;
    public string? Warehouse { get; set; }
    public int LeadTimeDays { get; set; } = 5;
    public List<AnalystHistoryTurnDto>? History { get; set; }
    public AnalystPageContextDto? PageContext { get; set; }
}

public sealed class AiAnalystChatResponseDto
{
    public string Answer { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public bool UsedStoreContext { get; set; }
    public bool UsedWebSearch { get; set; }
    public List<string> Sources { get; set; } = [];
    public AnalystStructuredCardDto? Card { get; set; }
    public List<string> ToolsUsed { get; set; } = [];
    public bool IsOfflineFallback { get; set; }
}

public sealed class ReceiptItemCandidateDto
{
    public string KodeBarang { get; set; } = string.Empty;
    public string NamaBarang { get; set; } = string.Empty;
    public string Satuan { get; set; } = "PCS";
    public decimal HrgBeli { get; set; }
    public decimal HrgJual { get; set; }
    public int Score { get; set; }
}

public sealed class ReceiptSupplierCandidateDto
{
    public string KodePemasok { get; set; } = string.Empty;
    public string NamaPemasok { get; set; } = string.Empty;
    public int Score { get; set; }
}

public sealed class ReceiptDivisionOptionDto
{
    public string KodeDivisi { get; set; } = string.Empty;
    public string NamaDivisi { get; set; } = string.Empty;
}

public sealed class ReceiptGroupOptionDto
{
    public string KodeKelompok { get; set; } = string.Empty;
    public string NamaKelompok { get; set; } = string.Empty;
    public string KodeDivisi { get; set; } = string.Empty;
}

public sealed class ReceiptParsedItemDto
{
    public string RawName { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public decimal Qty { get; set; }
    public string Unit { get; set; } = "PCS";
    public decimal UnitPrice { get; set; }
    public decimal DiscPercent { get; set; }
    public decimal DiscountRp { get; set; }
    public decimal Subtotal { get; set; }
    public string? MatchedKodeBarang { get; set; }
    public string? MatchedNamaBarang { get; set; }
    public decimal? CurrentHrgBeli { get; set; }
    public decimal? CurrentHrgJual { get; set; }
    public bool IsNewItem { get; set; }
    public string MatchStatus { get; set; } = "new";
    public int MatchScore { get; set; }
    public List<ReceiptItemCandidateDto>? Candidates { get; set; }
    public string? MatchedKodeDivisi { get; set; }
    public string? MatchedKodeKelompok { get; set; }
    public string? MatchedNamaKelompok { get; set; }
    public string? SuggestedGroupName { get; set; }
    public bool IsNewGroup { get; set; }
}

public sealed class ReceiptParseResponseDto
{
    public string? SupplierName { get; set; }
    public string? SupplierAddress { get; set; }
    public string? SupplierPhone { get; set; }
    public string? MatchedKodePemasok { get; set; }
    public string? MatchedNamaPemasok { get; set; }
    public bool IsNewSupplier { get; set; }
    public int SupplierMatchScore { get; set; }
    public List<ReceiptSupplierCandidateDto>? SupplierCandidates { get; set; }
    public string? InvoiceNumber { get; set; }
    public string? InvoiceDate { get; set; }
    public string? CaraBayar { get; set; }
    public decimal BiayaLain { get; set; }
    public decimal Bayar { get; set; }
    public string? JatuhTempo { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public string RawJson { get; set; } = string.Empty;
    public List<ReceiptParsedItemDto> Items { get; set; } = [];
    public List<ReceiptDivisionOptionDto>? AvailableDivisions { get; set; }
    public List<ReceiptGroupOptionDto>? AvailableGroups { get; set; }
}

public sealed class EnsureReceiptNewItemRequestDto
{
    public string TempId { get; set; } = string.Empty;
    public string NamaBarang { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public string? Satuan { get; set; }
    public decimal HrgBeli { get; set; }
    public decimal? HrgJual { get; set; }
    public string? KodeDivisi { get; set; }
    public string? KodeKelompok { get; set; }
    public bool CreateGroup { get; set; }
    public string? NewGroupName { get; set; }
    public int Konsinyasi { get; set; }
}

public sealed class EnsureReceiptCreatedGroupDto
{
    public string KodeKelompok { get; set; } = string.Empty;
    public string NamaKelompok { get; set; } = string.Empty;
    public string KodeDivisi { get; set; } = string.Empty;
}

public sealed class EnsureReceiptMastersRequestDto
{
    public bool CreateSupplier { get; set; }
    public string? SupplierName { get; set; }
    public string? SupplierAddress { get; set; }
    public string? SupplierPhone { get; set; }
    public string? ExistingKodePemasok { get; set; }
    public List<EnsureReceiptNewItemRequestDto> NewItems { get; set; } = [];
}

public sealed class EnsureReceiptCreatedItemDto
{
    public string TempId { get; set; } = string.Empty;
    public string KodeBarang { get; set; } = string.Empty;
    public string NamaBarang { get; set; } = string.Empty;
    public decimal HrgBeli { get; set; }
    public decimal HrgJual { get; set; }
    public string Satuan { get; set; } = "PCS";
    public string KodeDivisi { get; set; } = string.Empty;
    public string KodeKelompok { get; set; } = string.Empty;
    public string NamaKelompok { get; set; } = string.Empty;
}

public sealed class EnsureReceiptMastersResponseDto
{
    public string? KodePemasok { get; set; }
    public string? NamaPemasok { get; set; }
    public bool SupplierCreated { get; set; }
    public List<EnsureReceiptCreatedItemDto> CreatedItems { get; set; } = [];
    public List<EnsureReceiptCreatedGroupDto>? CreatedGroups { get; set; }
}

// ==================== ADMIN ====================

public sealed class UserCreateUpdateRequest
{
    public string KodeKaryawan { get; set; } = string.Empty;
    public string UsrId { get; set; } = string.Empty;
    public string NamaKaryawan { get; set; } = string.Empty;
    public string UsrLevel { get; set; } = "Kasir";
    public int Aktif { get; set; } = 1;
    public string? ApiPassword { get; set; }
}

public sealed class UserMenuPermissionItem
{
    public string IdMenu { get; set; } = string.Empty;
    public int Tampil { get; set; }
}

public sealed class UpdateAppSettingsRequest
{
    public string? NamaPerusahaan { get; set; }
    public string? Alamat { get; set; }
    public string? Telp { get; set; }
    public int UpdateHrgJual { get; set; }
}

// ==================== GENERIC ROW HELPER ====================

public sealed class DataRowItem
{
    public Dictionary<string, JsonElement> Fields { get; }

    public DataRowItem(Dictionary<string, JsonElement> fields)
    {
        Fields = new Dictionary<string, JsonElement>(fields, StringComparer.OrdinalIgnoreCase);
    }

    public string GetString(string key, string fallback = "-")
    {
        if (!Fields.TryGetValue(key, out var val) || val.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return fallback;
        return val.ValueKind == JsonValueKind.String ? (val.GetString()?.Trim() ?? fallback) : val.ToString();
    }

    public decimal GetDecimal(string key)
    {
        if (!Fields.TryGetValue(key, out var val) || val.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return 0m;
        if (val.ValueKind == JsonValueKind.Number && val.TryGetDecimal(out var d))
            return d;
        return decimal.TryParse(val.ToString(), out var parsed) ? parsed : 0m;
    }

    public int GetInt(string key)
    {
        if (!Fields.TryGetValue(key, out var val) || val.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return 0;
        if (val.ValueKind == JsonValueKind.Number && val.TryGetInt32(out var i))
            return i;
        return int.TryParse(val.ToString(), out var parsed) ? parsed : 0;
    }

    public decimal GetTotalJual()
    {
        var total = GetDecimal("TOTAL_TRANS");
        if (total > 0) return total;
        total = GetDecimal("TOTALJUAL");
        if (total > 0) return total;
        return GetDecimal("JML_BAYAR");
    }

    public string GetCaraBayar()
    {
        var cb = GetString("CARA_BAYAR", string.Empty);
        if (!string.IsNullOrWhiteSpace(cb)) return cb;
        if (GetDecimal("NILAI_KARTU") > 0) return "Kartu";
        if (GetDecimal("NILAI_VOUCHER") > 0) return "Voucher";
        if (GetDecimal("NILAI_POIN") > 0) return "Poin";
        if (Fields.ContainsKey("STATUS_TERBAYAR") && GetInt("STATUS_TERBAYAR") == 0) return "Kredit";
        return "Tunai";
    }
}

// ==================== BULK OPERATIONS & LABEL RETAIL ====================
public sealed class BulkItemStatusRequest
{
    public List<string> Codes { get; set; } = [];
    public bool Aktif { get; set; } = true;
}

public sealed class BulkItemAttributesRequest
{
    public List<string> Codes { get; set; } = [];
    public string? Divisi { get; set; }
    public string? Kelompok { get; set; }
    public string? KodeRak { get; set; }
    public string? Pemasok { get; set; }
    public string? Satuan { get; set; }
    public string? Jenis { get; set; }
    public int? Konsinyasi { get; set; }
    public int? CekFisik { get; set; }
    public int? StPoin { get; set; }
    public int? DptVoucher { get; set; }
}

public sealed class BulkPricingPreviewItemDto
{
    public string KodeBarang { get; set; } = string.Empty;
    public string NamaBarang { get; set; } = string.Empty;
    public decimal HrgBeli { get; set; }
    public decimal OldHrgJual { get; set; }
    public decimal NewHrgJual { get; set; }
    public decimal DeltaRp { get; set; }
    public decimal OldMargin { get; set; }
    public decimal NewMargin { get; set; }
    public bool IsBelowCost { get; set; }
}

public sealed class BulkItemPricingRequest
{
    public List<string> Codes { get; set; } = [];
    public string Mode { get; set; } = "pct_jual";
    public decimal Value { get; set; }
    public int RoundingStep { get; set; }
    public bool PreviewOnly { get; set; } = true;
}

public sealed class BulkDeleteRequest
{
    public List<string> Codes { get; set; } = [];
}

public sealed class BulkOperationResultDto
{
    public int Affected { get; set; }
    public int Deleted { get; set; }
    public int Deactivated { get; set; }
    public int Skipped { get; set; }
    public List<string>? Errors { get; set; }
    public List<BulkPricingPreviewItemDto>? Preview { get; set; }
}

public sealed class BarcodePdfItemRequest
{
    public string KodeBarang { get; set; } = string.Empty;
    public int Copies { get; set; } = 1;
}

public sealed class BarcodePdfRequest
{
    public List<BarcodePdfItemRequest> Items { get; set; } = [];
    public string PaperMode { get; set; } = "a4";
    public string Preset { get; set; } = "a4_3x8";
    public string Template { get; set; } = "pricetag";
    public float LabelWidthMm { get; set; } = 70f;
    public float LabelHeightMm { get; set; } = 37f;
    public int Columns { get; set; } = 3;
    public float HorizontalGapMm { get; set; }
    public float VerticalGapMm { get; set; }
    public float PageMarginLeftMm { get; set; }
    public float PageMarginTopMm { get; set; }
    public string? StoreName { get; set; }
    public bool ShowStoreName { get; set; } = true;
    public bool ShowName { get; set; } = true;
    public bool ShowPrice { get; set; } = true;
    public bool ShowUnit { get; set; } = true;
    public bool ShowPlu { get; set; } = true;
    public bool ShowRackCode { get; set; } = true;
    public bool ShowWholesalePrice { get; set; }
    public string CodeSource { get; set; } = "barcode";
    public string LabelTopInfo { get; set; } = "nama";
}

public sealed class ItemsExportPdfRequest
{
    public List<string> Codes { get; set; } = [];
    public string? Title { get; set; }
}


