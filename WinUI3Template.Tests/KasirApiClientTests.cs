using System.Net;
using System.Text;
using WinUI3Template.Infrastructure.Api;
using Xunit;

namespace WinUI3Template.Tests;

public sealed class KasirApiClientTests
{
    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;
        public HttpRequestMessage? LastRequest { get; private set; }

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) => _handler = handler;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(_handler(request));
        }
    }

    [Fact]
    public async Task LoginAsync_ParsesTokenAndMenus_AndSetsBaseUrl()
    {
        var json = """
        {
          "success": true,
          "data": {
            "token": "jwt-123",
            "user": { "usrId": "admin", "kodeKaryawan": "ADM", "namaKaryawan": "Administrator", "usrLevel": "Administrator" },
            "menus": [{ "idMenu": "MN0066", "namaMenu": "Barang", "tampil": 1 }]
          },
          "error": null
        }
        """;

        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });

        var client = new KasirApiClient(new HttpClient(handler));
        client.SetBaseUrl("http://192.168.1.10:5050/");

        var res = await client.LoginAsync("admin", "admin123");

        Assert.True(res.Success);
        Assert.NotNull(res.Data);
        Assert.Equal("jwt-123", res.Data.Token);
        Assert.Equal("Administrator", res.Data.User.UsrLevel);
        Assert.Single(res.Data.Menus);
        Assert.Equal("http://192.168.1.10:5050/api/auth/login", handler.LastRequest?.RequestUri?.ToString());
    }

    [Fact]
    public async Task GetItemsAsync_SendsBearerHeader_AndParsesPagedMeta()
    {
        var json = """
        {
          "success": true,
          "data": [
            { "BID": 1, "KODE_BARANG": "BRG001", "NAMA_BARANG": "Kopi Susu", "SATUAN": "PCS", "STOK_AKHIR": 12, "HRG_BELI": 5000, "HRG_JUAL": 8000, "AKTIF": 1 }
          ],
          "meta": { "total": 1, "page": 1, "limit": 50, "totalPages": 1, "hasMore": false },
          "error": null
        }
        """;

        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });

        var client = new KasirApiClient(new HttpClient(handler));
        client.SetToken("my-jwt");

        var res = await client.GetItemsAsync(query: "Kopi", page: 1, limit: 50);

        Assert.Equal("Bearer", handler.LastRequest?.Headers.Authorization?.Scheme);
        Assert.Equal("my-jwt", handler.LastRequest?.Headers.Authorization?.Parameter);
        Assert.True(res.Success);
        Assert.Single(res.Data!);
        Assert.Equal("BRG001", res.Data![0].KodeBarang);
        Assert.Equal(8000m, res.Data[0].HrgJual);
        Assert.Equal(1, res.Meta?.Total);
    }

    [Fact]
    public async Task UnauthorizedResponse_RaisesUnauthorizedOccurredEvent()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent("{\"success\":false,\"error\":\"Unauthorized\"}", Encoding.UTF8, "application/json")
        });

        var client = new KasirApiClient(new HttpClient(handler));
        bool triggered = false;
        client.UnauthorizedOccurred += (_, _) => triggered = true;

        var res = await client.GetDashboardAsync();

        Assert.False(res.Success);
        Assert.True(triggered);
    }

    [Fact]
    public async Task FileService_SaveAsyncAndReadAsync_WorkViaInterfaceWithoutNotImplemented()
    {
        WinUI3Template.Infrastructure.Contracts.Services.IFileService fs =
            new WinUI3Template.Infrastructure.Services.FileService();
        var tempDir = Path.Combine(Path.GetTempPath(), "WinUI3TemplateTests_" + Guid.NewGuid().ToString("N"));
        try
        {
            var payload = new Dictionary<string, string> { ["KasirApiServerUrl"] = "http://localhost:5050" };
            var saved = await fs.SaveAsync(tempDir, "settings.json", payload, indent: true);
            Assert.NotNull(saved);

            var loaded = await fs.ReadAsync<Dictionary<string, string>>(tempDir, "settings.json");
            Assert.NotNull(loaded);
            Assert.Equal("http://localhost:5050", loaded!["KasirApiServerUrl"]);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task ServiceUnavailable_SetsDatabaseDisconnectedErrorKind()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("{\"success\":false,\"error\":\"Firebird disconnected\"}", Encoding.UTF8, "application/json")
        });

        var client = new KasirApiClient(new HttpClient(handler));
        var res = await client.GetDashboardAsync(DateTime.Today.AddDays(-6), DateTime.Today);

        Assert.False(res.Success);
        Assert.Equal(WinUI3Template.Infrastructure.Api.Models.ApiErrorKind.DatabaseDisconnected, res.ErrorKind);
    }

    [Fact]
    public void DataRowItem_MapsViewJualTotalJualAndPaymentMethod()
    {
        var json = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, System.Text.Json.JsonElement>>(
            "{\"NOTRANS\":\"TS001\",\"TOTALJUAL\":25000,\"NILAI_KARTU\":25000,\"STATUS_TERBAYAR\":1}")!;
        var row = new WinUI3Template.Infrastructure.Api.Models.DataRowItem(json);

        Assert.Equal(25000m, row.GetTotalJual());
        Assert.Equal("Kartu", row.GetCaraBayar());
    }

    [Fact]
    public void NaturalSortHelper_SortsCurrencyNegativeAndPercentAccurately()
    {
        var rupiah = new[] { "Rp 77.500", "Rp 1.250.000", "Rp 8.000" };
        var rupiahAsc = WinUI3Template.Infrastructure.Helpers.NaturalSortHelper.Sort(rupiah, x => x, descending: false);
        Assert.Equal(new[] { "Rp 8.000", "Rp 77.500", "Rp 1.250.000" }, rupiahAsc);

        var rupiahDesc = WinUI3Template.Infrastructure.Helpers.NaturalSortHelper.Sort(rupiah, x => x, descending: true);
        Assert.Equal(new[] { "Rp 1.250.000", "Rp 77.500", "Rp 8.000" }, rupiahDesc);

        var nums = new[] { "12", "-2", "0" };
        var numsAsc = WinUI3Template.Infrastructure.Helpers.NaturalSortHelper.Sort(nums, x => x, descending: false);
        Assert.Equal(new[] { "-2", "0", "12" }, numsAsc);

        var pcts = new[] { "44,8%", "3,4%", "100,0%" };
        var pctsAsc = WinUI3Template.Infrastructure.Helpers.NaturalSortHelper.Sort(pcts, x => x, descending: false);
        Assert.Equal(new[] { "3,4%", "44,8%", "100,0%" }, pctsAsc);
    }

    [Fact]
    public void ItemPricingCalculator_MatchesKasirExeFormulas()
    {
        // Verified against live DATA.FDB row: HRG_BELI=4195, HRG_JUAL=5000.02, MARGIN=19.19%
        Assert.Equal(19.19m, WinUI3Template.Infrastructure.Helpers.ItemPricingCalculator.ComputeMarkupPercent(4195m, 5000.02m));
        Assert.Equal(805.02m, WinUI3Template.Infrastructure.Helpers.ItemPricingCalculator.ComputeProfit(4195m, 5000.02m));
        Assert.Equal(12500m, WinUI3Template.Infrastructure.Helpers.ItemPricingCalculator.ComputeSellingPriceFromMarkup(10000m, 25m));
        Assert.Equal(13000m, WinUI3Template.Infrastructure.Helpers.ItemPricingCalculator.ComputeSellingPriceFromProfit(10000m, 3000m));

        // LEVELHRG = HRG_JUAL - (HRG_JUAL * MARGIN_N / 100)
        Assert.Equal(11250m, WinUI3Template.Infrastructure.Helpers.ItemPricingCalculator.ComputeLevelPrice(12500m, 10m));
        Assert.Equal(10m, WinUI3Template.Infrastructure.Helpers.ItemPricingCalculator.ComputeLevelDiscountPercent(12500m, 11250m));

        // Zero / invalid guards
        Assert.Equal(0m, WinUI3Template.Infrastructure.Helpers.ItemPricingCalculator.ComputeMarkupPercent(0m, 5000m));
        Assert.Equal(0m, WinUI3Template.Infrastructure.Helpers.ItemPricingCalculator.ComputeLevelDiscountPercent(0m, 1000m));
        Assert.Equal(0m, WinUI3Template.Infrastructure.Helpers.ItemPricingCalculator.SafeDecimal(double.NaN));
    }
}
