using System.Net;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.Json;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.Infrastructure.Api;

public sealed class KasirApiClient : IKasirApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly HttpClient _http;
    private string _baseUrl = "http://localhost:5050";
    private string? _token;

    public string BaseUrl => _baseUrl;
    public event EventHandler? UnauthorizedOccurred;

    public KasirApiClient(HttpClient httpClient)
    {
        _http = httpClient;
        _http.Timeout = TimeSpan.FromSeconds(30);
    }

    public void SetBaseUrl(string baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
            return;
        _baseUrl = baseUrl.Trim().TrimEnd('/');
    }

    public void SetToken(string? token)
    {
        _token = string.IsNullOrWhiteSpace(token) ? null : token.Trim();
    }

    public string GetItemImageUrl(string kode) =>
        $"{_baseUrl}/api/master/items/{Uri.EscapeDataString(kode)}/image";

    public Task<ApiResponse<HealthResponse>> CheckHealthAsync(CancellationToken ct = default) =>
        SendAsync<HealthResponse>(HttpMethod.Get, "/api/app/health", null, ct);

    public Task<ApiResponse<LoginResponse>> LoginAsync(string usrId, string password, CancellationToken ct = default) =>
        SendAsync<LoginResponse>(HttpMethod.Post, "/api/auth/login", new LoginRequest { UsrId = usrId, Password = password }, ct);

    public Task<ApiResponse<List<UserMenuDto>>> GetMyMenusAsync(CancellationToken ct = default) =>
        SendAsync<List<UserMenuDto>>(HttpMethod.Get, "/api/auth/me/menus", null, ct);

    public Task<ApiResponse<object>> ChangePasswordAsync(string newPassword, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Post, "/api/auth/change-password", new ChangePasswordRequest { NewPassword = newPassword }, ct);

    public Task<ApiResponse<AppSettingsDto>> GetAppSettingsAsync(CancellationToken ct = default) =>
        SendAsync<AppSettingsDto>(HttpMethod.Get, "/api/app/settings", null, ct);

    public Task<ApiResponse<VerifySupervisorResponse>> VerifySupervisorAsync(string usrId, string password, CancellationToken ct = default) =>
        SendAsync<VerifySupervisorResponse>(HttpMethod.Post, "/api/auth/verify-supervisor", new LoginRequest { UsrId = usrId, Password = password }, ct);

    public Task<ApiResponse<MasterEnumsDto>> GetMasterEnumsAsync(bool refresh = false, CancellationToken ct = default) =>
        SendAsync<MasterEnumsDto>(HttpMethod.Get, refresh ? "/api/master/enums?refresh=true" : "/api/master/enums", null, ct);

    public Task<ApiResponse<DataRowItem>> GetRawAppSettingsAsync(CancellationToken ct = default) =>
        GetRowAsync("/api/app/settings", ct);

    public Task<ApiResponse<object>> UpdateAppSettingsMapAsync(Dictionary<string, string?> settings, CancellationToken ct = default) =>
        PutAsync("/api/admin/settings", settings, ct);

    public Task<ApiResponse<DataRowItem>> GetPettyCashSummaryAsync(CancellationToken ct = default) =>
        GetRowAsync("/api/cash/petty-cash/summary", ct);

    public Task<ApiResponse<object>> UpdatePettyCashAsync(long tid, PettyCashUpdateRequestDto req, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Put, $"/api/cash/petty-cash/{tid}", req, ct);

    public Task<ApiResponse<object>> DeletePettyCashAsync(long tid, string alasan, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, $"/api/cash/petty-cash/{tid}?alasan={Uri.EscapeDataString(alasan)}", null, ct);

    public Task<ApiResponse<object>> TransferCashAsync(CashTransferRequestDto req, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Post, "/api/cash/transfers", req, ct);

    public Task<ApiResponse<DataRowItem>> GetActiveDepositAsync(CancellationToken ct = default) =>
        GetRowAsync("/api/cash/deposits/active", ct);

    public Task<ApiResponse<DataRowItem>> OpenDepositAsync(OpenShiftRequestDto req, CancellationToken ct = default) =>
        SendAsync<DataRowItem>(HttpMethod.Post, "/api/cash/deposits/open", req, ct);

    public Task<ApiResponse<DataRowItem>> GetDepositSummaryAsync(string notrans, CancellationToken ct = default) =>
        GetRowAsync($"/api/cash/deposits/{Uri.EscapeDataString(notrans)}/summary", ct);

    public Task<ApiResponse<DataRowItem>> GetDepositReceiptPayloadAsync(string notrans, CancellationToken ct = default) =>
        GetRowAsync($"/api/cash/deposits/{Uri.EscapeDataString(notrans)}/receipt-payload", ct);

    public Task<ApiResponse<byte[]>> DownloadDepositPdfAsync(string notrans, CancellationToken ct = default) =>
        DownloadBytesAsync($"/api/cash/deposits/{Uri.EscapeDataString(notrans)}/pdf", ct);

    public Task<ApiResponse<byte[]>> DownloadSaleInvoicePdfAsync(string notrans, string paper = "a4", CancellationToken ct = default) =>
        DownloadBytesAsync($"/api/pos/sales/{Uri.EscapeDataString(notrans)}/pdf?paper={Uri.EscapeDataString(paper)}", ct);

    public Task<ApiResponse<byte[]>> DownloadSaleDeliveryNotePdfAsync(string notrans, string paper = "a4", CancellationToken ct = default) =>
        DownloadBytesAsync($"/api/pos/sales/{Uri.EscapeDataString(notrans)}/delivery-note/pdf?paper={Uri.EscapeDataString(paper)}", ct);

    public Task<ApiResponse<byte[]>> DownloadSaleReturnPdfAsync(string notrans, string paper = "a4", CancellationToken ct = default) =>
        DownloadBytesAsync($"/api/pos/returns/{Uri.EscapeDataString(notrans)}/pdf?paper={Uri.EscapeDataString(paper)}", ct);

    public Task<ApiResponse<DataRowItem>> GetSaleReceiptPayloadAsync(string notrans, CancellationToken ct = default) =>
        GetRowAsync($"/api/pos/sales/{Uri.EscapeDataString(notrans)}/receipt-payload", ct);

    public Task<ApiResponse<List<DataRowItem>>> GetSaleReturnableAsync(string notrans, CancellationToken ct = default) =>
        GetRowsAsync($"/api/pos/sales/{Uri.EscapeDataString(notrans)}/returnable", ct);

    public Task<ApiResponse<List<DataRowItem>>> GetReceivablesByCustomerAsync(string kodePelanggan, CancellationToken ct = default) =>
        GetRowsAsync($"/api/pos/receivables/by-customer/{Uri.EscapeDataString(kodePelanggan)}", ct);

    public Task<ApiResponse<byte[]>> DownloadReceivableReceiptPdfAsync(string notrans, CancellationToken ct = default) =>
        DownloadBytesAsync($"/api/pos/receivables/{Uri.EscapeDataString(notrans)}/receipt-pdf", ct);

    public Task<ApiResponse<object>> BatchPayReceivablesAsync(BatchReceivablePayRequestDto req, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Post, "/api/pos/receivables/batch-pay", req, ct);

    public Task<ApiResponse<object>> ClearGiroAsync(string noBg, GiroClearRequestDto req, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Post, $"/api/purchasing/giro/{Uri.EscapeDataString(noBg)}/clear", req, ct);

    public Task<ApiResponse<List<DataRowItem>>> GetLastPurchasePricesAsync(string? codes = null, string? supplier = null, CancellationToken ct = default)
    {
        var qs = new List<string>();
        if (!string.IsNullOrWhiteSpace(codes)) qs.Add($"codes={Uri.EscapeDataString(codes)}");
        if (!string.IsNullOrWhiteSpace(supplier)) qs.Add($"supplier={Uri.EscapeDataString(supplier)}");
        var ep = qs.Count == 0 ? "/api/purchasing/last-prices" : $"/api/purchasing/last-prices?{string.Join("&", qs)}";
        return GetRowsAsync(ep, ct);
    }

    public Task<ApiResponse<object>> ReceiveOrderWithBodyAsync(string notrans, ReceiveOrderRequest req, CancellationToken ct = default)
    {
        var q = !string.IsNullOrWhiteSpace(req.KodeGudang) ? $"?kodeGudang={Uri.EscapeDataString(req.KodeGudang)}" : string.Empty;
        return SendAsync<object>(HttpMethod.Post, $"/api/purchasing/orders/{Uri.EscapeDataString(notrans)}/receive{q}", req, ct);
    }

    public Task<ApiResponse<DataRowItem>> GetStockAdjustmentDetailAsync(string notrans, CancellationToken ct = default) =>
        GetRowAsync($"/api/inventory/adjustments/{Uri.EscapeDataString(notrans)}", ct);

    public Task<ApiResponse<DataRowItem>> GetWarehouseMutationDetailAsync(string kodeMutasi, CancellationToken ct = default) =>
        GetRowAsync($"/api/inventory/warehouse-mutations/{Uri.EscapeDataString(kodeMutasi)}", ct);

    public Task<ApiResponse<List<DataRowItem>>> GetExpiringReportAsync(int days = 30, CancellationToken ct = default) =>
        GetRowsAsync($"/api/reports/expiring?days={Math.Clamp(days, 1, 365)}", ct);

    public Task<ApiResponse<List<DataRowItem>>> GetForecastReportAsync(int lookbackDays = 30, int leadTimeDays = 7, CancellationToken ct = default) =>
        GetRowsAsync($"/api/reports/forecast?lookbackDays={Math.Clamp(lookbackDays, 7, 365)}&leadTimeDays={Math.Clamp(leadTimeDays, 1, 90)}", ct);

    public Task<ApiResponse<List<DataRowItem>>> GetSalesByGroupReportAsync(DateTime? from = null, DateTime? to = null, int limit = 50, CancellationToken ct = default)
    {
        var qs = new List<string> { $"limit={Math.Clamp(limit, 1, 200)}" };
        if (from.HasValue) qs.Add($"from={from.Value:yyyy-MM-dd}");
        if (to.HasValue) qs.Add($"to={to.Value:yyyy-MM-dd}");
        return GetRowsAsync($"/api/reports/sales-by-group?{string.Join("&", qs)}", ct);
    }

    public Task<ApiResponse<AiConfigMaskedDto>> GetAiConfigAsync(CancellationToken ct = default) =>
        SendAsync<AiConfigMaskedDto>(HttpMethod.Get, "/api/admin/ai-config", null, ct);

    public Task<ApiResponse<AiConfigMaskedDto>> UpdateAiConfigAsync(UpdateAiConfigDto req, CancellationToken ct = default) =>
        SendAsync<AiConfigMaskedDto>(HttpMethod.Put, "/api/admin/ai-config", req, ct);

    public Task<ApiResponse<AiStatusDto>> GetAiStatusAsync(CancellationToken ct = default) =>
        SendAsync<AiStatusDto>(HttpMethod.Get, "/api/ai/status", null, ct);

    public Task<ApiResponse<AiAnalystChatResponseDto>> AnalystChatAsync(AiAnalystChatRequestDto req, CancellationToken ct = default) =>
        SendAsync<AiAnalystChatResponseDto>(HttpMethod.Post, "/api/ai/analyst/chat", req, ct);

    public async Task<ApiResponse<ReceiptParseResponseDto>> ParseReceiptImagesAsync(IReadOnlyList<string> filePaths, CancellationToken ct = default)
    {
        try
        {
            using var form = new MultipartFormDataContent();
            foreach (var p in filePaths)
            {
                if (!File.Exists(p)) continue;
                var bytes = await File.ReadAllBytesAsync(p, ct);
                var part = new ByteArrayContent(bytes);
                var ext = Path.GetExtension(p).ToLowerInvariant();
                part.Headers.ContentType = new MediaTypeHeaderValue(ext switch
                {
                    ".png" => "image/png",
                    ".webp" => "image/webp",
                    _ => "image/jpeg"
                });
                form.Add(part, "files", Path.GetFileName(p));
            }

            using var req = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/api/ai/receipt/parse") { Content = form };
            if (!string.IsNullOrEmpty(_token))
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);

            using var resp = await _http.SendAsync(req, ct);
            return await ParseResponseAsync<ReceiptParseResponseDto>(resp, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return new ApiResponse<ReceiptParseResponseDto> { Success = false, ErrorKind = ApiErrorKind.None, Error = "Permintaan dibatalkan." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<ReceiptParseResponseDto> { Success = false, ErrorKind = ApiErrorKind.ServerError, Error = ex.Message };
        }
    }

    public Task<ApiResponse<EnsureReceiptMastersResponseDto>> EnsureReceiptMastersAsync(EnsureReceiptMastersRequestDto req, CancellationToken ct = default) =>
        SendAsync<EnsureReceiptMastersResponseDto>(HttpMethod.Post, "/api/ai/receipt/ensure-masters", req, ct);

    public Task<ApiResponse<DashboardSummaryDto>> GetDashboardAsync(DateTime? from = null, DateTime? to = null, CancellationToken ct = default)
    {
        var qs = new List<string>();
        if (from.HasValue) qs.Add($"from={from.Value:yyyy-MM-dd}");
        if (to.HasValue) qs.Add($"to={to.Value:yyyy-MM-dd}");
        var ep = qs.Count == 0 ? "/api/reports/dashboard" : $"/api/reports/dashboard?{string.Join("&", qs)}";
        return SendAsync<DashboardSummaryDto>(HttpMethod.Get, ep, null, ct);
    }

    public Task<ApiResponse<List<ItemDto>>> GetItemsAsync(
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
        string? pemasok = null)
    {
        var qs = new List<string>
        {
            $"page={Math.Max(1, page)}",
            $"limit={Math.Clamp(limit, 1, 200)}",
            $"includeInactive={includeInactive.ToString().ToLowerInvariant()}"
        };
        if (!string.IsNullOrWhiteSpace(query)) qs.Add($"q={Uri.EscapeDataString(query.Trim())}");
        if (!string.IsNullOrWhiteSpace(divisi)) qs.Add($"divisi={Uri.EscapeDataString(divisi.Trim())}");
        if (!string.IsNullOrWhiteSpace(kelompok)) qs.Add($"kelompok={Uri.EscapeDataString(kelompok.Trim())}");
        if (!string.IsNullOrWhiteSpace(satuan)) qs.Add($"satuan={Uri.EscapeDataString(satuan.Trim())}");
        if (!string.IsNullOrWhiteSpace(rak)) qs.Add($"rak={Uri.EscapeDataString(rak.Trim())}");
        if (!string.IsNullOrWhiteSpace(pemasok)) qs.Add($"pemasok={Uri.EscapeDataString(pemasok.Trim())}");
        if (!string.IsNullOrWhiteSpace(jenis)) qs.Add($"jenis={Uri.EscapeDataString(jenis.Trim())}");
        if (!string.IsNullOrWhiteSpace(konsinyasi)) qs.Add($"konsinyasi={Uri.EscapeDataString(konsinyasi.Trim())}");
        if (!string.IsNullOrWhiteSpace(stockStatus)) qs.Add($"stockStatus={Uri.EscapeDataString(stockStatus.Trim())}");
        if (!string.IsNullOrWhiteSpace(sortBy)) qs.Add($"sortBy={Uri.EscapeDataString(sortBy.Trim())}");
        if (!string.IsNullOrWhiteSpace(sortDir)) qs.Add($"sortDir={Uri.EscapeDataString(sortDir.Trim())}");
        if (refresh) qs.Add("refresh=true");

        return SendAsync<List<ItemDto>>(HttpMethod.Get, $"/api/master/items?{string.Join("&", qs)}", null, ct);
    }

    public Task<ApiResponse<List<ItemDto>>> GetAllFilteredItemsAsync(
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
        string? pemasok = null)
    {
        var qs = new List<string>
        {
            $"includeInactive={includeInactive.ToString().ToLowerInvariant()}"
        };
        if (!string.IsNullOrWhiteSpace(query)) qs.Add($"q={Uri.EscapeDataString(query.Trim())}");
        if (!string.IsNullOrWhiteSpace(divisi)) qs.Add($"divisi={Uri.EscapeDataString(divisi.Trim())}");
        if (!string.IsNullOrWhiteSpace(kelompok)) qs.Add($"kelompok={Uri.EscapeDataString(kelompok.Trim())}");
        if (!string.IsNullOrWhiteSpace(satuan)) qs.Add($"satuan={Uri.EscapeDataString(satuan.Trim())}");
        if (!string.IsNullOrWhiteSpace(rak)) qs.Add($"rak={Uri.EscapeDataString(rak.Trim())}");
        if (!string.IsNullOrWhiteSpace(pemasok)) qs.Add($"pemasok={Uri.EscapeDataString(pemasok.Trim())}");
        if (!string.IsNullOrWhiteSpace(jenis)) qs.Add($"jenis={Uri.EscapeDataString(jenis.Trim())}");
        if (!string.IsNullOrWhiteSpace(konsinyasi)) qs.Add($"konsinyasi={Uri.EscapeDataString(konsinyasi.Trim())}");
        if (!string.IsNullOrWhiteSpace(stockStatus)) qs.Add($"stockStatus={Uri.EscapeDataString(stockStatus.Trim())}");
        if (!string.IsNullOrWhiteSpace(sortBy)) qs.Add($"sortBy={Uri.EscapeDataString(sortBy.Trim())}");
        if (!string.IsNullOrWhiteSpace(sortDir)) qs.Add($"sortDir={Uri.EscapeDataString(sortDir.Trim())}");

        return SendAsync<List<ItemDto>>(HttpMethod.Get, $"/api/master/items/all-filtered?{string.Join("&", qs)}", null, ct);
    }

    public Task<ApiResponse<ItemsSummaryDto>> GetItemsSummaryAsync(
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
        string? pemasok = null)
    {
        var qs = new List<string> { $"includeInactive={includeInactive.ToString().ToLowerInvariant()}" };
        if (!string.IsNullOrWhiteSpace(query)) qs.Add($"q={Uri.EscapeDataString(query.Trim())}");
        if (!string.IsNullOrWhiteSpace(divisi)) qs.Add($"divisi={Uri.EscapeDataString(divisi.Trim())}");
        if (!string.IsNullOrWhiteSpace(kelompok)) qs.Add($"kelompok={Uri.EscapeDataString(kelompok.Trim())}");
        if (!string.IsNullOrWhiteSpace(satuan)) qs.Add($"satuan={Uri.EscapeDataString(satuan.Trim())}");
        if (!string.IsNullOrWhiteSpace(rak)) qs.Add($"rak={Uri.EscapeDataString(rak.Trim())}");
        if (!string.IsNullOrWhiteSpace(pemasok)) qs.Add($"pemasok={Uri.EscapeDataString(pemasok.Trim())}");
        if (!string.IsNullOrWhiteSpace(jenis)) qs.Add($"jenis={Uri.EscapeDataString(jenis.Trim())}");
        if (!string.IsNullOrWhiteSpace(konsinyasi)) qs.Add($"konsinyasi={Uri.EscapeDataString(konsinyasi.Trim())}");
        if (!string.IsNullOrWhiteSpace(stockStatus)) qs.Add($"stockStatus={Uri.EscapeDataString(stockStatus.Trim())}");
        if (refresh) qs.Add("refresh=true");

        return SendAsync<ItemsSummaryDto>(HttpMethod.Get, $"/api/master/items/summary?{string.Join("&", qs)}", null, ct);
    }

    public Task<ApiResponse<BulkOperationResultDto>> BulkUpdateItemStatusAsync(BulkItemStatusRequest request, CancellationToken ct = default) =>
        SendAsync<BulkOperationResultDto>(HttpMethod.Post, "/api/master/items/bulk-status", request, ct);

    public Task<ApiResponse<BulkOperationResultDto>> BulkUpdateItemAttributesAsync(BulkItemAttributesRequest request, CancellationToken ct = default) =>
        SendAsync<BulkOperationResultDto>(HttpMethod.Post, "/api/master/items/bulk-attributes", request, ct);

    public Task<ApiResponse<BulkOperationResultDto>> BulkUpdateItemPricingAsync(BulkItemPricingRequest request, CancellationToken ct = default) =>
        SendAsync<BulkOperationResultDto>(HttpMethod.Post, "/api/master/items/bulk-pricing", request, ct);

    public Task<ApiResponse<BulkOperationResultDto>> BulkDeleteItemsAsync(BulkDeleteRequest request, CancellationToken ct = default) =>
        SendAsync<BulkOperationResultDto>(HttpMethod.Post, "/api/master/items/bulk-delete", request, ct);

    public Task<ApiResponse<byte[]>> DownloadBarcodePdfAsync(BarcodePdfRequest request, CancellationToken ct = default) =>
        PostDownloadBytesAsync("/api/master/items/barcode-pdf", request, ct);

    public Task<ApiResponse<byte[]>> DownloadSelectedItemsPdfAsync(ItemsExportPdfRequest request, CancellationToken ct = default) =>
        PostDownloadBytesAsync("/api/master/items/export-pdf", request, ct);

    // ==================== SUPPLIERS (MN0067) ====================
    public Task<ApiResponse<List<SupplierListItemDto>>> GetSuppliersAsync(string? q = null, string? kota = null, string? status = null, string? debt = null, string? sortBy = null, string? sortDir = null, CancellationToken ct = default)
    {
        var qs = new List<string>();
        if (!string.IsNullOrWhiteSpace(q)) qs.Add($"q={Uri.EscapeDataString(q.Trim())}");
        if (!string.IsNullOrWhiteSpace(kota)) qs.Add($"kota={Uri.EscapeDataString(kota.Trim())}");
        if (!string.IsNullOrWhiteSpace(status)) qs.Add($"status={Uri.EscapeDataString(status.Trim())}");
        if (!string.IsNullOrWhiteSpace(debt)) qs.Add($"debt={Uri.EscapeDataString(debt.Trim())}");
        if (!string.IsNullOrWhiteSpace(sortBy)) qs.Add($"sortBy={Uri.EscapeDataString(sortBy.Trim())}");
        if (!string.IsNullOrWhiteSpace(sortDir)) qs.Add($"sortDir={Uri.EscapeDataString(sortDir.Trim())}");
        var ep = qs.Count == 0 ? "/api/master/suppliers" : $"/api/master/suppliers?{string.Join("&", qs)}";
        return SendAsync<List<SupplierListItemDto>>(HttpMethod.Get, ep, null, ct);
    }

    public Task<ApiResponse<SupplierSummaryDto>> GetSuppliersSummaryAsync(CancellationToken ct = default) =>
        SendAsync<SupplierSummaryDto>(HttpMethod.Get, "/api/master/suppliers/summary", null, ct);

    public Task<ApiResponse<NextCodeDto>> GetNextSupplierCodeAsync(CancellationToken ct = default) =>
        SendAsync<NextCodeDto>(HttpMethod.Get, "/api/master/suppliers/next-code", null, ct);

    public Task<ApiResponse<SupplierDetailDto>> GetSupplierDetailAsync(string kode, CancellationToken ct = default) =>
        SendAsync<SupplierDetailDto>(HttpMethod.Get, $"/api/master/suppliers/{Uri.EscapeDataString(kode.Trim())}", null, ct);

    public Task<ApiResponse<object>> UpsertSupplierAsync(UpsertSupplierRequest req, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Post, "/api/master/suppliers", req, ct);

    public Task<ApiResponse<object>> DeleteSupplierAsync(string kode, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, $"/api/master/suppliers/{Uri.EscapeDataString(kode.Trim())}", null, ct);

    public Task<ApiResponse<BulkOperationResultDto>> BulkSupplierStatusAsync(PartnerBulkStatusRequest req, CancellationToken ct = default) =>
        SendAsync<BulkOperationResultDto>(HttpMethod.Post, "/api/master/suppliers/bulk-status", req, ct);

    public Task<ApiResponse<BulkOperationResultDto>> BulkDeleteSuppliersAsync(PartnerBulkDeleteRequest req, CancellationToken ct = default) =>
        SendAsync<BulkOperationResultDto>(HttpMethod.Post, "/api/master/suppliers/bulk-delete", req, ct);

    public Task<ApiResponse<byte[]>> DownloadSuppliersPdfAsync(PartnersExportPdfRequest req, CancellationToken ct = default) =>
        PostDownloadBytesAsync("/api/master/suppliers/export-pdf", req, ct);

    // ==================== CUSTOMERS (MN0068) ====================
    public Task<ApiResponse<List<CustomerListItemDto>>> GetCustomersAsync(string? q = null, string? kota = null, string? plevel = null, string? memberStatus = null, string? status = null, string? sortBy = null, string? sortDir = null, CancellationToken ct = default)
    {
        var qs = new List<string>();
        if (!string.IsNullOrWhiteSpace(q)) qs.Add($"q={Uri.EscapeDataString(q.Trim())}");
        if (!string.IsNullOrWhiteSpace(kota)) qs.Add($"kota={Uri.EscapeDataString(kota.Trim())}");
        if (!string.IsNullOrWhiteSpace(plevel)) qs.Add($"plevel={Uri.EscapeDataString(plevel.Trim())}");
        if (!string.IsNullOrWhiteSpace(memberStatus)) qs.Add($"memberStatus={Uri.EscapeDataString(memberStatus.Trim())}");
        if (!string.IsNullOrWhiteSpace(status)) qs.Add($"status={Uri.EscapeDataString(status.Trim())}");
        if (!string.IsNullOrWhiteSpace(sortBy)) qs.Add($"sortBy={Uri.EscapeDataString(sortBy.Trim())}");
        if (!string.IsNullOrWhiteSpace(sortDir)) qs.Add($"sortDir={Uri.EscapeDataString(sortDir.Trim())}");
        var ep = qs.Count == 0 ? "/api/master/customers" : $"/api/master/customers?{string.Join("&", qs)}";
        return SendAsync<List<CustomerListItemDto>>(HttpMethod.Get, ep, null, ct);
    }

    public Task<ApiResponse<CustomerSummaryDto>> GetCustomersSummaryAsync(CancellationToken ct = default) =>
        SendAsync<CustomerSummaryDto>(HttpMethod.Get, "/api/master/customers/summary", null, ct);

    public Task<ApiResponse<NextCodeDto>> GetNextCustomerCodeAsync(CancellationToken ct = default) =>
        SendAsync<NextCodeDto>(HttpMethod.Get, "/api/master/customers/next-code", null, ct);

    public Task<ApiResponse<CustomerDetailDto>> GetCustomerDetailAsync(string kode, CancellationToken ct = default) =>
        SendAsync<CustomerDetailDto>(HttpMethod.Get, $"/api/master/customers/{Uri.EscapeDataString(kode.Trim())}", null, ct);

    public Task<ApiResponse<object>> UpsertCustomerAsync(UpsertCustomerRequest req, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Post, "/api/master/customers", req, ct);

    public Task<ApiResponse<object>> DeleteCustomerAsync(string kode, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, $"/api/master/customers/{Uri.EscapeDataString(kode.Trim())}", null, ct);

    public string GetCustomerImageUrl(string kode) =>
        $"{_baseUrl.TrimEnd('/')}/api/master/customers/{Uri.EscapeDataString(kode.Trim())}/image";

    public async Task<ApiResponse<object>> UploadCustomerImageAsync(string kode, string filePath, CancellationToken ct = default)
    {
        try
        {
            using var form = new MultipartFormDataContent();
            await using var fs = File.OpenRead(filePath);
            using var fileContent = new StreamContent(fs);
            form.Add(fileContent, "file", Path.GetFileName(filePath));
            using var req = CreateRequest(HttpMethod.Post, $"/api/master/customers/{Uri.EscapeDataString(kode.Trim())}/image");
            req.Content = form;
            using var resp = await _http.SendAsync(req, ct);
            return await ParseResponseAsync<object>(resp, ct);
        }
        catch (Exception ex)
        {
            return new ApiResponse<object> { Success = false, Error = ex.Message };
        }
    }

    public Task<ApiResponse<object>> DeleteCustomerImageAsync(string kode, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, $"/api/master/customers/{Uri.EscapeDataString(kode.Trim())}/image", null, ct);

    public Task<ApiResponse<BulkOperationResultDto>> BulkCustomerStatusAsync(PartnerBulkStatusRequest req, CancellationToken ct = default) =>
        SendAsync<BulkOperationResultDto>(HttpMethod.Post, "/api/master/customers/bulk-status", req, ct);

    public Task<ApiResponse<BulkOperationResultDto>> BulkCustomerOptionsAsync(CustomerBulkOptionsRequest req, CancellationToken ct = default) =>
        SendAsync<BulkOperationResultDto>(HttpMethod.Post, "/api/master/customers/bulk-options", req, ct);

    public Task<ApiResponse<BulkOperationResultDto>> BulkDeleteCustomersAsync(PartnerBulkDeleteRequest req, CancellationToken ct = default) =>
        SendAsync<BulkOperationResultDto>(HttpMethod.Post, "/api/master/customers/bulk-delete", req, ct);

    public Task<ApiResponse<byte[]>> DownloadMemberCardsPdfAsync(MemberCardPdfRequest req, CancellationToken ct = default) =>
        PostDownloadBytesAsync("/api/master/customers/member-cards-pdf", req, ct);

    public Task<ApiResponse<byte[]>> DownloadCustomersPdfAsync(PartnersExportPdfRequest req, CancellationToken ct = default) =>
        PostDownloadBytesAsync("/api/master/customers/export-pdf", req, ct);

    public Task<ApiResponse<CustomerLoyaltyHistoryDto>> GetCustomerLoyaltyHistoryAsync(string kode, CancellationToken ct = default) =>
        SendAsync<CustomerLoyaltyHistoryDto>(HttpMethod.Get, $"/api/master/customers/{Uri.EscapeDataString(kode.Trim())}/loyalty-history", null, ct);

    public Task<ApiResponse<BulkOperationResultDto>> ResetCustomerPointsAsync(ResetPointsRequest req, CancellationToken ct = default) =>
        SendAsync<BulkOperationResultDto>(HttpMethod.Post, "/api/master/customers/points/reset", req, ct);

    public Task<ApiResponse<BulkOperationResultDto>> ExtendCustomerExpiredAsync(ExtendExpiredRequest req, CancellationToken ct = default) =>
        SendAsync<BulkOperationResultDto>(HttpMethod.Post, "/api/master/customers/extend-expired", req, ct);

    // ==================== EMPLOYEES (MN0069) ====================
    public Task<ApiResponse<EmployeeDetailDto>> GetEmployeeDetailAsync(string kode, CancellationToken ct = default) =>
        SendAsync<EmployeeDetailDto>(HttpMethod.Get, $"/api/master/employees/{Uri.EscapeDataString(kode.Trim())}/detail", null, ct);

    public Task<ApiResponse<object>> AdjustEmployeePointsAsync(string kode, EmployeePointAdjustRequest req, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Post, $"/api/master/employees/{Uri.EscapeDataString(kode.Trim())}/points", req, ct);

    public Task<ApiResponse<BulkOperationResultDto>> ResetEmployeePointsAsync(ResetPointsRequest req, CancellationToken ct = default) =>
        SendAsync<BulkOperationResultDto>(HttpMethod.Post, "/api/master/employees/points/reset", req, ct);

    public Task<ApiResponse<BulkOperationResultDto>> BulkEmployeeStatusAsync(PartnerBulkStatusRequest req, CancellationToken ct = default) =>
        SendAsync<BulkOperationResultDto>(HttpMethod.Post, "/api/master/employees/bulk-status", req, ct);

    public Task<ApiResponse<BulkOperationResultDto>> BulkEmployeeCommissionAsync(EmployeeBulkCommissionRequest req, CancellationToken ct = default) =>
        SendAsync<BulkOperationResultDto>(HttpMethod.Post, "/api/master/employees/bulk-commission", req, ct);

    public Task<ApiResponse<BulkOperationResultDto>> BulkDeleteEmployeesAsync(PartnerBulkDeleteRequest req, CancellationToken ct = default) =>
        SendAsync<BulkOperationResultDto>(HttpMethod.Post, "/api/master/employees/bulk-delete", req, ct);

    public Task<ApiResponse<LoyaltySettingsDto>> GetLoyaltySettingsAsync(CancellationToken ct = default) =>
        SendAsync<LoyaltySettingsDto>(HttpMethod.Get, "/api/app/loyalty-settings", null, ct);

    public Task<ApiResponse<LoyaltySettingsDto>> UpdateLoyaltySettingsAsync(LoyaltySettingsDto req, CancellationToken ct = default) =>
        SendAsync<LoyaltySettingsDto>(HttpMethod.Put, "/api/app/loyalty-settings", req, ct);
    public Task<ApiResponse<List<EmployeeListItemDto>>> GetEmployeesAsync(string? q = null, string? jabatan = null, string? status = null, string? sortBy = null, string? sortDir = null, CancellationToken ct = default)
    {
        var qs = new List<string>();
        if (!string.IsNullOrWhiteSpace(q)) qs.Add($"q={Uri.EscapeDataString(q.Trim())}");
        if (!string.IsNullOrWhiteSpace(jabatan)) qs.Add($"jabatan={Uri.EscapeDataString(jabatan.Trim())}");
        if (!string.IsNullOrWhiteSpace(status)) qs.Add($"status={Uri.EscapeDataString(status.Trim())}");
        if (!string.IsNullOrWhiteSpace(sortBy)) qs.Add($"sortBy={Uri.EscapeDataString(sortBy.Trim())}");
        if (!string.IsNullOrWhiteSpace(sortDir)) qs.Add($"sortDir={Uri.EscapeDataString(sortDir.Trim())}");
        var ep = qs.Count == 0 ? "/api/master/employees" : $"/api/master/employees?{string.Join("&", qs)}";
        return SendAsync<List<EmployeeListItemDto>>(HttpMethod.Get, ep, null, ct);
    }

    public Task<ApiResponse<EmployeeSummaryDto>> GetEmployeesSummaryAsync(CancellationToken ct = default) =>
        SendAsync<EmployeeSummaryDto>(HttpMethod.Get, "/api/master/employees/summary", null, ct);

    public Task<ApiResponse<NextCodeDto>> GetNextEmployeeCodeAsync(CancellationToken ct = default) =>
        SendAsync<NextCodeDto>(HttpMethod.Get, "/api/master/employees/next-code", null, ct);

    public Task<ApiResponse<object>> UpsertEmployeeAsync(UpsertEmployeeRequest req, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Post, "/api/master/employees", req, ct);

    public Task<ApiResponse<object>> DeleteEmployeeAsync(string kode, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, $"/api/master/employees/{Uri.EscapeDataString(kode.Trim())}", null, ct);

    public string GetEmployeeImageUrl(string kode) =>
        $"{_baseUrl.TrimEnd('/')}/api/master/employees/{Uri.EscapeDataString(kode.Trim())}/image";

    public async Task<ApiResponse<object>> UploadEmployeeImageAsync(string kode, string filePath, CancellationToken ct = default)
    {
        try
        {
            using var form = new MultipartFormDataContent();
            await using var fs = File.OpenRead(filePath);
            using var fileContent = new StreamContent(fs);
            form.Add(fileContent, "file", Path.GetFileName(filePath));
            using var req = CreateRequest(HttpMethod.Post, $"/api/master/employees/{Uri.EscapeDataString(kode.Trim())}/image");
            req.Content = form;
            using var resp = await _http.SendAsync(req, ct);
            return await ParseResponseAsync<object>(resp, ct);
        }
        catch (Exception ex) { return new ApiResponse<object> { Success = false, Error = ex.Message }; }
    }

    public Task<ApiResponse<object>> DeleteEmployeeImageAsync(string kode, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, $"/api/master/employees/{Uri.EscapeDataString(kode.Trim())}/image", null, ct);

    public Task<ApiResponse<MasterLookupsDto>> GetMasterLookupsAsync(bool refresh = false, CancellationToken ct = default) =>
        SendAsync<MasterLookupsDto>(HttpMethod.Get, refresh ? "/api/master/lookups?refresh=true" : "/api/master/lookups", null, ct);

    public Task<ApiResponse<ScannedItemDto>> ScanItemAsync(string code, CancellationToken ct = default) =>
        SendAsync<ScannedItemDto>(HttpMethod.Get, $"/api/master/items/scan/{Uri.EscapeDataString(code.Trim())}", null, ct);

    public Task<ApiResponse<NextPluDto>> GetNextPluAsync(string? divisi = null, string? kelompok = null, CancellationToken ct = default)
    {
        var qs = new List<string>();
        if (!string.IsNullOrWhiteSpace(divisi)) qs.Add($"divisi={Uri.EscapeDataString(divisi.Trim())}");
        if (!string.IsNullOrWhiteSpace(kelompok)) qs.Add($"kelompok={Uri.EscapeDataString(kelompok.Trim())}");
        var ep = qs.Count == 0 ? "/api/master/items/next-plu" : $"/api/master/items/next-plu?{string.Join("&", qs)}";
        return SendAsync<NextPluDto>(HttpMethod.Get, ep, null, ct);
    }

    public Task<ApiResponse<ItemDetailResponse>> GetItemDetailAsync(string kode, CancellationToken ct = default) =>
        SendAsync<ItemDetailResponse>(HttpMethod.Get, $"/api/master/items/{Uri.EscapeDataString(kode)}", null, ct);

    public Task<ApiResponse<object>> UpsertItemAsync(UpsertItemRequest request, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Post, "/api/master/items", request, ct);

    public Task<ApiResponse<object>> DeleteItemAsync(string kode, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, $"/api/master/items/{Uri.EscapeDataString(kode)}", null, ct);

    public Task<ApiResponse<object>> UpdateItemPricingAsync(string kode, ItemPricingRequest request, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Put, $"/api/master/items/{Uri.EscapeDataString(kode)}/pricing", request, ct);

    public Task<ApiResponse<object>> AddItemUnitAsync(string kode, UnitConversionRequest request, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Post, $"/api/master/items/{Uri.EscapeDataString(kode)}/units", request, ct);

    public Task<ApiResponse<object>> DeleteItemUnitAsync(string kode, string satuan, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, $"/api/master/items/{Uri.EscapeDataString(kode)}/units/{Uri.EscapeDataString(satuan)}", null, ct);

    public Task<ApiResponse<object>> UpdateItemBundleAsync(string kode, List<BundleComponentRequest> components, bool syncHpp = false, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Put, $"/api/master/items/{Uri.EscapeDataString(kode)}/bundle?syncHpp={syncHpp.ToString().ToLowerInvariant()}", components, ct);

    public Task<ApiResponse<object>> DeleteItemImageAsync(string kode, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, $"/api/master/items/{Uri.EscapeDataString(kode)}/image", null, ct);

    public async Task<ApiResponse<object>> UploadItemImageAsync(string kode, string filePath, CancellationToken ct = default)
    {
        try
        {
            using var form = new MultipartFormDataContent();
            await using var fs = File.OpenRead(filePath);
            using var fileContent = new StreamContent(fs);
            form.Add(fileContent, "file", Path.GetFileName(filePath));

            using var req = CreateRequest(HttpMethod.Post, $"/api/master/items/{Uri.EscapeDataString(kode)}/image");
            req.Content = form;

            using var resp = await _http.SendAsync(req, ct);
            return await ParseResponseAsync<object>(resp, ct);
        }
        catch (Exception ex)
        {
            return new ApiResponse<object> { Success = false, Error = ex.Message };
        }
    }

    public async Task<ApiResponse<List<DataRowItem>>> GetRowsAsync(string endpoint, CancellationToken ct = default)
    {
        var raw = await SendAsync<List<Dictionary<string, JsonElement>>>(HttpMethod.Get, endpoint, null, ct);
        if (!raw.Success || raw.Data is null)
            return new ApiResponse<List<DataRowItem>> { Success = false, Error = raw.Error, Meta = raw.Meta };

        var rows = raw.Data.Select(d => new DataRowItem(d)).ToList();
        return new ApiResponse<List<DataRowItem>> { Success = true, Data = rows, Meta = raw.Meta };
    }

    public async Task<ApiResponse<DataRowItem>> GetRowAsync(string endpoint, CancellationToken ct = default)
    {
        var raw = await SendAsync<Dictionary<string, JsonElement>>(HttpMethod.Get, endpoint, null, ct);
        if (!raw.Success || raw.Data is null)
            return new ApiResponse<DataRowItem> { Success = false, Error = raw.Error, Meta = raw.Meta };

        return new ApiResponse<DataRowItem> { Success = true, Data = new DataRowItem(raw.Data), Meta = raw.Meta };
    }

    public Task<ApiResponse<object>> PostAsync(string endpoint, object? body = null, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Post, endpoint, body, ct);

    public Task<ApiResponse<object>> PutAsync(string endpoint, object? body = null, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Put, endpoint, body, ct);

    public Task<ApiResponse<object>> DeleteAsync(string endpoint, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, endpoint, null, ct);

    public async Task<string> DownloadCsvAsync(string endpoint, CancellationToken ct = default)
    {
        using var req = CreateRequest(HttpMethod.Get, endpoint);
        using var resp = await _http.SendAsync(req, ct);
        if (resp.StatusCode == HttpStatusCode.Unauthorized)
            UnauthorizedOccurred?.Invoke(this, EventArgs.Empty);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadAsStringAsync(ct);
    }

    public Task<ApiResponse<byte[]>> DownloadExcelExportAsync(
        string sheets = "all",
        string format = "xlsx",
        bool includeInactive = false,
        CancellationToken ct = default)
    {
        var qs = $"/api/admin/excel/export?sheets={Uri.EscapeDataString(string.IsNullOrWhiteSpace(sheets) ? "all" : sheets)}" +
                 $"&format={Uri.EscapeDataString(format)}&includeInactive={includeInactive.ToString().ToLowerInvariant()}";
        return DownloadBytesAsync(qs, ct);
    }

    public Task<ApiResponse<byte[]>> DownloadExcelTemplateAsync(
        string sheets = "all",
        string format = "xlsx",
        CancellationToken ct = default)
    {
        var qs = $"/api/admin/excel/template?sheets={Uri.EscapeDataString(string.IsNullOrWhiteSpace(sheets) ? "all" : sheets)}" +
                 $"&format={Uri.EscapeDataString(format)}";
        return DownloadBytesAsync(qs, ct);
    }

    public Task<ApiResponse<byte[]>> DownloadBackupAsync(string fileName, CancellationToken ct = default) =>
        DownloadBytesAsync($"/api/admin/backups/{Uri.EscapeDataString(fileName)}/download", ct);

    public Task<ApiResponse<object>> DeleteBackupAsync(string fileName, CancellationToken ct = default) =>
        DeleteAsync($"/api/admin/backups/{Uri.EscapeDataString(fileName)}", ct);

    public Task<ApiResponse<NextCodeDto>> GetNextCodeAsync(string endpoint, CancellationToken ct = default) =>
        SendAsync<NextCodeDto>(HttpMethod.Get, endpoint, null, ct);

    public async Task<ApiResponse<ExcelImportResultDto>> ImportExcelAsync(
        string filePath,
        bool dryRun = true,
        string sheets = "all",
        bool updateExisting = true,
        bool updateStock = false,
        CancellationToken ct = default)
    {
        try
        {
            using var form = new MultipartFormDataContent();
            await using var fs = File.OpenRead(filePath);
            using var fileContent = new StreamContent(fs);
            form.Add(fileContent, "file", Path.GetFileName(filePath));

            var qs = $"/api/admin/excel/import?dryRun={dryRun.ToString().ToLowerInvariant()}" +
                     $"&sheets={Uri.EscapeDataString(string.IsNullOrWhiteSpace(sheets) ? "all" : sheets)}" +
                     $"&updateExisting={updateExisting.ToString().ToLowerInvariant()}" +
                     $"&updateStock={updateStock.ToString().ToLowerInvariant()}";

            using var req = CreateRequest(HttpMethod.Post, qs);
            req.Content = form;

            using var resp = await _http.SendAsync(req, ct);
            return await ParseResponseAsync<ExcelImportResultDto>(resp, ct);
        }
        catch (Exception ex)
        {
            return new ApiResponse<ExcelImportResultDto> { Success = false, Error = ex.Message };
        }
    }

    public async Task<ApiResponse<byte[]>> DownloadBytesAsync(string endpoint, CancellationToken ct = default)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Get, endpoint);
            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseContentRead, ct);
            if (resp.StatusCode == HttpStatusCode.Unauthorized)
            {
                UnauthorizedOccurred?.Invoke(this, EventArgs.Empty);
                return new ApiResponse<byte[]>
                {
                    Success = false,
                    ErrorKind = ApiErrorKind.Unauthorized,
                    Error = "Sesi login telah berakhir. Silakan masuk kembali."
                };
            }

            if (resp.StatusCode == HttpStatusCode.Forbidden)
            {
                var errTxt = await resp.Content.ReadAsStringAsync(ct);
                return new ApiResponse<byte[]>
                {
                    Success = false,
                    ErrorKind = ApiErrorKind.ServerError,
                    Error = string.IsNullOrWhiteSpace(errTxt) ? "Akses ditolak untuk laporan ini." : errTxt
                };
            }

            if (!resp.IsSuccessStatusCode)
            {
                var errTxt = await resp.Content.ReadAsStringAsync(ct);
                return new ApiResponse<byte[]>
                {
                    Success = false,
                    ErrorKind = ApiErrorKind.ServerError,
                    Error = $"Gagal membuat dokumen PDF (HTTP {(int)resp.StatusCode}): {errTxt}"
                };
            }

            var bytes = await resp.Content.ReadAsByteArrayAsync(ct);
            return new ApiResponse<byte[]>
            {
                Success = true,
                Data = bytes
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException)
        {
            return new ApiResponse<byte[]>
            {
                Success = false,
                ErrorKind = ApiErrorKind.ApiUnreachable,
                Error = "Pembuatan PDF melebihi batas waktu. Coba persempit rentang tanggal atau filter."
            };
        }
        catch (HttpRequestException ex)
        {
            bool offline = !NetworkInterface.GetIsNetworkAvailable();
            return new ApiResponse<byte[]>
            {
                Success = false,
                ErrorKind = offline ? ApiErrorKind.NetworkOffline : ApiErrorKind.ApiUnreachable,
                Error = offline
                    ? "Tidak ada koneksi jaringan / internet."
                    : $"Server API ({_baseUrl}) tidak terhubung: {ex.Message}"
            };
        }
        catch (Exception ex)
        {
            return new ApiResponse<byte[]>
            {
                Success = false,
                ErrorKind = ApiErrorKind.ServerError,
                Error = ex.Message
            };
        }
    }

    private async Task<ApiResponse<byte[]>> PostDownloadBytesAsync(string endpoint, object body, CancellationToken ct = default)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, endpoint);
            req.Content = new StringContent(JsonSerializer.Serialize(body, JsonOptions), System.Text.Encoding.UTF8, "application/json");
            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseContentRead, ct);
            if (resp.StatusCode == HttpStatusCode.Unauthorized)
            {
                UnauthorizedOccurred?.Invoke(this, EventArgs.Empty);
                return new ApiResponse<byte[]> { Success = false, ErrorKind = ApiErrorKind.Unauthorized, Error = "Sesi login telah berakhir." };
            }
            if (!resp.IsSuccessStatusCode)
            {
                var errTxt = await resp.Content.ReadAsStringAsync(ct);
                return new ApiResponse<byte[]> { Success = false, ErrorKind = ApiErrorKind.ServerError, Error = $"Gagal membuat PDF (HTTP {(int)resp.StatusCode}): {errTxt}" };
            }
            var bytes = await resp.Content.ReadAsByteArrayAsync(ct);
            return new ApiResponse<byte[]> { Success = true, Data = bytes };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new ApiResponse<byte[]> { Success = false, ErrorKind = ApiErrorKind.ApiUnreachable, Error = ex.Message };
        }
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string endpoint)
    {
        var url = endpoint.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            ? endpoint
            : $"{_baseUrl}{(endpoint.StartsWith('/') ? endpoint : "/" + endpoint)}";

        var req = new HttpRequestMessage(method, url);
        if (!string.IsNullOrWhiteSpace(_token))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);

        return req;
    }

    private async Task<ApiResponse<T>> SendAsync<T>(HttpMethod method, string endpoint, object? body, CancellationToken ct)
    {
        try
        {
            using var req = CreateRequest(method, endpoint);
            if (body is not null)
            {
                var json = JsonSerializer.Serialize(body, JsonOptions);
                req.Content = new StringContent(json, Encoding.UTF8, "application/json");
            }

            using var resp = await _http.SendAsync(req, ct);
            return await ParseResponseAsync<T>(resp, ct);
        }
        catch (TaskCanceledException) when (ct.IsCancellationRequested)
        {
            return new ApiResponse<T>
            {
                Success = false,
                ErrorKind = ApiErrorKind.None,
                Error = "Permintaan dibatalkan."
            };
        }
        catch (TaskCanceledException)
        {
            return new ApiResponse<T>
            {
                Success = false,
                ErrorKind = ApiErrorKind.ApiUnreachable,
                Error = "Koneksi ke server API melebihi batas waktu."
            };
        }
        catch (HttpRequestException ex)
        {
            bool offline = !NetworkInterface.GetIsNetworkAvailable();
            return new ApiResponse<T>
            {
                Success = false,
                ErrorKind = offline ? ApiErrorKind.NetworkOffline : ApiErrorKind.ApiUnreachable,
                Error = offline
                    ? "Tidak ada koneksi jaringan / internet."
                    : $"Server API ({_baseUrl}) tidak terhubung: {ex.Message}"
            };
        }
        catch (Exception ex)
        {
            return new ApiResponse<T> { Success = false, ErrorKind = ApiErrorKind.ServerError, Error = ex.Message };
        }
    }

    private async Task<ApiResponse<T>> ParseResponseAsync<T>(HttpResponseMessage resp, CancellationToken ct)
    {
        if (resp.StatusCode == HttpStatusCode.Unauthorized)
            UnauthorizedOccurred?.Invoke(this, EventArgs.Empty);

        var content = await resp.Content.ReadAsStringAsync(ct);
        if (string.IsNullOrWhiteSpace(content))
        {
            return new ApiResponse<T>
            {
                Success = resp.IsSuccessStatusCode,
                ErrorKind = ClassifyHttpError(resp.StatusCode, null),
                Error = resp.IsSuccessStatusCode ? null : $"HTTP {(int)resp.StatusCode} {resp.ReasonPhrase}"
            };
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<ApiResponse<T>>(content, JsonOptions);
            if (parsed is not null)
            {
                if (!resp.IsSuccessStatusCode && string.IsNullOrWhiteSpace(parsed.Error))
                    parsed.Error = $"HTTP {(int)resp.StatusCode} {resp.ReasonPhrase}";
                if (!parsed.Success)
                    parsed.ErrorKind = ClassifyHttpError(resp.StatusCode, parsed.Error);
                return parsed;
            }
        }
        catch (JsonException)
        {
            // Fall through to generic error message below
        }

        return new ApiResponse<T>
        {
            Success = false,
            ErrorKind = ClassifyHttpError(resp.StatusCode, content),
            Error = $"Respons server tidak valid (HTTP {(int)resp.StatusCode})."
        };
    }

    private static ApiErrorKind ClassifyHttpError(HttpStatusCode code, string? message)
    {
        if (code == HttpStatusCode.Unauthorized)
            return ApiErrorKind.Unauthorized;
        if (code == HttpStatusCode.ServiceUnavailable ||
            (!string.IsNullOrWhiteSpace(message) && message.Contains("Firebird", StringComparison.OrdinalIgnoreCase)))
            return ApiErrorKind.DatabaseDisconnected;
        if ((int)code >= 400)
            return ApiErrorKind.ServerError;
        return ApiErrorKind.None;
    }

    public Task<ApiResponse<byte[]>> DownloadCompanyLogoAsync(CancellationToken ct = default) =>
        DownloadBytesAsync("/api/admin/logo", ct);

    public Task<ApiResponse<object>> UploadCompanyLogoAsync(byte[] bytes, string fileName, CancellationToken ct = default) =>
        PostAsync("/api/admin/logo", new { base64 = Convert.ToBase64String(bytes), fileName }, ct);

    public Task<ApiResponse<object>> DeleteCompanyLogoAsync(CancellationToken ct = default) =>
        DeleteAsync("/api/admin/logo", ct);
}

