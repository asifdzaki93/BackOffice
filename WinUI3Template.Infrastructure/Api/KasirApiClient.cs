using System.Net;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.Json;
using WinUI3Template.Infrastructure.Api.Models;

namespace WinUI3Template.Infrastructure.Api;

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
        CancellationToken ct = default)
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
        if (!string.IsNullOrWhiteSpace(jenis)) qs.Add($"jenis={Uri.EscapeDataString(jenis.Trim())}");
        if (!string.IsNullOrWhiteSpace(konsinyasi)) qs.Add($"konsinyasi={Uri.EscapeDataString(konsinyasi.Trim())}");
        if (!string.IsNullOrWhiteSpace(stockStatus)) qs.Add($"stockStatus={Uri.EscapeDataString(stockStatus.Trim())}");
        if (!string.IsNullOrWhiteSpace(sortBy)) qs.Add($"sortBy={Uri.EscapeDataString(sortBy.Trim())}");
        if (!string.IsNullOrWhiteSpace(sortDir)) qs.Add($"sortDir={Uri.EscapeDataString(sortDir.Trim())}");
        if (refresh) qs.Add("refresh=true");

        return SendAsync<List<ItemDto>>(HttpMethod.Get, $"/api/master/items?{string.Join("&", qs)}", null, ct);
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
        CancellationToken ct = default)
    {
        var qs = new List<string> { $"includeInactive={includeInactive.ToString().ToLowerInvariant()}" };
        if (!string.IsNullOrWhiteSpace(query)) qs.Add($"q={Uri.EscapeDataString(query.Trim())}");
        if (!string.IsNullOrWhiteSpace(divisi)) qs.Add($"divisi={Uri.EscapeDataString(divisi.Trim())}");
        if (!string.IsNullOrWhiteSpace(kelompok)) qs.Add($"kelompok={Uri.EscapeDataString(kelompok.Trim())}");
        if (!string.IsNullOrWhiteSpace(jenis)) qs.Add($"jenis={Uri.EscapeDataString(jenis.Trim())}");
        if (!string.IsNullOrWhiteSpace(konsinyasi)) qs.Add($"konsinyasi={Uri.EscapeDataString(konsinyasi.Trim())}");
        if (!string.IsNullOrWhiteSpace(stockStatus)) qs.Add($"stockStatus={Uri.EscapeDataString(stockStatus.Trim())}");
        if (refresh) qs.Add("refresh=true");

        return SendAsync<ItemsSummaryDto>(HttpMethod.Get, $"/api/master/items/summary?{string.Join("&", qs)}", null, ct);
    }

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

    public Task<ApiResponse<object>> UpdateItemBundleAsync(string kode, List<BundleComponentRequest> components, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Put, $"/api/master/items/{Uri.EscapeDataString(kode)}/bundle", components, ct);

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
}

