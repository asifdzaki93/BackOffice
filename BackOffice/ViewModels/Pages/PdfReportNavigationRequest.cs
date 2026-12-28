namespace BackOffice.ViewModels.Pages;

/// <summary>
/// Parameter navigasi untuk membuka halaman Cetak PDF dengan filter aktif dari halaman Analitik.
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
    bool IncludeZeroSales);

