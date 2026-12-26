using System.Globalization;

namespace WinUI3Template.Infrastructure.Api.Models;

public sealed class NextCodeDto
{
    public string NextCode { get; set; } = string.Empty;
}

public sealed class SupplierListItemDto
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");

    public long Pid { get; set; }
    public string KodePemasok { get; set; } = string.Empty;
    public string NamaPemasok { get; set; } = string.Empty;
    public string Alamat { get; set; } = string.Empty;
    public string Kota { get; set; } = string.Empty;
    public string NoTlp { get; set; } = string.Empty;
    public string NoHp { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime? TglLahir { get; set; }
    public decimal BatasKredit { get; set; }
    public int Aktif { get; set; } = 1;
    public int SkuCount { get; set; }
    public int TotalPoCount { get; set; }
    public decimal SisaHutang { get; set; }
    public DateTime? TglBeliAkhir { get; set; }

    public string KontakText => !string.IsNullOrWhiteSpace(NoHp) ? NoHp : (!string.IsNullOrWhiteSpace(NoTlp) ? NoTlp : "-");
    public string BatasKreditText => $"Rp {BatasKredit.ToString("N0", IdCulture)}";
    public string SisaHutangText => $"Rp {SisaHutang.ToString("N0", IdCulture)}";
    public string SkuText => SkuCount.ToString("N0", IdCulture);
    public string StatusText => Aktif == 1 ? "Aktif" : "Nonaktif";
}

public sealed class SupplierSummaryDto
{
    public int Total { get; set; }
    public int Aktif { get; set; }
    public int Nonaktif { get; set; }
    public int WithDebt { get; set; }
    public decimal TotalHutang { get; set; }
    public decimal TotalCreditLimit { get; set; }
    public int DistinctCities { get; set; }
    public int TotalSkuSupplied { get; set; }
    public List<string> Cities { get; set; } = [];
}

public sealed class SupplierRecentTxDto
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    public string NoTrans { get; set; } = string.Empty;
    public DateTime? TglTrans { get; set; }
    public string CaraBayar { get; set; } = string.Empty;
    public decimal JmlBayar { get; set; }
    public int StatusTerbayar { get; set; }
    public string SummaryText => $"{TglTrans:dd/MM/yy} · {NoTrans} · Rp {JmlBayar.ToString("N0", IdCulture)}";
}

public sealed class SupplierDetailDto
{
    public SupplierListItemDto Profile { get; set; } = new();
    public List<SupplierRecentTxDto> RecentTransactions { get; set; } = [];
}

public sealed class UpsertSupplierRequest
{
    public string KodePemasok { get; set; } = string.Empty;
    public string NamaPemasok { get; set; } = string.Empty;
    public string? Alamat { get; set; }
    public string? Kota { get; set; }
    public string? NoTlp { get; set; }
    public string? NoHp { get; set; }
    public string? Email { get; set; }
    public DateTime? TglLahir { get; set; }
    public decimal BatasKredit { get; set; }
    public int Aktif { get; set; } = 1;
}

public sealed class CustomerListItemDto
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");

    public int Pid { get; set; }
    public string KodePelanggan { get; set; } = string.Empty;
    public string KodePelanggan2 { get; set; } = string.Empty;
    public string NamaPelanggan { get; set; } = string.Empty;
    public string Alamat { get; set; } = string.Empty;
    public string Kota { get; set; } = string.Empty;
    public string NoTlp { get; set; } = string.Empty;
    public string NoHp { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime? TglLahir { get; set; }
    public decimal BatasKredit { get; set; }
    public int Aktif { get; set; } = 1;
    public string JenisPelanggan { get; set; } = string.Empty;
    public string Plevel { get; set; } = "Level 1";
    public int Poin { get; set; }
    public DateTime? TglDaftar { get; set; }
    public DateTime? Expired { get; set; }
    public int StPoin { get; set; }
    public int StDiskon { get; set; }
    public bool HasGambar { get; set; }
    public int TotalTransCount { get; set; }
    public decimal TotalBelanja { get; set; }
    public decimal SisaPiutang { get; set; }
    public bool IsExpired { get; set; }
    public bool IsExpiringSoon { get; set; }

    public string KontakText => !string.IsNullOrWhiteSpace(NoHp) ? NoHp : (!string.IsNullOrWhiteSpace(NoTlp) ? NoTlp : "-");
    public string PoinText => Poin.ToString("N0", IdCulture);
    public string ExpiredText => Expired.HasValue ? Expired.Value.ToString("dd/MM/yy") : "-";
    public string BatasKreditText => $"Rp {BatasKredit.ToString("N0", IdCulture)}";
    public string TotalBelanjaText => $"Rp {TotalBelanja.ToString("N0", IdCulture)}";
    public string SisaPiutangText => $"Rp {SisaPiutang.ToString("N0", IdCulture)}";
    public string StatusText => Aktif == 1 ? (IsExpired ? "Expired" : "Aktif") : "Nonaktif";
}

public sealed class CustomerSummaryDto
{
    public int Total { get; set; }
    public int Aktif { get; set; }
    public int Nonaktif { get; set; }
    public int WithPoints { get; set; }
    public long TotalPoints { get; set; }
    public int ExpiringSoon { get; set; }
    public int Expired { get; set; }
    public int WithReceivable { get; set; }
    public decimal TotalPiutang { get; set; }
    public List<string> Cities { get; set; } = [];
    public List<string> Levels { get; set; } = [];
}

public sealed class CustomerRecentTxDto
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    public string NoTrans { get; set; } = string.Empty;
    public DateTime? TglTrans { get; set; }
    public string CaraBayar { get; set; } = string.Empty;
    public decimal TotalTrans { get; set; }
    public int StatusTerbayar { get; set; }
    public string SummaryText => $"{TglTrans:dd/MM/yy} · {NoTrans} · Rp {TotalTrans.ToString("N0", IdCulture)}";
}

public sealed class CustomerDetailDto
{
    public CustomerListItemDto Profile { get; set; } = new();
    public List<CustomerRecentTxDto> RecentTransactions { get; set; } = [];
}

public sealed class UpsertCustomerRequest
{
    public string KodePelanggan { get; set; } = string.Empty;
    public string NamaPelanggan { get; set; } = string.Empty;
    public string? KodePelanggan2 { get; set; }
    public string? Alamat { get; set; }
    public string? Kota { get; set; }
    public string? NoTlp { get; set; }
    public string? NoHp { get; set; }
    public string? Email { get; set; }
    public DateTime? TglLahir { get; set; }
    public decimal BatasKredit { get; set; }
    public string? JenisPelanggan { get; set; }
    public string? Plevel { get; set; } = "Level 1";
    public int? Poin { get; set; }
    public DateTime? TglDaftar { get; set; }
    public DateTime? Expired { get; set; }
    public int StPoin { get; set; }
    public int StDiskon { get; set; } = 1;
    public int Aktif { get; set; } = 1;
}

public sealed class PartnerBulkStatusRequest
{
    public List<string> Codes { get; set; } = [];
    public bool Aktif { get; set; } = true;
}

public sealed class PartnerBulkDeleteRequest
{
    public List<string> Codes { get; set; } = [];
}

public sealed class CustomerBulkOptionsRequest
{
    public List<string> Codes { get; set; } = [];
    public string? Plevel { get; set; }
    public int? StPoin { get; set; }
    public int? StDiskon { get; set; }
}

public sealed class MemberCardPdfRequest
{
    public List<string> Codes { get; set; } = [];
    public string? StoreName { get; set; }
}

public sealed class PartnersExportPdfRequest
{
    public List<string> Codes { get; set; } = [];
    public string? Title { get; set; }
}

public sealed class EmployeeListItemDto
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    public string KodeKaryawan { get; set; } = string.Empty;
    public string NamaKaryawan { get; set; } = string.Empty;
    public string Alamat { get; set; } = string.Empty;
    public string Kota { get; set; } = string.Empty;
    public string Jabatan { get; set; } = string.Empty;
    public string NoTlp { get; set; } = string.Empty;
    public string NoHp { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime? TglLahir { get; set; }
    public int Aktif { get; set; } = 1;
    public string JnsKomisi { get; set; } = string.Empty;
    public decimal Komisi { get; set; }
    public bool HasGambar { get; set; }

    public string KontakText => !string.IsNullOrWhiteSpace(NoHp) ? NoHp : (!string.IsNullOrWhiteSpace(NoTlp) ? NoTlp : "-");
    public string KomisiText => Komisi <= 0 ? "-" : (string.IsNullOrWhiteSpace(JnsKomisi) ? $"{Komisi:0.##}%" : $"{Komisi:0.##}% ({JnsKomisi})");
    public string StatusText => Aktif == 1 ? "Aktif" : "Nonaktif";
}

public sealed class EmployeeSummaryDto
{
    public int Total { get; set; }
    public int Aktif { get; set; }
    public int Nonaktif { get; set; }
    public int WithCommission { get; set; }
    public List<string> Roles { get; set; } = [];
    public List<string> Cities { get; set; } = [];
}

public sealed class UpsertEmployeeRequest
{
    public string KodeKaryawan { get; set; } = string.Empty;
    public string NamaKaryawan { get; set; } = string.Empty;
    public string? Alamat { get; set; }
    public string? Kota { get; set; }
    public string? Jabatan { get; set; } = "Kasir";
    public string? NoTlp { get; set; }
    public string? NoHp { get; set; }
    public string? Email { get; set; }
    public DateTime? TglLahir { get; set; }
    public string? JnsKomisi { get; set; }
    public decimal Komisi { get; set; }
    public int Aktif { get; set; } = 1;
}

public sealed class EmployeePointEntryDto
{
    public long Pid { get; set; }
    public string KodeKaryawan { get; set; } = string.Empty;
    public string KodeSumber { get; set; } = string.Empty;
    public string NoTransSumber { get; set; } = string.Empty;
    public DateTime? TglTrans { get; set; }
    public string Uraian { get; set; } = string.Empty;
    public decimal Jml { get; set; }
    public string JmlText => Jml >= 0 ? $"+{Jml:N0}" : $"{Jml:N0}";
    public string TglText => TglTrans.HasValue ? TglTrans.Value.ToString("dd MMM yyyy", CultureInfo.GetCultureInfo("id-ID")) : "-";
}

public sealed class EmployeeDetailDto
{
    public EmployeeListItemDto Profile { get; set; } = new();
    public decimal TotalPoinJual { get; set; }
    public int TotalTransaksi { get; set; }
    public decimal TotalOmzet { get; set; }
    public decimal EstimasiKomisi { get; set; }
    public List<EmployeePointEntryDto> RecentPoints { get; set; } = [];
}

public sealed class EmployeePointAdjustRequest
{
    public decimal Jml { get; set; }
    public string Uraian { get; set; } = string.Empty;
    public string? NoTransSumber { get; set; }
}

public sealed class EmployeeBulkCommissionRequest
{
    public List<string> Codes { get; set; } = [];
    public string JnsKomisi { get; set; } = "Per Faktur Jual";
    public decimal Komisi { get; set; }
}

public sealed class ResetPointsRequest
{
    public List<string> Codes { get; set; } = [];
    public string? Alasan { get; set; }
}

public sealed class ExtendExpiredRequest
{
    public List<string> Codes { get; set; } = [];
    public int? AddMonths { get; set; } = 12;
    public DateTime? NewExpiredDate { get; set; }
}

public sealed class CustomerLoyaltyHistoryItemDto
{
    public string Jenis { get; set; } = string.Empty;
    public string NoTrans { get; set; } = string.Empty;
    public DateTime? Tanggal { get; set; }
    public string Keterangan { get; set; } = string.Empty;
    public decimal Nilai { get; set; }
    public string TglText => Tanggal.HasValue ? Tanggal.Value.ToString("dd MMM yyyy", CultureInfo.GetCultureInfo("id-ID")) : "-";
    public string NilaiText => Jenis is "Tukar Poin" or "Potong Belanja" ? $"{Nilai:N0} poin" : $"Rp {Nilai.ToString("N0", CultureInfo.GetCultureInfo("id-ID"))}";
}

public sealed class CustomerLoyaltyHistoryDto
{
    public string KodePelanggan { get; set; } = string.Empty;
    public int SaldoPoin { get; set; }
    public decimal NilaiSatuPoin { get; set; }
    public decimal EstimasiNilaiPoin { get; set; }
    public DateTime? Expired { get; set; }
    public bool IsExpired { get; set; }
    public List<CustomerLoyaltyHistoryItemDto> Entries { get; set; } = [];
}

public sealed class LoyaltySettingsDto
{
    public decimal NilaiPoin { get; set; }
    public decimal MinBeliVoucher { get; set; }
    public int HadiahMember { get; set; }
    public int PoinDariTotalJual { get; set; }
    public string OperatorPoin { get; set; } = ">=";
    public decimal NominalPoin { get; set; }
    public int PoinBonus { get; set; }
    public int AktifLevel { get; set; }
    public int HrgLevelDgnPersen { get; set; }
    public int IjinUserUpdateDiskon { get; set; }
    public int AktifPromo { get; set; }
    public int PromoVcrAktif { get; set; }
    public decimal PromoVcrMinTrans { get; set; }
    public decimal PromoVcrNominal { get; set; }
    public int PromoVcrMasa { get; set; } = 30;
}

