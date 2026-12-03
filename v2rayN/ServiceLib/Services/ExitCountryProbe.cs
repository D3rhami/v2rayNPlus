using System.Net;

namespace ServiceLib.Services;

public static class ExitCountryProbe
{
    private static readonly string[] TraceUrls =
    [
        "https://cp.cloudflare.com/cdn-cgi/trace",
        "https://www.cloudflare.com/cdn-cgi/trace",
    ];

    public static readonly TimeSpan DefaultBudget = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan SourceBudget = TimeSpan.FromMilliseconds(2500);

    public static bool IsWithinGate(int delay)
    {
        return delay > 0 && delay < 500;
    }

    public static (string? Ip, string Country) ParseTrace(string? body)
    {
        if (body.IsNullOrEmpty())
        {
            return (null, string.Empty);
        }
        string? ip = null;
        var country = string.Empty;
        foreach (var rawLine in body.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.StartsWith("ip=", StringComparison.Ordinal))
            {
                ip = line[3..].Trim();
            }
            else if (line.StartsWith("loc=", StringComparison.Ordinal))
            {
                country = CountryHint.Normalize(line[4..]);
            }
        }
        return (ip.IsNullOrEmpty() ? null : ip, country);
    }

    public static async Task<string> ResolveAsync(HttpClient client, CancellationToken ct = default)
    {
        foreach (var url in TraceUrls)
        {
            ct.ThrowIfCancellationRequested();
            var body = await FetchAsync(client, url, ct);
            var parsed = ParseTrace(body);
            if (parsed.Country.IsNotEmpty())
            {
                return await ConfirmAsync(client, parsed.Country, ct);
            }
        }
        return await ResolveFromApiAsync(client, ct);
    }

    private static async Task<string> ConfirmAsync(HttpClient client, string traceCountry, CancellationToken ct)
    {
        var configured = ConfiguredApiUrl();
        var url = configured.IsNotEmpty() ? configured : Global.ExitCountryApiUrls.FirstOrDefault(t => t.IsNotEmpty());
        if (url.IsNullOrEmpty())
        {
            return traceCountry;
        }
        var body = await FetchAsync(client, url, ct);
        var apiCountry = ParseApi(body);
        if (apiCountry.IsNullOrEmpty())
        {
            return traceCountry;
        }
        return apiCountry.Equals(traceCountry, StringComparison.OrdinalIgnoreCase) ? traceCountry : string.Empty;
    }

    public static async Task<string> ResolveFromApiAsync(HttpClient client, CancellationToken ct = default)
    {
        var configured = ConfiguredApiUrl();
        var urls = configured.IsNotEmpty()
            ? new List<string> { configured }
            : Global.ExitCountryApiUrls.Where(t => t.IsNotEmpty()).ToList();
        foreach (var url in urls)
        {
            ct.ThrowIfCancellationRequested();
            var body = await FetchAsync(client, url, ct);
            if (body.IsNullOrEmpty())
            {
                continue;
            }
            var country = ParseApi(body);
            if (country.IsNotEmpty())
            {
                return country;
            }
        }
        return string.Empty;
    }

    public static string ParseApi(string? body)
    {
        if (body.IsNullOrEmpty())
        {
            return string.Empty;
        }
        try
        {
            var info = JsonUtils.Deserialize<IPAPIInfo>(body);
            if (info == null)
            {
                return string.Empty;
            }
            var code = info.country_code ?? info.countryCode ?? info.country_iso ?? info.cc
                ?? info.location?.country_code ?? info.country;
            return CountryHint.Normalize(code);
        }
        catch
        {
            return string.Empty;
        }
    }

    public static async Task<string> ResolveWithBudgetAsync(HttpClient client, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(DefaultBudget);
        try
        {
            return await ResolveAsync(client, cts.Token);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static async Task<string?> FetchAsync(HttpClient client, string url, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(SourceBudget);
        try
        {
            return await client.GetStringAsync(url, cts.Token);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private static string? ConfiguredApiUrl()
    {
        try
        {
            return AppManager.Instance.Config?.SpeedTestItem?.IPAPIUrl;
        }
        catch
        {
            return null;
        }
    }
}
