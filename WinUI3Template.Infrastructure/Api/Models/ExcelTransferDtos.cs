namespace WinUI3Template.Infrastructure.Api.Models;

public sealed class ExcelImportRowIssueDto
{
    public int RowNumber { get; set; }
    public string? Code { get; set; }
    public string Severity { get; set; } = "error";
    public string Message { get; set; } = string.Empty;
}

public sealed class ExcelSheetImportSummaryDto
{
    public string SheetName { get; set; } = string.Empty;
    public int TotalRows { get; set; }
    public int Inserted { get; set; }
    public int Updated { get; set; }
    public int Skipped { get; set; }
    public int Errors { get; set; }
    public List<ExcelImportRowIssueDto> Issues { get; set; } = [];
}

public sealed class ExcelImportResultDto
{
    public bool DryRun { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string Format { get; set; } = "xlsx";
    public bool UpdateExisting { get; set; }
    public bool UpdateStock { get; set; }
    public int TotalRows { get; set; }
    public int TotalInserted { get; set; }
    public int TotalUpdated { get; set; }
    public int TotalSkipped { get; set; }
    public int TotalErrors { get; set; }
    public List<ExcelSheetImportSummaryDto> Sheets { get; set; } = [];
}

