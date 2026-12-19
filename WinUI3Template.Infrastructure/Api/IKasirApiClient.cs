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
        CancellationToken ct = default);

    Task<ApiResponse<ItemsSummaryDto>> GetItemsSummaryAsync(
        string? query = null,
        bool includeInactive = false,
        string? divisi = null,
        string? kelompok = null,
        string? jenis = null,
        string? konsinyasi = null,
        string? stockStatus = null,
        bool refresh = false,
        CancellationToken ct = default);

    Task<ApiResponse<MasterLookupsDto>> GetMasterLookupsAsync(bool refresh = false, CancellationToken ct = default);
    Task<ApiResponse<ScannedItemDto>> ScanItemAsync(string code, CancellationToken ct = default);

    Task<ApiResponse<NextPluDto>> GetNextPluAsync(string? divisi = null, string? kelompok = null, CancellationToken ct = default);
    Task<ApiResponse<ItemDetailResponse>> GetItemDetailAsync(string kode, CancellationToken ct = default);
    Task<ApiResponse<object>> UpsertItemAsync(UpsertItemRequest request, CancellationToken ct = default);
    Task<ApiResponse<object>> DeleteItemAsync(string kode, CancellationToken ct = default);
    Task<ApiResponse<object>> UpdateItemPricingAsync(string kode, ItemPricingRequest request, CancellationToken ct = default);
    Task<ApiResponse<object>> AddItemUnitAsync(string kode, UnitConversionRequest request, CancellationToken ct = default);
    Task<ApiResponse<object>> DeleteItemUnitAsync(string kode, string satuan, CancellationToken ct = default);
    Task<ApiResponse<object>> UpdateItemBundleAsync(string kode, List<BundleComponentRequest> components, CancellationToken ct = default);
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
}

