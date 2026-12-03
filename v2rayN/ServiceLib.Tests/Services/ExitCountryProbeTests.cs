using System.Net;

namespace ServiceLib.Tests.Services;

public class ExitCountryProbeTests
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

    private static HttpResponseMessage Body(string body, int statusCode = 200)
    {
        return new HttpResponseMessage((HttpStatusCode)statusCode) { Content = new StringContent(body) };
    }

    private const string ValidTrace = "fl=1176f46\nh=cp.cloudflare.com\nip=203.0.113.7\nts=1796245389.000\nvisit_scheme=https\ncolo=AMS\nloc=NL\n";

    [Test]
    [Arguments(1, true)]
    [Arguments(499, true)]
    [Arguments(500, false)]
    [Arguments(501, false)]
    [Arguments(0, false)]
    [Arguments(-1, false)]
    public async Task TheGateLetsOnlyAPositiveDelayUnderHalfASecondThrough(int delay, bool expected)
    {
        await ExitCountryProbe.IsWithinGate(delay).Should().BeEqualTo(expected);
    }

    [Test]
    public async Task TraceParsesBothTheExitIpAndAnUppercaseIsoCode()
    {
        var (ip, country) = ExitCountryProbe.ParseTrace(ValidTrace);
        await ip.Should().BeEqualTo("203.0.113.7");
        await country.Should().BeEqualTo("NL");
    }

    [Test]
    public async Task TraceWithLowercaseLocationIsNormalized()
    {
        var (_, country) = ExitCountryProbe.ParseTrace("ip=203.0.113.7\nloc=us\n");
        await country.Should().BeEqualTo("US");
    }

    [Test]
    [Arguments("loc=T1\n")]
    [Arguments("loc=XX\n")]
    [Arguments("loc=\n")]
    [Arguments("ip=203.0.113.7\ncolo=HKG\n")]
    [Arguments("")]
    public async Task TraceWithoutARegularIsoCodeGivesNoCountry(string body)
    {
        var (_, country) = ExitCountryProbe.ParseTrace(body);
        await country.Should().BeEqualTo(string.Empty);
    }

    [Test]
    public async Task TraceWithAnIsoIpCountryCodeKeepsIt()
    {
        var (_, country) = ExitCountryProbe.ParseTrace("ip=198.51.100.9\nloc=IR\n");
        await country.Should().BeEqualTo("IR");
    }

    [Test]
    public async Task TraceWithoutIpReportsNoIp()
    {
        var (ip, _) = ExitCountryProbe.ParseTrace("loc=NL\n");
        await ip.Should().BeNull();
    }

    [Test]
    public async Task AValidTraceIsConfirmedByTheIndependentApi()
    {
        var handler = new ScriptedHandler(request =>
            request.RequestUri!.Host.Contains("ip-api.com", StringComparison.Ordinal)
                ? Body("{\"status\":\"success\",\"countryCode\":\"NL\",\"query\":\"203.0.113.7\"}")
                : Body(ValidTrace));
        using var client = new HttpClient(handler);

        var country = await ExitCountryProbe.ResolveAsync(client, CancellationToken.None);

        await country.Should().BeEqualTo("NL");
        await handler.Requests.Count.Should().BeEqualTo(2);
        await handler.Requests[0].Should().Contain("cp.cloudflare.com/cdn-cgi/trace");
        await handler.Requests[1].Should().Contain("ip-api.com");
    }

    [Test]
    public async Task ATraceContradictedByTheApiIsRejected()
    {
        var handler = new ScriptedHandler(request =>
            request.RequestUri!.Host.Contains("ip-api.com", StringComparison.Ordinal)
                ? Body("{\"status\":\"success\",\"countryCode\":\"US\",\"query\":\"203.0.113.7\"}")
                : Body(ValidTrace));
        using var client = new HttpClient(handler);

        var country = await ExitCountryProbe.ResolveAsync(client, CancellationToken.None);

        await country.Should().BeEqualTo(string.Empty);
    }

    [Test]
    public async Task AnUnreachableApiLeavesTheTraceAnswerStanding()
    {
        var handler = new ScriptedHandler(request =>
            request.RequestUri!.Host.Contains("ip-api.com", StringComparison.Ordinal)
                ? throw new HttpRequestException("blocked")
                : Body(ValidTrace));
        using var client = new HttpClient(handler);

        var country = await ExitCountryProbe.ResolveAsync(client, CancellationToken.None);

        await country.Should().BeEqualTo("NL");
    }

    [Test]
    public async Task AFailedFirstTraceFallsThroughToTheSecond()
    {
        var handler = new ScriptedHandler(request =>
        {
            if (request.RequestUri!.Host.Contains("cp.cloudflare.com", StringComparison.Ordinal))
            {
                throw new HttpRequestException("refused");
            }
            return request.RequestUri.Host.Contains("ip-api.com", StringComparison.Ordinal)
                ? Body("{\"status\":\"success\",\"countryCode\":\"NL\",\"query\":\"203.0.113.7\"}")
                : Body(ValidTrace);
        });
        using var client = new HttpClient(handler);

        var country = await ExitCountryProbe.ResolveAsync(client, CancellationToken.None);

        await country.Should().BeEqualTo("NL");
        await handler.Requests.Count.Should().BeEqualTo(3);
    }

    [Test]
    public async Task ATraceWithoutLocationFallsThroughToTheFirstApi()
    {
        var handler = new ScriptedHandler(request =>
            request.RequestUri!.Host.Contains("cloudflare", StringComparison.Ordinal)
                ? Body("ip=203.0.113.7\ncolo=HKG\n")
                : Body("{\"status\":\"success\",\"countryCode\":\"HK\",\"query\":\"203.0.113.7\"}"));
        using var client = new HttpClient(handler);

        var country = await ExitCountryProbe.ResolveAsync(client, CancellationToken.None);

        await country.Should().BeEqualTo("HK");
        await handler.Requests.Count.Should().BeEqualTo(3);
        await handler.Requests[2].Should().Contain("ip-api.com");
    }

    [Test]
    public async Task AFailingFirstApiFallsThroughToTheSecond()
    {
        var handler = new ScriptedHandler(request =>
        {
            if (request.RequestUri!.Host.Contains("cloudflare", StringComparison.Ordinal))
            {
                return Body("loc=XX\n");
            }
            if (request.RequestUri.Host.Contains("ip-api.com", StringComparison.Ordinal))
            {
                return Body("{\"status\":\"fail\"}");
            }
            return Body("{\"success\":true,\"country_code\":\"SG\",\"ip\":\"203.0.113.7\"}");
        });
        using var client = new HttpClient(handler);

        var country = await ExitCountryProbe.ResolveAsync(client, CancellationToken.None);

        await country.Should().BeEqualTo("SG");
    }

    [Test]
    public async Task AnApiAnswerWithAnInvalidCodeIsRejected()
    {
        var handler = new ScriptedHandler(request =>
            request.RequestUri!.Host.Contains("cloudflare", StringComparison.Ordinal)
                ? Body("loc=T1\n")
                : Body("{\"country_code\":\"T1\"}"));
        using var client = new HttpClient(handler);

        var country = await ExitCountryProbe.ResolveAsync(client, CancellationToken.None);

        await country.Should().BeEqualTo(string.Empty);
    }

    [Test]
    public async Task TheFallbackListPrefersIpApiAndCarriesNoHttpOnlyTrace()
    {
        var apiUrls = Global.ExitCountryApiUrls.Where(t => t.IsNotEmpty()).ToList();
        await apiUrls.Count.Should().BeGreaterThan(0);
        await apiUrls[0].Should().Contain("ip-api.com");
        await apiUrls.Any(t => t.Contains("ip.sb", StringComparison.Ordinal)).Should().BeFalse();
        await apiUrls.Any(t => t.Contains("ipapi.is", StringComparison.Ordinal)).Should().BeFalse();
    }

    [Test]
    public async Task EverythingFailingGivesNoCountry()
    {
        var handler = new ScriptedHandler(_ => throw new HttpRequestException("offline"));
        using var client = new HttpClient(handler);

        var country = await ExitCountryProbe.ResolveWithBudgetAsync(client, CancellationToken.None);

        await country.Should().BeEqualTo(string.Empty);
    }
}
