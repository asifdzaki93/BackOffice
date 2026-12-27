using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;

namespace BackOffice.Infrastructure.Api;

public sealed record DiscoveredServer(
    string Url,
    string Host,
    int Port,
    string? ApiVersion,
    string? FirebirdVersion,
    string? TunnelPublicUrl,
    long LatencyMs);

/// <summary>
/// Port C# dari LanServerScanner.kt (BackOffice-android) untuk menemukan instance KasirApiService
/// di subnet LAN /24 lokal (port default 5050) serta memvalidasi URL via GET /api/app/health.
/// </summary>
public static class LanServerScanner
{
    public const int DefaultLanPort = 5050;
    private const int TcpTimeoutMs = 260;
    private const int MaxConcurrency = 28;

    public static string NormalizeBaseUrl(string? raw)
    {
        var input = (raw ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(input))
            return "http://localhost:5050";

        // Strip trailing /swagger or /api
        input = input.TrimEnd('/');
        if (input.EndsWith("/swagger", StringComparison.OrdinalIgnoreCase))
            input = input[..^8].TrimEnd('/');
        if (input.EndsWith("/api", StringComparison.OrdinalIgnoreCase))
            input = input[..^4].TrimEnd('/');

        if (!input.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !input.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            var hostOnly = input.Split('/')[0].Split(':')[0];
            bool isLocal = IsPrivateOrLocalHost(hostOnly) || input.Contains(":5050", StringComparison.OrdinalIgnoreCase);
            input = (isLocal ? "http://" : "https://") + input;
        }
        return input.TrimEnd('/');
    }

    public static bool IsPrivateOrLocalHost(string host)
    {
        if (string.IsNullOrWhiteSpace(host)) return false;
        var h = host.Trim().ToLowerInvariant();
        if (h is "localhost" or "127.0.0.1" or "::1" || h.EndsWith(".local") || h.EndsWith(".lan"))
            return true;

        if (!IPAddress.TryParse(h, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork)
            return false;

        var b = ip.GetAddressBytes();
        return b[0] == 10
            || b[0] == 127
            || (b[0] == 192 && b[1] == 168)
            || (b[0] == 169 && b[1] == 254)
            || (b[0] == 172 && b[1] >= 16 && b[1] <= 31);
    }

    public static async Task<List<DiscoveredServer>> ScanLocalNetworkAsync(
        int port = DefaultLanPort,
        IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        var results = new List<DiscoveredServer>();
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "127.0.0.1" };

        foreach (var prefix in GetLocalIpv4Prefixes())
        {
            for (int i = 1; i <= 254; i++)
                candidates.Add($"{prefix}.{i}");
        }

        progress?.Report($"Memindai {candidates.Count} alamat pada port {port}...");
        using var sem = new SemaphoreSlim(MaxConcurrency, MaxConcurrency);
        using var http = new HttpClient { Timeout = TimeSpan.FromMilliseconds(2200) };
        var bag = new System.Collections.Concurrent.ConcurrentBag<DiscoveredServer>();

        var tasks = candidates.Select(async host =>
        {
            await sem.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                if (!await IsPortOpenAsync(host, port, ct).ConfigureAwait(false))
                    return;

                var verified = await VerifyHealthAsync(http, $"http://{host}:{port}", host, port, ct).ConfigureAwait(false);
                if (verified is not null)
                    bag.Add(verified);
            }
            catch
            {
                // Abaikan host yang tidak merespons.
            }
            finally
            {
                sem.Release();
            }
        });

        await Task.WhenAll(tasks).ConfigureAwait(false);
        results.AddRange(bag.OrderBy(r => r.Host == "127.0.0.1" ? 0 : 1).ThenBy(r => r.LatencyMs));
        return results;
    }

    public static async Task<DiscoveredServer?> VerifyUrlAsync(string rawUrl, CancellationToken ct = default)
    {
        var normalized = NormalizeBaseUrl(rawUrl);
        if (!Uri.TryCreate(normalized, UriKind.Absolute, out var uri))
            return null;
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        return await VerifyHealthAsync(http, normalized, uri.Host, uri.Port, ct).ConfigureAwait(false);
    }

    private static async Task<bool> IsPortOpenAsync(string host, int port, CancellationToken ct)
    {
        using var tcp = new TcpClient();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TcpTimeoutMs);
        try
        {
            await tcp.ConnectAsync(host, port, cts.Token).ConfigureAwait(false);
            return tcp.Connected;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<DiscoveredServer?> VerifyHealthAsync(HttpClient http, string baseUrl, string host, int port, CancellationToken ct)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        using var resp = await http.GetAsync($"{baseUrl.TrimEnd('/')}/api/app/health", ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode) return null;
        var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        sw.Stop();
        if (string.IsNullOrWhiteSpace(text) || text.TrimStart().StartsWith('<'))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
            {
                var status = data.TryGetProperty("status", out var s) ? s.GetString() : null;
                var apiVer = data.TryGetProperty("apiVersion", out var av) ? av.GetString() : null;
                var fbVer = data.TryGetProperty("firebirdVersion", out var fv) ? fv.GetString() : null;
                var pubUrl = data.TryGetProperty("publicUrl", out var pu) ? pu.GetString() : null;
                if (!string.IsNullOrWhiteSpace(status) || !string.IsNullOrWhiteSpace(fbVer))
                    return new DiscoveredServer(baseUrl, host, port, apiVer, fbVer, pubUrl, sw.ElapsedMilliseconds);
            }
        }
        catch
        {
            // Bukan JSON valid.
        }
        return null;
    }

    private static List<string> GetLocalIpv4Prefixes()
    {
        var prefixes = new List<string>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    var b = ua.Address.GetAddressBytes();
                    if (b[0] == 10 || (b[0] == 192 && b[1] == 168) || (b[0] == 172 && b[1] >= 16 && b[1] <= 31))
                    {
                        var prefix = $"{b[0]}.{b[1]}.{b[2]}";
                        if (!prefixes.Contains(prefix)) prefixes.Add(prefix);
                    }
                }
            }
        }
        catch
        {
            // Abaikan error enumerasi NIC.
        }
        return prefixes;
    }
}

