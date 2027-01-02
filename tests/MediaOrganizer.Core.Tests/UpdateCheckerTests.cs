using System.Net;
using MediaOrganizer.Core.Updates;

namespace MediaOrganizer.Core.Tests;

public sealed class UpdateCheckerTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 1, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly TempLibrary _library = new();
    private readonly Clock _clock = new(Start);
    private FakeHttp _http = new();

    public void Dispose()
    {
        _http.Dispose();
        _library.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private GitHubReleases Releases() => new(new HttpClient(_http, disposeHandler: false));

    private UpdateChecker Checker(string current = "1.5.0", bool isPreRelease = false) =>
        new(Releases(), _library.Data.UpdateFile, _clock, Version.Parse(current), isPreRelease);

    private static string Json(string tag) => $$"""{"tag_name":"{{tag}}","assets":[]}""";

    private void Answer(string tag) => Respond(h => h.Json(HttpMethod.Get, GitHubReleases.LatestReleaseApi, Json(tag)));

    private void Respond(Action<FakeHttp> routes)
    {
        _http = new FakeHttp();
        routes(_http);
    }

    [Theory]
    [InlineData("1.5.0", "v1.6.0", "1.6.0")]
    [InlineData("1.9.0", "v1.10.0", "1.10.0")]
    [InlineData("1.5.0.0", "v1.5.0", null)]     // o programa compilado traz quatro partes
    [InlineData("1.6.0", "v1.5.0", null)]
    [InlineData("1.5.0", "v2", null)]           // número incompleto não vale
    [InlineData("1.5.0", "teste", null)]
    public async Task OnlyAHigherVersionIsNew(string current, string tag, string? expected)
    {
        Answer(tag);
        var checker = Checker(current);

        await checker.CheckAsync(Ct);

        Assert.Equal(expected, checker.Available?.ToString());
    }

    /// <summary>A 1.6.0-rc.1 vem antes da 1.6.0, mas o número é o mesmo.</summary>
    [Theory]
    [InlineData("v1.6.0", "1.6.0")]
    [InlineData("v1.6.1", "1.6.1")]
    [InlineData("v1.5.0", null)]
    public async Task APreReleaseIsOlderThanTheFinalVersion(string tag, string? expected)
    {
        Answer(tag);
        var checker = Checker("1.6.0", isPreRelease: true);

        await checker.CheckAsync(Ct);

        Assert.Equal(expected, checker.Available?.ToString());
    }

    [Theory]
    [InlineData("1.6.0", "1.6.0", false)]
    [InlineData("1.6.0+e9358b9", "1.6.0", false)]           // o commit de onde saiu, com hífen ou não, não conta
    [InlineData("1.6.0+mac-arm64", "1.6.0", false)]
    [InlineData("1.6.0-rc.1", "1.6.0-rc.1", true)]
    [InlineData("1.6.0-rc.1+e9358b9", "1.6.0-rc.1", true)]
    public void TheAppKnowsIfItIsAPreRelease(string compiled, string text, bool isPreRelease) =>
        Assert.Equal((text, isPreRelease), AppVersion.Read(compiled));

    public static TheoryData<string> Failures => ["sem internet", "demora", "403", "404", "HTML com 200", "lista com 200", "JSON sem tag_name"];

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task FailureKeepsWhatWasKnown(string failure)
    {
        Answer("v1.6.0");
        await Checker().CheckAsync(Ct);
        const string url = GitHubReleases.LatestReleaseApi;
        Respond(h => _ = failure switch
        {
            "sem internet" => h.On(HttpMethod.Get, url, () => throw new HttpRequestException("No such host is known.")),
            "demora" => h.On(HttpMethod.Get, url, () => throw new TaskCanceledException("Timeout")),
            "403" => h.Json(HttpMethod.Get, url, Json("v1.7.0"), HttpStatusCode.Forbidden),
            "404" => h.Json(HttpMethod.Get, url, Json("v1.7.0"), HttpStatusCode.NotFound),
            "HTML com 200" => h.Json(HttpMethod.Get, url, "<html>Aceite os termos do Wi-Fi</html>"),
            "lista com 200" => h.Json(HttpMethod.Get, url, "[1]"),
            _ => h.Json(HttpMethod.Get, url, """{"message":"oi"}"""),
        });
        var checker = Checker();

        Assert.False(await checker.CheckAsync(Ct));

        Assert.Equal("1.6.0", checker.Available?.ToString());
        _clock.Now += TimeSpan.FromHours(25);
        await checker.CheckIfDueAsync(Ct);
        Assert.Equal(2, _http.Requests.Count);
    }

    [Fact]
    public async Task AsksAtMostOnceADay()
    {
        Answer("v1.6.0");
        var checker = Checker();
        await checker.CheckIfDueAsync(Ct);
        Assert.Single(_http.Requests);

        _clock.Now = Start.AddHours(23);
        await checker.CheckIfDueAsync(Ct);
        Assert.Single(_http.Requests);

        _clock.Now = Start.AddHours(25);
        await checker.CheckIfDueAsync(Ct);
        Assert.Equal(2, _http.Requests.Count);
    }

    [Fact]
    public async Task AClockThatWasAheadDoesNotSilenceIt()
    {
        Answer("v1.6.0");
        _clock.Now = Start.AddYears(4);
        await Checker().CheckAsync(Ct);
        _clock.Now = Start;

        await Checker().CheckIfDueAsync(Ct);

        Assert.Equal(2, _http.Requests.Count);
    }

    [Fact]
    public async Task AnotherCheckerRemembersTheResult()
    {
        Answer("v1.6.0");
        await Checker().CheckAsync(Ct);

        Assert.Equal("1.6.0", Checker().Available?.ToString());
        Assert.Null(Checker("1.6.0").Available);
        Assert.Single(_http.Requests);
    }

    [Fact]
    public async Task ADamagedOrReadOnlyFileDoesNotStopTheApp()
    {
        File.WriteAllText(_library.Data.UpdateFile, "{");
        Assert.Null(Checker().Available);

        File.Delete(_library.Data.UpdateFile);
        Directory.CreateDirectory(_library.Data.UpdateFile); // no lugar do arquivo: gravar falha
        Answer("v1.6.0");
        var checker = Checker();

        Assert.True(await checker.CheckAsync(Ct));
        Assert.Equal("1.6.0", checker.Available?.ToString());
    }

    [Fact]
    public async Task TheRequestSaysOnlyWhatIsNeeded()
    {
        Answer("v1.6.0");
        await Releases().LatestAsync(Ct);

        var (method, url, body, request) = Assert.Single(_http.Requests);
        Assert.Equal((HttpMethod.Get, GitHubReleases.LatestReleaseApi, null), (method, url, body));
        Assert.Equal(["Accept: application/vnd.github+json", $"User-Agent: MediaOrganizer/{AppVersion.Text}"],
            request.Headers.Select(h => $"{h.Key}: {string.Join(',', h.Value)}").Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task ReadsTheFilesOfTheRelease()
    {
        Respond(h => h.Json(HttpMethod.Get, GitHubReleases.LatestReleaseApi, """
            {"tag_name":"v1.6.0","assets":[
              {"name":"a.zip","browser_download_url":"https://github.com/a.zip","size":12,"digest":"sha256:ABcd"},
              {"name":"b.zip","browser_download_url":"https://github.com/b.zip","size":3,"digest":null},
              {"name":"c.zip","browser_download_url":"https://github.com/c.zip","size":4,"digest":"md5:12"},
              {"name":"sem endereço","size":4}]}
            """));

        var release = await Releases().LatestAsync(Ct);

        Assert.Equal(new Version(1, 6, 0), release?.Version);
        Assert.Equal(
        [
            new ReleaseAsset("a.zip", new Uri("https://github.com/a.zip"), 12, "abcd"),
            new ReleaseAsset("b.zip", new Uri("https://github.com/b.zip"), 3, null),
            new ReleaseAsset("c.zip", new Uri("https://github.com/c.zip"), 4, null),
        ], release!.Assets);
    }
}
