using Microsoft.Extensions.Logging.Abstractions;
using UbuhlebethuConnectPro.WebApp.Services;

namespace UbuhlebethuConnectPro.Tests;

public class CurrencyServiceTests
{
    /// <summary>Simulates the rate feed being unreachable so the stored fallback rates are used.</summary>
    private sealed class FeedDownHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException("feed unreachable");
    }

    private static CurrencyService Create() =>
        new(new HttpClient(new FeedDownHandler()), NullLogger<CurrencyService>.Instance);

    [Fact]
    public async Task SameCurrency_ReturnsSameAmount()
    {
        var r = await Create().ConvertAsync(250m, "ZAR", "ZAR");
        Assert.Equal(250m, r.Converted);
        Assert.Equal(1m, r.Rate);
    }

    [Fact]
    public async Task FeedDown_UsesFallbackRates_AndSaysSo()
    {
        var r = await Create().ConvertAsync(1800m, "ZAR", "USD");
        Assert.False(r.IsLive);
        Assert.Equal(100m, r.Converted);
    }

    [Fact]
    public async Task CurrencyCodes_AreCaseInsensitive()
    {
        var r = await Create().ConvertAsync(10m, "zar", "zar");
        Assert.Equal("ZAR", r.From);
    }

    [Fact]
    public async Task UnsupportedCurrency_IsRejected()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Create().ConvertAsync(10m, "ZAR", "XXX"));
    }

    [Fact]
    public async Task NegativeAmount_IsRejected()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Create().ConvertAsync(-1m, "ZAR", "USD"));
    }
}
