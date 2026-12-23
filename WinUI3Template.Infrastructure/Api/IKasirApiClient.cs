using WinUI3Template.Infrastructure.Api.Models;

namespace WinUI3Template.Infrastructure.Api;

public interface IKasirApiClient
{
    string BaseUrl { get; }
    event EventHandler? UnauthorizedOccurred;

    void SetBaseUrl(string baseUrl);
    void SetToken(string? token);

    Task<ApiResponse<HealthResponse>> CheckHealthAsync(CancellationToken ct = default);
    Task<ApiResponse<LoginResponse>> LoginAsync(string usrId, string password, CancellationToken ct = default);
    Task<ApiResponse<List<UserMenuDto>>> GetMyMenusAsync(CancellationToken ct = default);
    Task<ApiResponse<object>> ChangePasswordAsync(string newPassword, CancellationToken ct = default);
    Task<ApiResponse<AppSettingsDto>> GetAppSettingsAsync(CancellationToken ct = default);

    Task<ApiResponse<DashboardSummaryDto>> GetDashboardAsync(DateTime? from = null, DateTime? to = null, CancellationToken ct = default);

    Task<ApiResponse<List<ItemDto>>> GetItemsAsync(
        string? query = null,
        int page = 1,
        int limit = 50,
        bool includeInactive = false,
        string? divisi = null,
        string? kelompok = null,
        string? jenis = null,
        string? konsinyasi = null,
        string? stockStatus = null,
        string? sortBy = null,
        string? sortDir = null,
        bool refresh = false,
        CancellationToken ct = default,
        string? satuan = null,
        string? rak = null,
        string? pemasok = null);

    Task<ApiResponse<List<ItemDto>>> GetAllFilteredItemsAsync(
        string? query = null,
        bool includeInactive = false,
        string? divisi = null,
        string? kelompok = null,
        string? jenis = null,
        string? konsinyasi = null,
        string? stockStatus = null,
        string? sortBy = null,
        string? sortDir = null,
        CancellationToken ct = default,
        string? satuan = null,
        string? rak = null,
        string? pemasok = null);

    Task<ApiResponse<ItemsSummaryDto>> GetItemsSummaryAsync(
        string? query = null,
        bool includeInactive = false,
        string? divisi = null,
        string? kelompok = null,
        string? jenis = null,
        string? konsinyasi = null,
        string? stockStatus = null,
        bool refresh = false,
        CancellationToken ct = default,
        string? satuan = null,
        string? rak = null,
        string? pemasok = null);

    Task<ApiResponse<BulkOperationResultDto>> BulkUpdateItemStatusAsync(BulkItemStatusRequest request, CancellationToken ct = default);
    Task<ApiResponse<BulkOperationResultDto>> BulkUpdateItemAttributesAsync(BulkItemAttributesRequest request, CancellationToken ct = default);
    Task<ApiResponse<BulkOperationResultDto>> BulkUpdateItemPricingAsync(BulkItemPricingRequest request, CancellationToken ct = default);
    Task<ApiResponse<BulkOperationResultDto>> BulkDeleteItemsAsync(BulkDeleteRequest request, CancellationToken ct = default);
    Task<ApiResponse<byte[]>> DownloadBarcodePdfAsync(BarcodePdfRequest request, CancellationToken ct = default);
    Task<ApiResponse<byte[]>> DownloadSelectedItemsPdfAsync(ItemsExportPdfRequest request, CancellationToken ct = default);

    // Suppliers (MN0067)
    Task<ApiResponse<List<SupplierListItemDto>>> GetSuppliersAsync(string? q = null, string? kota = null, string? status = null, string? debt = null, string? sortBy = null, string? sortDir = null, CancellationToken ct = default);
    Task<ApiResponse<SupplierSummaryDto>> GetSuppliersSummaryAsync(CancellationToken ct = default);
    Task<ApiResponse<NextCodeDto>> GetNextSupplierCodeAsync(CancellationToken ct = default);
    Task<ApiResponse<SupplierDetailDto>> GetSupplierDetailAsync(string kode, CancellationToken ct = default);
    Task<ApiResponse<object>> UpsertSupplierAsync(UpsertSupplierRequest req, CancellationToken ct = default);
    Task<ApiResponse<object>> DeleteSupplierAsync(string kode, CancellationToken ct = default);
    Task<ApiResponse<BulkOperationResultDto>> BulkSupplierStatusAsync(PartnerBulkStatusRequest req, CancellationToken ct = default);
    Task<ApiResponse<BulkOperationResultDto>> BulkDeleteSuppliersAsync(PartnerBulkDeleteRequest req, CancellationToken ct = default);
    Task<ApiResponse<byte[]>> DownloadSuppliersPdfAsync(PartnersExportPdfRequest req, CancellationToken ct = default);

    // Customers (MN0068)
    Task<ApiResponse<List<CustomerListItemDto>>> GetCustomersAsync(string? q = null, string? kota = null, string? plevel = null, string? memberStatus = null, string? status = null, string? sortBy = null, string? sortDir = null, CancellationToken ct = default);
    Task<ApiResponse<CustomerSummaryDto>> GetCustomersSummaryAsync(CancellationToken ct = default);
    Task<ApiResponse<NextCodeDto>> GetNextCustomerCodeAsync(CancellationToken ct = default);
    Task<ApiResponse<CustomerDetailDto>> GetCustomerDetailAsync(string kode, CancellationToken ct = default);
    Task<ApiResponse<object>> UpsertCustomerAsync(UpsertCustomerRequest req, CancellationToken ct = default);
    Task<ApiResponse<object>> DeleteCustomerAsync(string kode, CancellationToken ct = default);
    Task<ApiResponse<object>> UploadCustomerImageAsync(string kode, string filePath, CancellationToken ct = default);
    Task<ApiResponse<object>> DeleteCustomerImageAsync(string kode, CancellationToken ct = default);
    string GetCustomerImageUrl(string kode);
    Task<ApiResponse<BulkOperationResultDto>> BulkCustomerStatusAsync(PartnerBulkStatusRequest req, CancellationToken ct = default);
    Task<ApiResponse<BulkOperationResultDto>> BulkCustomerOptionsAsync(CustomerBulkOptionsRequest req, CancellationToken ct = default);
    Task<ApiResponse<BulkOperationResultDto>> BulkDeleteCustomersAsync(PartnerBulkDeleteRequest req, CancellationToken ct = default);
    Task<ApiResponse<byte[]>> DownloadMemberCardsPdfAsync(MemberCardPdfRequest req, CancellationToken ct = default);
    Task<ApiResponse<byte[]>> DownloadCustomersPdfAsync(PartnersExportPdfRequest req, CancellationToken ct = default);
    Task<ApiResponse<CustomerLoyaltyHistoryDto>> GetCustomerLoyaltyHistoryAsync(string kode, CancellationToken ct = default);
    Task<ApiResponse<BulkOperationResultDto>> ResetCustomerPointsAsync(ResetPointsRequest req, CancellationToken ct = default);
    Task<ApiResponse<BulkOperationResultDto>> ExtendCustomerExpiredAsync(ExtendExpiredRequest req, CancellationToken ct = default);

    // Employees (MN0069)
    Task<ApiResponse<List<EmployeeListItemDto>>> GetEmployeesAsync(string? q = null, string? jabatan = null, string? status = null, string? sortBy = null, string? sortDir = null, CancellationToken ct = default);
    Task<ApiResponse<EmployeeSummaryDto>> GetEmployeesSummaryAsync(CancellationToken ct = default);
    Task<ApiResponse<EmployeeDetailDto>> GetEmployeeDetailAsync(string kode, CancellationToken ct = default);
    Task<ApiResponse<NextCodeDto>> GetNextEmployeeCodeAsync(CancellationToken ct = default);
    Task<ApiResponse<object>> UpsertEmployeeAsync(UpsertEmployeeRequest req, CancellationToken ct = default);
    Task<ApiResponse<object>> DeleteEmployeeAsync(string kode, CancellationToken ct = default);
    Task<ApiResponse<object>> AdjustEmployeePointsAsync(string kode, EmployeePointAdjustRequest req, CancellationToken ct = default);
    Task<ApiResponse<BulkOperationResultDto>> ResetEmployeePointsAsync(ResetPointsRequest req, CancellationToken ct = default);
    Task<ApiResponse<BulkOperationResultDto>> BulkEmployeeStatusAsync(PartnerBulkStatusRequest req, CancellationToken ct = default);
    Task<ApiResponse<BulkOperationResultDto>> BulkEmployeeCommissionAsync(EmployeeBulkCommissionRequest req, CancellationToken ct = default);
    Task<ApiResponse<BulkOperationResultDto>> BulkDeleteEmployeesAsync(PartnerBulkDeleteRequest req, CancellationToken ct = default);
    Task<ApiResponse<object>> UploadEmployeeImageAsync(string kode, string filePath, CancellationToken ct = default);
    Task<ApiResponse<object>> DeleteEmployeeImageAsync(string kode, CancellationToken ct = default);
    string GetEmployeeImageUrl(string kode);

    // Loyalty Settings (SETING)
    Task<ApiResponse<LoyaltySettingsDto>> GetLoyaltySettingsAsync(CancellationToken ct = default);
    Task<ApiResponse<LoyaltySettingsDto>> UpdateLoyaltySettingsAsync(LoyaltySettingsDto req, CancellationToken ct = default);

    Task<ApiResponse<MasterLookupsDto>> GetMasterLookupsAsync(bool refresh = false, CancellationToken ct = default);
    Task<ApiResponse<ScannedItemDto>> ScanItemAsync(string code, CancellationToken ct = default);

    Task<ApiResponse<NextPluDto>> GetNextPluAsync(string? divisi = null, string? kelompok = null, CancellationToken ct = default);
    Task<ApiResponse<ItemDetailResponse>> GetItemDetailAsync(string kode, CancellationToken ct = default);
    Task<ApiResponse<object>> UpsertItemAsync(UpsertItemRequest request, CancellationToken ct = default);
    Task<ApiResponse<object>> DeleteItemAsync(string kode, CancellationToken ct = default);
    Task<ApiResponse<object>> UpdateItemPricingAsync(string kode, ItemPricingRequest request, CancellationToken ct = default);
    Task<ApiResponse<object>> AddItemUnitAsync(string kode, UnitConversionRequest request, CancellationToken ct = default);
    Task<ApiResponse<object>> DeleteItemUnitAsync(string kode, string satuan, CancellationToken ct = default);
    Task<ApiResponse<object>> UpdateItemBundleAsync(string kode, List<BundleComponentRequest> components, bool syncHpp = false, CancellationToken ct = default);
    Task<ApiResponse<object>> UploadItemImageAsync(string kode, string filePath, CancellationToken ct = default);
    Task<ApiResponse<object>> DeleteItemImageAsync(string kode, CancellationToken ct = default);
    string GetItemImageUrl(string kode);

    Task<ApiResponse<List<DataRowItem>>> GetRowsAsync(string endpoint, CancellationToken ct = default);
    Task<ApiResponse<DataRowItem>> GetRowAsync(string endpoint, CancellationToken ct = default);
    Task<ApiResponse<object>> PostAsync(string endpoint, object? body = null, CancellationToken ct = default);
    Task<ApiResponse<object>> PutAsync(string endpoint, object? body = null, CancellationToken ct = default);
    Task<ApiResponse<object>> DeleteAsync(string endpoint, CancellationToken ct = default);
    Task<string> DownloadCsvAsync(string endpoint, CancellationToken ct = default);
    Task<ApiResponse<byte[]>> DownloadBytesAsync(string endpoint, CancellationToken ct = default);

    // Excel Export / Import (8-Sheet SIMPOS Template)
    Task<ApiResponse<byte[]>> DownloadExcelExportAsync(string sheets = "all", string format = "xlsx", bool includeInactive = false, CancellationToken ct = default);
    Task<ApiResponse<byte[]>> DownloadExcelTemplateAsync(string sheets = "all", string format = "xlsx", CancellationToken ct = default);
    Task<ApiResponse<ExcelImportResultDto>> ImportExcelAsync(string filePath, bool dryRun = true, string sheets = "all", bool updateExisting = true, bool updateStock = false, CancellationToken ct = default);
}

