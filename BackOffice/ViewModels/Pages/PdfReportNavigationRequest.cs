namespace BackOffice.ViewModels.Pages;

/// <summary>
/// Parameter navigasi untuk membuka halaman Laporan PDF dengan filter &amp; urutan persis sama dari Beranda Analitik.
/// </summary>
public sealed record PdfReportNavigationRequest(
    string ReportKey,
    string PeriodKey,
    DateTimeOffset FromDate,
    DateTimeOffset ToDate,
    string DivisionKey,
    string GroupKey,
    string DeadStockDaysKey,
    string SearchQuery,
    bool IncludeZeroSales,
    string SortBy = "",
    bool SortDescending = false,
    string SubMode = "");
