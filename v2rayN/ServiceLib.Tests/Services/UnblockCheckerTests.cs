using ServiceLib.Services.Unblock;

namespace ServiceLib.Tests.Services;

public class UnblockCheckerTests
{
    private sealed class CannedResponseHandler(HttpResponseMessage response, string? finalUrl, Exception? error) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (error != null)
            {
                throw error;
            }
            response.RequestMessage = finalUrl == null ? request : new HttpRequestMessage(HttpMethod.Get, finalUrl);
            return Task.FromResult(response);
        }
    }

    private static HttpResponseMessage Respond(int statusCode, string body = "", IReadOnlyDictionary<string, string>? headers = null)
    {
        var response = new HttpResponseMessage((HttpStatusCode)statusCode) { Content = new StringContent(body) };
        if (headers != null)
        {
            foreach (var (name, value) in headers)
            {
                response.Headers.TryAddWithoutValidation(name, value);
            }
        }
        return response;
    }

    private static async Task<UnblockServiceResult> CheckAsync(string service, HttpResponseMessage response, string? finalUrl = null, Exception? error = null)
    {
        using var client = new HttpClient(new CannedResponseHandler(response, finalUrl, error));
        var node = await UnblockChecker.CheckServicesAsync(client, [service], CancellationToken.None);
        await node.Services.Count.Should().BeEqualTo(1);
        return node.Services[0];
    }

    [Test]
    public async Task AnUnknownServiceIsReportedAsUnknownWithNoCheckDefined()
    {
        var result = await CheckAsync("Bogus", Respond(200));

        await result.Service.Should().BeEqualTo("Bogus");
        await result.Status.Should().BeEqualTo(EUnblockStatus.Unknown);
        await result.Evidence!.Reason.Should().BeEqualTo("no check defined");
    }

    [Test]
    [Arguments(200, EUnblockStatus.Ok)]
    [Arguments(403, EUnblockStatus.Risk)]
    [Arguments(429, EUnblockStatus.Risk)]
    [Arguments(451, EUnblockStatus.Unknown)]
    [Arguments(500, EUnblockStatus.Unknown)]
    public async Task YouTubeIsJudgedByItsStatusWhenNoMarkerOrRedirectFits(int statusCode, EUnblockStatus expected)
    {
        var result = await CheckAsync("YouTube", Respond(statusCode, "<html></html>"));

        await result.Status.Should().BeEqualTo(expected);
        await result.Evidence!.HttpStatusCode.Should().BeEqualTo(statusCode);
    }

    [Test]
    public async Task AYouTubeConsentRedirectIsOkWhateverTheStatusIs()
    {
        var result = await CheckAsync("YouTube", Respond(403), "https://consent.youtube.com/m?continue=x");

        await result.Status.Should().BeEqualTo(EUnblockStatus.Ok);
        await result.Evidence!.MatchedMarker.Should().BeEqualTo("consent redirect");
        await result.Evidence.Reason.Should().BeEqualTo("redirected to consent page");
    }

    [Test]
    public async Task AYouTubeAnswerCarriesItsEvidence()
    {
        var result = await CheckAsync("YouTube", Respond(200, "<html></html>"));

        await result.Status.Should().BeEqualTo(EUnblockStatus.Ok);
        await result.Evidence!.Reason.Should().BeEqualTo("reachable");
        await result.Evidence.HttpStatusCode.Should().BeEqualTo(200);
        await result.Evidence.FinalUrl.Should().BeEqualTo("https://www.youtube.com/");
    }

    [Test]
    [Arguments("Sorry, this page isn't available", "Sorry, this page isn't available")]
    [Arguments("not available in your region", "not available in your region")]
    [Arguments("SORRY, THIS PAGE ISN'T AVAILABLE", "Sorry, this page isn't available")]
    public async Task ANetflixRegionPageLocksIt(string bodyMarker, string expectedMarker)
    {
        var result = await CheckAsync("Netflix", Respond(200, $"<html>{bodyMarker}</html>"));

        await result.Status.Should().BeEqualTo(EUnblockStatus.Lock);
        await result.Evidence!.MatchedMarker.Should().BeEqualTo(expectedMarker);
        await result.Evidence.Reason.Should().BeEqualTo("region restriction page");
    }

    [Test]
    public async Task ANetflixLoginRedirectIsOk()
    {
        var result = await CheckAsync("Netflix", Respond(200), "https://www.netflix.com/login");

        await result.Status.Should().BeEqualTo(EUnblockStatus.Ok);
        await result.Evidence!.MatchedMarker.Should().BeEqualTo("login wall");
        await result.Evidence.Reason.Should().BeEqualTo("redirected to login page");
    }

    [Test]
    public async Task ANetflixTitlePageIsOkWhenItDoesNotRefuse()
    {
        var result = await CheckAsync("Netflix", Respond(200, "<html>the title</html>"), "https://www.netflix.com/title/81280792");

        await result.Status.Should().BeEqualTo(EUnblockStatus.Ok);
        await result.Evidence!.Reason.Should().BeEqualTo("reachable");
    }

    [Test]
    public async Task ANetflixTitlePageThatRefusesIsUnknown()
    {
        var result = await CheckAsync("Netflix", Respond(200, "<html>this content is not available here</html>"), "https://www.netflix.com/title/81280792");

        await result.Status.Should().BeEqualTo(EUnblockStatus.Unknown);
        await result.Evidence!.Reason.Should().BeEqualTo("unexpected response");
    }

    [Test]
    [Arguments(403, EUnblockStatus.Risk)]
    [Arguments(429, EUnblockStatus.Risk)]
    [Arguments(451, EUnblockStatus.Unknown)]
    [Arguments(500, EUnblockStatus.Unknown)]
    public async Task NetflixIsJudgedByItsStatusWhenNoMarkerOrRedirectFits(int statusCode, EUnblockStatus expected)
    {
        var result = await CheckAsync("Netflix", Respond(statusCode, "<html></html>"));

        await result.Status.Should().BeEqualTo(expected);
    }

    [Test]
    [Arguments("not available in your country")]
    [Arguments("isn't available in your country")]
    public async Task AGeminiCountryPageLocksIt(string marker)
    {
        var result = await CheckAsync("Gemini", Respond(200, $"<html>{marker}</html>"));

        await result.Status.Should().BeEqualTo(EUnblockStatus.Lock);
        await result.Evidence!.MatchedMarker.Should().BeEqualTo(marker);
        await result.Evidence.Reason.Should().BeEqualTo("region restriction page");
    }

    [Test]
    public async Task AGeminiSorryRedirectIsARisk()
    {
        var result = await CheckAsync("Gemini", Respond(200), "https://www.google.com/sorry/index");

        await result.Status.Should().BeEqualTo(EUnblockStatus.Risk);
        await result.Evidence!.MatchedMarker.Should().BeEqualTo("sorry redirect");
        await result.Evidence.Reason.Should().BeEqualTo("redirected to google sorry page");
    }

    [Test]
    public async Task AGeminiLoginRedirectIsOk()
    {
        var result = await CheckAsync("Gemini", Respond(200), "https://accounts.google.com/v3/signin");

        await result.Status.Should().BeEqualTo(EUnblockStatus.Ok);
        await result.Evidence!.MatchedMarker.Should().BeEqualTo("login wall");
    }

    [Test]
    public async Task AGeminiCountryPageBeatsTheSorryRedirect()
    {
        var result = await CheckAsync("Gemini", Respond(200, "<html>isn't available in your country</html>"), "https://www.google.com/sorry/index");

        await result.Status.Should().BeEqualTo(EUnblockStatus.Lock);
        await result.Evidence!.MatchedMarker.Should().BeEqualTo("isn't available in your country");
    }

    [Test]
    [Arguments(200, EUnblockStatus.Ok)]
    [Arguments(403, EUnblockStatus.Risk)]
    [Arguments(429, EUnblockStatus.Risk)]
    [Arguments(451, EUnblockStatus.Unknown)]
    [Arguments(500, EUnblockStatus.Unknown)]
    public async Task GeminiIsJudgedByItsStatusWhenNoMarkerOrRedirectFits(int statusCode, EUnblockStatus expected)
    {
        var result = await CheckAsync("Gemini", Respond(statusCode, "<html></html>"));

        await result.Status.Should().BeEqualTo(expected);
    }

    [Test]
    public async Task ACloudflareChallengeHeaderIsARisk()
    {
        var result = await CheckAsync("ChatGPT", Respond(200, "<html></html>", new Dictionary<string, string> { ["cf-mitigated"] = "challenge" }));

        await result.Status.Should().BeEqualTo(EUnblockStatus.Risk);
        await result.Evidence!.MatchedMarker.Should().BeEqualTo("cf-mitigated: challenge");
        await result.Evidence.Reason.Should().BeEqualTo("cloudflare challenge header");
    }

    [Test]
    [Arguments("Just a moment")]
    [Arguments("Verify you are human")]
    [Arguments("cf-challenge")]
    [Arguments("unusual activity")]
    [Arguments("unusual traffic")]
    public async Task AChatGptChallengeMarkerIsARisk(string marker)
    {
        var result = await CheckAsync("ChatGPT", Respond(200, $"<html>{marker}</html>"));

        await result.Status.Should().BeEqualTo(EUnblockStatus.Risk);
        await result.Evidence!.MatchedMarker.Should().BeEqualTo(marker);
        await result.Evidence.Reason.Should().BeEqualTo("challenge marker in page");
    }

    [Test]
    [Arguments("not available in your country")]
    [Arguments("unsupported region")]
    [Arguments("not available in your region")]
    public async Task AChatGptRegionPageLocksIt(string marker)
    {
        var result = await CheckAsync("ChatGPT", Respond(200, $"<html>{marker}</html>"));

        await result.Status.Should().BeEqualTo(EUnblockStatus.Lock);
        await result.Evidence!.MatchedMarker.Should().BeEqualTo(marker);
        await result.Evidence.Reason.Should().BeEqualTo("region restriction page");
    }

    [Test]
    public async Task AChatGptChallengeHeaderBeatsALockMarker()
    {
        var result = await CheckAsync("ChatGPT",
            Respond(200, "<html>unsupported region</html>", new Dictionary<string, string> { ["cf-mitigated"] = "challenge" }));

        await result.Status.Should().BeEqualTo(EUnblockStatus.Risk);
        await result.Evidence!.MatchedMarker.Should().BeEqualTo("cf-mitigated: challenge");
    }

    [Test]
    [Arguments(200, EUnblockStatus.Ok)]
    [Arguments(403, EUnblockStatus.Risk)]
    [Arguments(429, EUnblockStatus.Risk)]
    [Arguments(451, EUnblockStatus.Unknown)]
    [Arguments(500, EUnblockStatus.Unknown)]
    public async Task ChatGptIsJudgedByItsStatusWhenNoMarkerOrRedirectFits(int statusCode, EUnblockStatus expected)
    {
        var result = await CheckAsync("ChatGPT", Respond(statusCode, "<html></html>"));

        await result.Status.Should().BeEqualTo(expected);
    }

    [Test]
    public async Task ARefusedConnectionFailsTheCheck()
    {
        var error = new HttpRequestException("refused", new SocketException((int)SocketError.ConnectionRefused));
        var result = await CheckAsync("YouTube", Respond(200), error: error);

        await result.Status.Should().BeEqualTo(EUnblockStatus.Fail);
        await result.Evidence!.Reason.Should().BeEqualTo("connection refused");
    }

    [Test]
    public async Task ATimeoutFailsTheCheck()
    {
        var error = new TaskCanceledException();
        var result = await CheckAsync("YouTube", Respond(200), error: error);

        await result.Status.Should().BeEqualTo(EUnblockStatus.Fail);
        await result.Evidence!.Reason.Should().BeEqualTo("timeout");
    }

    [Test]
    public async Task ACancelledCheckFailsTheCheck()
    {
        using var client = new HttpClient(new CannedResponseHandler(Respond(200), null, null));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var node = await UnblockChecker.CheckServicesAsync(client, ["YouTube"], cts.Token);

        await node.Services.Count.Should().BeEqualTo(1);
        await node.Services[0].Status.Should().BeEqualTo(EUnblockStatus.Fail);
        await node.Services[0].Evidence!.Reason.Should().BeEqualTo("cancelled");
    }
}
