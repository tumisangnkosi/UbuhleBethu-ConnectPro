using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace UbuhlebethuConnectPro.WebApp.Services
{
    public record CurrencyResult(string From, string To, decimal Amount, decimal Rate, decimal Converted, DateTime AsOfUtc, bool IsLive);

    public interface ICurrencyService
    {
        IReadOnlyDictionary<string, string> Currencies { get; }
        Task<CurrencyResult> ConvertAsync(decimal amount, string from, string to, CancellationToken ct = default);
    }

    /// <summary>
    /// Converts between currencies using the free open.er-api.com feed (no API key needed).
    /// Rates are cached for 6 hours. If the feed is unreachable, built-in approximate rates
    /// (ZAR per 1 unit) are used and the result is flagged as not live.
    /// </summary>
    public class CurrencyService : ICurrencyService
    {
        private static readonly TimeSpan CacheFor = TimeSpan.FromHours(6);
        private readonly HttpClient _http;
        private readonly ILogger<CurrencyService> _log;
        private static readonly ConcurrentDictionary<string, (DateTime At, Dictionary<string, decimal> Rates)> Cache = new();

        public IReadOnlyDictionary<string, string> Currencies { get; } = new Dictionary<string, string>
        {
            ["ZAR"] = "South African Rand", ["USD"] = "US Dollar", ["EUR"] = "Euro", ["GBP"] = "British Pound",
            ["BWP"] = "Botswana Pula", ["NAD"] = "Namibian Dollar", ["MZN"] = "Mozambican Metical",
            ["ZMW"] = "Zambian Kwacha", ["AUD"] = "Australian Dollar", ["CAD"] = "Canadian Dollar",
            ["CNY"] = "Chinese Yuan", ["INR"] = "Indian Rupee", ["JPY"] = "Japanese Yen", ["AED"] = "UAE Dirham"
        };

        // Approximate fallback: how many ZAR one unit of the currency is worth.
        private static readonly Dictionary<string, decimal> FallbackZar = new()
        {
            ["ZAR"] = 1m, ["USD"] = 18m, ["EUR"] = 20m, ["GBP"] = 23.5m, ["BWP"] = 1.33m, ["NAD"] = 1m,
            ["MZN"] = 0.28m, ["ZMW"] = 0.75m, ["AUD"] = 11.8m, ["CAD"] = 13m, ["CNY"] = 2.5m,
            ["INR"] = 0.21m, ["JPY"] = 0.12m, ["AED"] = 4.9m
        };

        public CurrencyService(HttpClient http, ILogger<CurrencyService> log)
        {
            _http = http;
            _http.Timeout = TimeSpan.FromSeconds(5);
            _log = log;
        }

        public async Task<CurrencyResult> ConvertAsync(decimal amount, string from, string to, CancellationToken ct = default)
        {
            from = (from ?? "").Trim().ToUpperInvariant();
            to = (to ?? "").Trim().ToUpperInvariant();
            if (!Currencies.ContainsKey(from) || !Currencies.ContainsKey(to))
                throw new ArgumentException("Unsupported currency code.");
            if (amount < 0 || amount > 1_000_000_000_000m)
                throw new ArgumentOutOfRangeException(nameof(amount), "Amount is out of range.");

            var (rates, at, live) = await GetRatesAsync(from, ct);
            if (!rates.TryGetValue(to, out var rate)) throw new ArgumentException("Rate not available for " + to);
            return new CurrencyResult(from, to, amount, rate, Math.Round(amount * rate, 2), at, live);
        }

        private async Task<(Dictionary<string, decimal> Rates, DateTime At, bool Live)> GetRatesAsync(string baseCode, CancellationToken ct)
        {
            if (Cache.TryGetValue(baseCode, out var hit) && DateTime.UtcNow - hit.At < CacheFor)
                return (hit.Rates, hit.At, true);
            try
            {
                using var resp = await _http.GetAsync($"https://open.er-api.com/v6/latest/{baseCode}", ct);
                resp.EnsureSuccessStatusCode();
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
                if (doc.RootElement.GetProperty("result").GetString() != "success") throw new InvalidOperationException("Rate feed returned an error.");
                var rates = new Dictionary<string, decimal>();
                foreach (var p in doc.RootElement.GetProperty("rates").EnumerateObject())
                    if (Currencies.ContainsKey(p.Name)) rates[p.Name] = p.Value.GetDecimal();
                Cache[baseCode] = (DateTime.UtcNow, rates);
                return (rates, DateTime.UtcNow, true);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Live exchange rates unavailable; using built-in approximate rates.");
                var rates = FallbackZar.ToDictionary(k => k.Key, k => FallbackZar[baseCode] / k.Value);
                return (rates, DateTime.UtcNow, false);
            }
        }
    }
}
