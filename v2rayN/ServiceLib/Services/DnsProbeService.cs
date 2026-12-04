using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;

namespace ServiceLib.Services;

public static class DnsProbeService
{
    public enum DnsProbeKind
    {
        Doh,
        Udp
    }

    public sealed class DnsProbeCandidate(string address, DnsProbeKind kind)
    {
        public string Address { get; } = address;
        public DnsProbeKind Kind { get; } = kind;

        public override string ToString() => $"{Address} ({Kind})";
    }

    public static readonly DnsProbeCandidate[] Candidates =
    [
        new("https://8.8.8.8/dns-query", DnsProbeKind.Doh),
        new("https://1.1.1.1/dns-query", DnsProbeKind.Doh),
        new("https://9.9.9.9/dns-query", DnsProbeKind.Doh),
        new("4.2.2.4", DnsProbeKind.Udp),
        new("178.22.122.100", DnsProbeKind.Udp),
        new("185.51.200.2", DnsProbeKind.Udp),
        new("5.202.100.100", DnsProbeKind.Udp),
        new("8.8.8.8", DnsProbeKind.Udp),
        new("1.1.1.1", DnsProbeKind.Udp),
    ];

    public const string BlockedDomain = "www.youtube.com";
    public const string CleanDomain = "google.com";

    public static readonly TimeSpan ProbeTimeout = TimeSpan.FromMilliseconds(2500);
    public static readonly TimeSpan TotalBudget = TimeSpan.FromSeconds(8);
    public static readonly TimeSpan ApplyBudget = TimeSpan.FromSeconds(10);
    internal static TimeSpan ReadyWaitBudget { get; set; } = TimeSpan.FromSeconds(12);

    private const int HeaderLength = 12;
    private const int TypeA = 1;
    private const int ClassIn = 1;

    private static int _queryId;

    private static readonly Lock _cacheLock = new();
    private static string _cachedWinner = string.Empty;
    private static bool _probedOnce;
    private static Task<string>? _probeTask;
    private static int _sessionStarted;

    private static readonly Lazy<HttpClient> _clientLazy = new(() => new HttpClient(new SocketsHttpHandler
    {
        UseProxy = false,
        UseCookies = false,
        ConnectTimeout = ProbeTimeout,
    }));

    internal static Func<CancellationToken, Task<string>> ProbeRunner { get; set; } = RunDefaultProbeAsync;

    internal static Func<bool> AutoSelectEnabledCheck { get; set; } = DefaultIsAutoSelectEnabled;

    public static bool IsReady
    {
        get
        {
            lock (_cacheLock)
            {
                return _probedOnce;
            }
        }
    }

    public static string CachedWinner
    {
        get
        {
            lock (_cacheLock)
            {
                return _cachedWinner;
            }
        }
    }

    public static async Task<string> GetBestAddressAsync(CancellationToken ct = default)
    {
        if (IsReady)
        {
            return CachedWinner;
        }
        try
        {
            await ProbeAsync(ct).ConfigureAwait(false);
        }
        catch
        {
        }
        return CachedWinner;
    }

    public static string GetBestAddressSync(TimeSpan budget)
    {
        if (IsReady)
        {
            return CachedWinner;
        }
        try
        {
            var task = Task.Run(() => GetBestAddressAsync(CancellationToken.None));
            if (task.Wait(budget))
            {
                return task.Result;
            }
        }
        catch
        {
        }
        return CachedWinner;
    }

    public static Task<string> ProbeAsync(CancellationToken ct = default)
    {
        lock (_cacheLock)
        {
            if (_probeTask is { IsCompleted: false })
            {
                return _probeTask;
            }
            _probeTask = ProbeAndCacheAsync(ct);
            return _probeTask;
        }
    }

    public static async Task WaitReadyAsync()
    {
        lock (_cacheLock)
        {
            if (_probedOnce || !IsAutoSelectEnabled())
            {
                return;
            }
        }
        using var cts = new CancellationTokenSource(ReadyWaitBudget);
        try
        {
            await ProbeAsync().WaitAsync(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
        }
    }

    public static void StartSessionProbe()
    {
        if (Interlocked.CompareExchange(ref _sessionStarted, 1, 0) != 0)
        {
            return;
        }
        if (!IsAutoSelectEnabled())
        {
            return;
        }
        _ = Task.Run(() => ProbeAsync(CancellationToken.None));
    }

    public static async Task<string> ProbeListAsync(IReadOnlyList<DnsProbeCandidate> candidates,
        Func<DnsProbeCandidate, string, CancellationToken, Task<List<string>>> resolve, CancellationToken ct = default)
    {
        foreach (var candidate in candidates)
        {
            ct.ThrowIfCancellationRequested();
            using var candidateCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            candidateCts.CancelAfter(ProbeTimeout);
            try
            {
                var blockedAnswers = await resolve(candidate, BlockedDomain, candidateCts.Token).ConfigureAwait(false);
                var cleanAnswers = await resolve(candidate, CleanDomain, candidateCts.Token).ConfigureAwait(false);
                if (CandidatePasses(blockedAnswers, cleanAnswers))
                {
                    return candidate.Address;
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
            }
            catch
            {
            }
        }
        return string.Empty;
    }

    public static async Task<List<string>> ResolveAsync(HttpClient client, DnsProbeCandidate candidate, string domain, CancellationToken ct = default)
    {
        var query = BuildQuery(domain);
        return candidate.Kind switch
        {
            DnsProbeKind.Doh => await ResolveDohAsync(client, candidate.Address, query, ct).ConfigureAwait(false),
            _ => await ResolveUdpAsync(candidate.Address, query, ct).ConfigureAwait(false),
        };
    }

    public static bool CandidatePasses(List<string>? blockedAnswers, List<string>? cleanAnswers)
    {
        return blockedAnswers is { Count: > 0 }
            && blockedAnswers.All(ip => !IsBogusIPv4(ip))
            && cleanAnswers is { Count: > 0 }
            && cleanAnswers.Any(IsPublicIPv4);
    }

    public static byte[] BuildQuery(string domain)
    {
        var labels = domain.Trim().TrimEnd('.').Split('.', StringSplitOptions.RemoveEmptyEntries);
        var query = new byte[HeaderLength + labels.Sum(label => 1 + Encoding.ASCII.GetByteCount(label)) + 1 + 4];
        var id = (ushort)(Interlocked.Increment(ref _queryId) & 0xFFFF);
        query[0] = (byte)(id >> 8);
        query[1] = (byte)id;
        query[2] = 0x01;
        query[3] = 0x00;
        query[4] = 0x00;
        query[5] = 0x01;
        var offset = HeaderLength;
        foreach (var label in labels)
        {
            var length = Encoding.ASCII.GetByteCount(label);
            query[offset++] = (byte)length;
            offset += Encoding.ASCII.GetBytes(label, 0, length, query, offset);
        }
        query[offset++] = 0x00;
        query[offset++] = 0x00;
        query[offset++] = (byte)TypeA;
        query[offset++] = 0x00;
        query[offset] = (byte)ClassIn;
        return query;
    }

    public static List<string> ParseAnswerARecords(byte[]? response)
    {
        var records = new List<string>();
        if (response is not { Length: >= HeaderLength })
        {
            return records;
        }
        var questionCount = (response[4] << 8) | response[5];
        var answerCount = (response[6] << 8) | response[7];
        var offset = HeaderLength;
        for (var i = 0; i < questionCount && offset < response.Length; i++)
        {
            offset = SkipName(response, offset) + 4;
        }
        for (var i = 0; i < answerCount && offset < response.Length; i++)
        {
            offset = SkipName(response, offset);
            if (offset + 10 > response.Length)
            {
                break;
            }
            var type = (response[offset] << 8) | response[offset + 1];
            var dnsClass = (response[offset + 2] << 8) | response[offset + 3];
            var dataLength = (response[offset + 8] << 8) | response[offset + 9];
            offset += 10;
            if (type == TypeA && dnsClass == ClassIn && dataLength == 4 && offset + 4 <= response.Length)
            {
                records.Add($"{response[offset]}.{response[offset + 1]}.{response[offset + 2]}.{response[offset + 3]}");
            }
            offset += dataLength;
        }
        return records;
    }

    public static bool IsBogusIPv4(string ip)
    {
        if (!TryParseIPv4(ip, out var value))
        {
            return false;
        }
        return IsBogusValue(value);
    }

    public static bool IsPublicIPv4(string ip)
    {
        return TryParseIPv4(ip, out var value) && !IsBogusValue(value);
    }

    private static bool IsBogusValue(uint value)
    {
        return InRange(value, 0x0A000000u, 8)
            || InRange(value, 0xAC100000u, 12)
            || InRange(value, 0xC0A80000u, 16)
            || InRange(value, 0x7F000000u, 8)
            || InRange(value, 0xA9FE0000u, 16)
            || InRange(value, 0x64400000u, 10)
            || InRange(value, 0xC6120000u, 15)
            || InRange(value, 0x00000000u, 8);
    }

    private static bool InRange(uint value, uint network, int bits)
    {
        var mask = bits == 0 ? 0u : 0xFFFFFFFFu << (32 - bits);
        return (value & mask) == (network & mask);
    }

    private static bool TryParseIPv4(string? ip, out uint value)
    {
        value = 0;
        if (ip.IsNullOrEmpty() || !IPAddress.TryParse(ip, out var address)
            || address.AddressFamily != AddressFamily.InterNetwork)
        {
            return false;
        }
        var bytes = address.GetAddressBytes();
        if (bytes.Length != 4)
        {
            return false;
        }
        value = (uint)bytes[0] << 24 | (uint)bytes[1] << 16 | (uint)bytes[2] << 8 | (uint)bytes[3];
        return true;
    }

    private static int SkipName(byte[] data, int offset)
    {
        while (offset < data.Length)
        {
            var length = data[offset];
            if (length == 0)
            {
                return offset + 1;
            }
            if ((length & 0xC0) == 0xC0)
            {
                return offset + 2;
            }
            offset += 1 + length;
        }
        return offset;
    }

    private static async Task<string> RunDefaultProbeAsync(CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TotalBudget);
        var client = _clientLazy.Value;
        return await ProbeListAsync(Candidates, (candidate, domain, token) =>
            ResolveAsync(client, candidate, domain, token), cts.Token).ConfigureAwait(false);
    }

    private static async Task<string> ProbeAndCacheAsync(CancellationToken ct)
    {
        try
        {
            var winner = await ProbeRunner(ct).ConfigureAwait(false);
            SetCache(winner);
            return winner;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            SetCache(string.Empty);
            return string.Empty;
        }
    }

    private static void SetCache(string winner)
    {
        lock (_cacheLock)
        {
            _cachedWinner = winner;
            _probedOnce = true;
        }
    }

    private static bool DefaultIsAutoSelectEnabled()
    {
        try
        {
            return AppManager.Instance.Config?.SimpleDNSItem?.AutoSelect == true;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsAutoSelectEnabled()
    {
        return AutoSelectEnabledCheck();
    }

    internal static void ResetProbeState()
    {
        lock (_cacheLock)
        {
            _cachedWinner = string.Empty;
            _probedOnce = false;
            _probeTask = null;
        }
        Interlocked.Exchange(ref _sessionStarted, 0);
    }

    private static async Task<List<string>> ResolveDohAsync(HttpClient client, string address, byte[] query, CancellationToken ct)
    {
        var url = $"{address}{(address.Contains('?') ? '&' : '?')}dns={Base64UrlEncode(query)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/dns-message"));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var content = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        return ParseAnswerARecords(content);
    }

    private static async Task<List<string>> ResolveUdpAsync(string address, byte[] query, CancellationToken ct)
    {
        var host = address.StartsWith("udp://", StringComparison.OrdinalIgnoreCase) ? address["udp://".Length..] : address;
        var port = 53;
        var portIndex = host.LastIndexOf(':');
        if (portIndex > 0 && int.TryParse(host[(portIndex + 1)..], out var parsedPort))
        {
            port = parsedPort;
            host = host[..portIndex];
        }
        host = host.Trim('[', ']');
        using var udp = new UdpClient(host, port);
        await udp.SendAsync(query, ct).ConfigureAwait(false);
        var result = await udp.ReceiveAsync(ct).ConfigureAwait(false);
        return ParseAnswerARecords(result.Buffer);
    }

    private static string Base64UrlEncode(byte[] data)
    {
        return Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
