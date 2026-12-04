using System.Net;

namespace ServiceLib.Tests.Services;

[NotInParallel]
public class DnsProbeServiceTests
{
    private sealed class ScriptedHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!.ToString());
            return Task.FromResult(responder(request));
        }
    }

    private static byte[] WireQuestion(string domain)
    {
        return DnsProbeService.BuildQuery(domain)[12..];
    }

    private static byte[] AnswerRecord(byte[] name, int type, int dnsClass, byte[] rdata)
    {
        var record = new byte[name.Length + 10 + rdata.Length];
        name.CopyTo(record, 0);
        record[name.Length] = (byte)(type >> 8);
        record[name.Length + 1] = (byte)type;
        record[name.Length + 2] = (byte)(dnsClass >> 8);
        record[name.Length + 3] = (byte)dnsClass;
        record[name.Length + 8] = (byte)(rdata.Length >> 8);
        record[name.Length + 9] = (byte)rdata.Length;
        rdata.CopyTo(record, name.Length + 10);
        return record;
    }

    private static byte[] BuildResponse(byte[] question, params byte[][] answers)
    {
        var response = new byte[12 + question.Length + answers.Sum(answer => answer.Length)];
        response[5] = 0x01;
        response[7] = (byte)answers.Length;
        question.CopyTo(response, 12);
        var offset = 12 + question.Length;
        foreach (var answer in answers)
        {
            answer.CopyTo(response, offset);
            offset += answer.Length;
        }
        return response;
    }

    private static byte[] CleanIp() => [142, 250, 189, 36];

    private static byte[] PoisonedIp() => [10, 10, 34, 36];

    private static byte[] QueryBytesOf(string url)
    {
        var dnsIndex = url.IndexOf("dns=", StringComparison.Ordinal);
        var payload = url[(dnsIndex + 4)..].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
        return Convert.FromBase64String(payload);
    }

    private static string DomainOfQuery(byte[] query)
    {
        var offset = 12;
        var labels = new List<string>();
        while (offset < query.Length && query[offset] > 0)
        {
            labels.Add(Encoding.ASCII.GetString(query, offset + 1, query[offset]));
            offset += 1 + query[offset];
        }
        return string.Join('.', labels);
    }

    [Test]
    public async Task TheQueryBuilderProducesTheWireLayoutOfAnAQuery()
    {
        var query = DnsProbeService.BuildQuery("www.youtube.com");

        await query.Length.Should().BeEqualTo(33);
        await query[2].Should().BeEqualTo((byte)0x01);
        await query[3].Should().BeEqualTo((byte)0x00);
        await query[4].Should().BeEqualTo((byte)0x00);
        await query[5].Should().BeEqualTo((byte)0x01);
        await query[12].Should().BeEqualTo((byte)3);
        await Encoding.ASCII.GetString(query, 13, 3).Should().BeEqualTo("www");
        await query[16].Should().BeEqualTo((byte)7);
        await Encoding.ASCII.GetString(query, 17, 7).Should().BeEqualTo("youtube");
        await query[24].Should().BeEqualTo((byte)3);
        await Encoding.ASCII.GetString(query, 25, 3).Should().BeEqualTo("com");
        await query[28].Should().BeEqualTo((byte)0);
        await query[29].Should().BeEqualTo((byte)0);
        await query[30].Should().BeEqualTo((byte)1);
        await query[31].Should().BeEqualTo((byte)0);
        await query[32].Should().BeEqualTo((byte)1);
    }

    [Test]
    public async Task TheParserExtractsARecordsPastCnameAndCompression()
    {
        var question = WireQuestion("www.youtube.com");
        var cname = AnswerRecord([0xC0, 0x0C], 5, 1, [0x03, (byte)'f', (byte)'o', (byte)'o', 0xC0, 0x0C]);
        var aRecord = AnswerRecord([0xC0, 0x0C], 1, 1, CleanIp());
        var response = BuildResponse(question, cname, aRecord);

        var records = DnsProbeService.ParseAnswerARecords(response);

        await records.Count.Should().BeEqualTo(1);
        await records[0].Should().BeEqualTo("142.250.189.36");
    }

    [Test]
    [Arguments(null)]
    [Arguments(new byte[] { 1, 2, 3 })]
    [Arguments(new byte[] { 0, 1, 0, 0, 0, 1, 0, 1, 0, 0, 0, 0 })]
    public async Task BrokenResponsesParseToNoRecords(byte[]? response)
    {
        var records = DnsProbeService.ParseAnswerARecords(response);

        await records.Should().BeEmpty();
    }

    [Test]
    [Arguments("10.10.34.36", true)]
    [Arguments("142.250.189.36", false)]
    [Arguments("172.16.0.1", true)]
    [Arguments("172.31.255.255", true)]
    [Arguments("172.32.0.1", false)]
    [Arguments("192.168.1.1", true)]
    [Arguments("127.0.0.1", true)]
    [Arguments("169.254.1.1", true)]
    [Arguments("100.64.0.1", true)]
    [Arguments("100.127.255.255", true)]
    [Arguments("100.128.0.1", false)]
    [Arguments("198.18.0.1", true)]
    [Arguments("198.19.255.255", true)]
    [Arguments("198.20.0.1", false)]
    [Arguments("0.0.0.0", true)]
    [Arguments("8.8.4.4", false)]
    public async Task BogusRangesAreDetected(string ip, bool expected)
    {
        await DnsProbeService.IsBogusIPv4(ip).Should().BeEqualTo(expected);
    }

    [Test]
    public async Task TheCandidateRuleFailsOnEmptyPoisonedOrUnresolvableAnswers()
    {
        await DnsProbeService.CandidatePasses([], ["142.250.189.36"]).Should().BeFalse();
        await DnsProbeService.CandidatePasses(["10.10.34.36"], ["142.250.189.36"]).Should().BeFalse();
        await DnsProbeService.CandidatePasses(["142.250.189.36", "10.10.34.36"], ["142.250.189.36"]).Should().BeFalse();
        await DnsProbeService.CandidatePasses(["142.250.189.36"], []).Should().BeFalse();
        await DnsProbeService.CandidatePasses(["142.250.189.36"], ["10.10.34.36"]).Should().BeFalse();
        await DnsProbeService.CandidatePasses(["142.250.189.36"], ["142.250.189.36"]).Should().BeTrue();
    }

    [Test]
    public async Task TheCandidateListPutsDoHFirstThenTheUdpFallbacks()
    {
        var addresses = DnsProbeService.Candidates.Select(candidate => candidate.Address).ToList();

        await addresses.Count.Should().BeEqualTo(9);
        await addresses[0].Should().BeEqualTo("https://8.8.8.8/dns-query");
        await addresses[1].Should().BeEqualTo("https://1.1.1.1/dns-query");
        await addresses[2].Should().BeEqualTo("https://9.9.9.9/dns-query");
        await addresses[3].Should().BeEqualTo("4.2.2.4");
        await addresses[4].Should().BeEqualTo("178.22.122.100");
        await addresses[5].Should().BeEqualTo("185.51.200.2");
        await addresses[6].Should().BeEqualTo("5.202.100.100");
        await addresses[7].Should().BeEqualTo("8.8.8.8");
        await addresses[8].Should().BeEqualTo("1.1.1.1");
        await DnsProbeService.Candidates.Take(3).All(candidate => candidate.Kind == DnsProbeService.DnsProbeKind.Doh).Should().BeTrue();
        await DnsProbeService.Candidates.Skip(3).All(candidate => candidate.Kind == DnsProbeService.DnsProbeKind.Udp).Should().BeTrue();
    }

    [Test]
    public async Task TheProbeAsksEveryCandidateInOrderUntilOnePasses()
    {
        var asked = new List<string>();
        var resolve = (DnsProbeService.DnsProbeCandidate candidate, string domain, CancellationToken _) =>
        {
            asked.Add($"{candidate.Address}:{domain}");
            return Task.FromResult(domain == DnsProbeService.CleanDomain
                ? new List<string> { "142.250.189.36" }
                : new List<string> { "10.10.34.36" });
        };

        var winner = await DnsProbeService.ProbeListAsync(DnsProbeService.Candidates, resolve, CancellationToken.None);

        await winner.Should().BeEqualTo(string.Empty);
        await asked.Count.Should().BeEqualTo(DnsProbeService.Candidates.Length * 2);
        await asked[0].Should().BeEqualTo($"{DnsProbeService.Candidates[0].Address}:{DnsProbeService.BlockedDomain}");
        await asked[1].Should().BeEqualTo($"{DnsProbeService.Candidates[0].Address}:{DnsProbeService.CleanDomain}");
        await asked[2].Should().BeEqualTo($"{DnsProbeService.Candidates[1].Address}:{DnsProbeService.BlockedDomain}");
        await asked[^1].Should().BeEqualTo($"{DnsProbeService.Candidates[^1].Address}:{DnsProbeService.CleanDomain}");
    }

    [Test]
    public async Task TheProbeStopsAtTheFirstPassingCandidate()
    {
        var asked = new List<string>();
        var resolve = (DnsProbeService.DnsProbeCandidate candidate, string domain, CancellationToken _) =>
        {
            asked.Add(candidate.Address);
            List<string> blocked;
            if (candidate.Address == DnsProbeService.Candidates[1].Address)
            {
                blocked = ["142.250.0.1"];
            }
            else
            {
                blocked = ["10.10.34.36"];
            }
            return Task.FromResult(domain == DnsProbeService.CleanDomain
                ? new List<string> { "142.250.189.36" }
                : blocked);
        };

        var winner = await DnsProbeService.ProbeListAsync(DnsProbeService.Candidates, resolve, CancellationToken.None);

        await winner.Should().BeEqualTo(DnsProbeService.Candidates[1].Address);
        await asked.Count.Should().BeEqualTo(4);
        await asked[0].Should().BeEqualTo(DnsProbeService.Candidates[0].Address);
        await asked[2].Should().BeEqualTo(DnsProbeService.Candidates[1].Address);
        await asked.Should().NotContain(DnsProbeService.Candidates[2].Address);
    }

    [Test]
    public async Task TheDohProbeWalksTheOrderWithScriptedHttpAnswers()
    {
        var handler = new ScriptedHandler(request =>
        {
            var query = QueryBytesOf(request.RequestUri!.ToString());
            var domain = DomainOfQuery(query);
            var ip = domain == DnsProbeService.BlockedDomain && request.RequestUri.Host == "8.8.8.8"
                ? PoisonedIp()
                : CleanIp();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(BuildResponse(query[12..], AnswerRecord([0xC0, 0x0C], 1, 1, ip))),
            };
        });
        using var client = new HttpClient(handler);

        var winner = await DnsProbeService.ProbeListAsync(DnsProbeService.Candidates,
            (candidate, domain, ct) => DnsProbeService.ResolveAsync(client, candidate, domain, ct), CancellationToken.None);

        await winner.Should().BeEqualTo(DnsProbeService.Candidates[1].Address);
        await handler.Requests.Count.Should().BeEqualTo(4);
        await handler.Requests[0].Should().StartWith("https://8.8.8.8/dns-query?dns=");
        await DomainOfQuery(QueryBytesOf(handler.Requests[0])).Should().BeEqualTo(DnsProbeService.BlockedDomain);
        await handler.Requests[2].Should().StartWith("https://1.1.1.1/dns-query?dns=");
    }

    [Test]
    public async Task TheUdpProbeSkipsADeadCandidateAndPicksTheLiveOne()
    {
        using var listener = new UdpClient(AddressFamily.InterNetwork);
        listener.Client.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        var livePort = ((IPEndPoint)listener.Client.LocalEndPoint!).Port;
        using (var dead = new UdpClient(AddressFamily.InterNetwork))
        {
            dead.Client.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            var deadCandidate = new DnsProbeService.DnsProbeCandidate($"127.0.0.1:{((IPEndPoint)dead.Client.LocalEndPoint!).Port}",
                DnsProbeService.DnsProbeKind.Udp);
            var liveCandidate = new DnsProbeService.DnsProbeCandidate($"127.0.0.1:{livePort}", DnsProbeService.DnsProbeKind.Udp);

            var listenerTask = Task.Run(async () =>
            {
                for (var i = 0; i < 2; i++)
                {
                    var received = await listener.ReceiveAsync();
                    var response = BuildResponse(received.Buffer[12..], AnswerRecord([0xC0, 0x0C], 1, 1, CleanIp()));
                    await listener.SendAsync(response, response.Length, received.RemoteEndPoint);
                }
            });

            using var client = new HttpClient();
            var winner = await DnsProbeService.ProbeListAsync([deadCandidate, liveCandidate],
                (candidate, domain, ct) => DnsProbeService.ResolveAsync(client, candidate, domain, ct), CancellationToken.None);

            await winner.Should().BeEqualTo(liveCandidate.Address);
            await listenerTask.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    [Test]
    public async Task WaitReadyWaitsForTheInitialProbeToFinish()
    {
        var previousRunner = DnsProbeService.ProbeRunner;
        var previousCheck = DnsProbeService.AutoSelectEnabledCheck;
        DnsProbeService.ResetProbeState();
        DnsProbeService.ProbeRunner = async _ =>
        {
            await Task.Delay(300);
            return string.Empty;
        };
        DnsProbeService.AutoSelectEnabledCheck = () => true;
        try
        {
            var clock = Stopwatch.StartNew();

            await DnsProbeService.WaitReadyAsync();

            clock.Stop();
            await DnsProbeService.IsReady.Should().BeTrue();
            await DnsProbeService.CachedWinner.Should().BeEqualTo(string.Empty);
            await (clock.Elapsed >= TimeSpan.FromMilliseconds(250)).Should().BeTrue();
            await (clock.Elapsed < DnsProbeService.ReadyWaitBudget).Should().BeTrue();
        }
        finally
        {
            DnsProbeService.ProbeRunner = previousRunner;
            DnsProbeService.AutoSelectEnabledCheck = previousCheck;
            DnsProbeService.ResetProbeState();
        }
    }

    [Test]
    public async Task WaitReadyReturnsPromptlyAfterTheProbeRan()
    {
        var previousRunner = DnsProbeService.ProbeRunner;
        var previousCheck = DnsProbeService.AutoSelectEnabledCheck;
        DnsProbeService.ResetProbeState();
        DnsProbeService.ProbeRunner = _ => Task.FromResult("https://8.8.8.8/dns-query");
        DnsProbeService.AutoSelectEnabledCheck = () => true;
        try
        {
            var winner = await DnsProbeService.ProbeAsync();
            await winner.Should().BeEqualTo("https://8.8.8.8/dns-query");

            var clock = Stopwatch.StartNew();
            await DnsProbeService.WaitReadyAsync();
            clock.Stop();

            await DnsProbeService.CachedWinner.Should().BeEqualTo("https://8.8.8.8/dns-query");
            await (clock.Elapsed < TimeSpan.FromMilliseconds(500)).Should().BeTrue();
        }
        finally
        {
            DnsProbeService.ProbeRunner = previousRunner;
            DnsProbeService.AutoSelectEnabledCheck = previousCheck;
            DnsProbeService.ResetProbeState();
        }
    }

    [Test]
    public async Task WaitReadyDoesNotStartAProbeWhenAutoSelectIsOff()
    {
        var previousRunner = DnsProbeService.ProbeRunner;
        var previousCheck = DnsProbeService.AutoSelectEnabledCheck;
        DnsProbeService.ResetProbeState();
        var probeStarted = false;
        DnsProbeService.ProbeRunner = _ =>
        {
            probeStarted = true;
            return Task.FromResult(string.Empty);
        };
        DnsProbeService.AutoSelectEnabledCheck = () => false;
        try
        {
            await DnsProbeService.WaitReadyAsync();

            await probeStarted.Should().BeFalse();
            await DnsProbeService.IsReady.Should().BeFalse();
        }
        finally
        {
            DnsProbeService.ProbeRunner = previousRunner;
            DnsProbeService.AutoSelectEnabledCheck = previousCheck;
            DnsProbeService.ResetProbeState();
        }
    }
}
