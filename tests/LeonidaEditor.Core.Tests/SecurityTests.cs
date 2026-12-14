using LeonidaEditor.Core.Engine;
using LeonidaEditor.Core.Security;
using Xunit;

namespace LeonidaEditor.Core.Tests;

public class SessionTokenTests
{
    [Fact]
    public void Tokens_match_the_format_the_engine_requires()
    {
        for (var i = 0; i < 200; i++)
        {
            Assert.True(SessionToken.IsValid(SessionToken.Create()));
        }
    }

    [Fact]
    public void Tokens_are_not_repeated()
    {
        var seen = new HashSet<string>();
        for (var i = 0; i < 1000; i++)
        {
            Assert.True(seen.Add(SessionToken.Create()));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("has spaces in it but is long enough to pass the length")]
    [InlineData("abc/def+ghi=abc/def+ghi=abc/def+ghi=abc")]
    public void Malformed_tokens_are_rejected(string? token) => Assert.False(SessionToken.IsValid(token));
}

public class ExternalLinksTests
{
    [Theory]
    [InlineData("https://github.com/M4TDOA/LeonidaEditor")]
    [InlineData("https://garlicsaves.com/")]
    [InlineData("https://support.xbox.com/help")]
    public void Known_sites_open(string address) => Assert.True(ExternalLinks.IsAllowed(address));

    [Theory]
    [InlineData("http://127.0.0.1:51234/")]
    [InlineData("http://user@github.com/")]
    [InlineData("https://user@github.com/")]
    [InlineData("file:///C:/Windows/System32/")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("http://github.com/")]                     // not https
    [InlineData("https://github.com.evil.example/")]
    [InlineData("https://evilgithub.com/")]
    [InlineData("https://github.com:8443/")]
    [InlineData("https://discord.gg/abc")]
    [InlineData("not a url")]
    [InlineData("")]
    [InlineData(null)]
    public void Everything_else_is_refused(string? address) => Assert.False(ExternalLinks.IsAllowed(address));
}

public class EngineClientTests
{
    [Theory]
    [InlineData("api/state")]
    [InlineData("api/xbox-cloud/upload")]
    public void Api_paths_are_accepted(string path) => EngineClient.ValidatePath(path);

    [Theory]
    [InlineData("")]
    [InlineData("/api/state")]
    [InlineData("api/../secret")]
    [InlineData("http://example.com/api/state")]
    [InlineData("api//state")]
    [InlineData("api\\state")]
    public void Other_paths_are_refused(string path) =>
        Assert.Throws<ArgumentException>(() => EngineClient.ValidatePath(path));

    [Fact]
    public void Only_loopback_engines_are_accepted()
    {
        Assert.Throws<ArgumentException>(() => Create("http://192.168.1.20:7283/"));
        Assert.Throws<ArgumentException>(() => Create("https://127.0.0.1:7283/"));

        static void Create(string address)
        {
            using var client = new EngineClient(new Uri(address), SessionToken.Create());
        }
    }
}

public class EngineLayoutTests
{
    [Fact]
    public void Paths_outside_the_install_folder_are_not_inside()
    {
        var root = Path.Combine(Path.GetTempPath(), "gd-root");
        Assert.True(EngineLayout.IsInside(root, Path.Combine(root, "engine", "main.py")));
        Assert.False(EngineLayout.IsInside(root, Path.Combine(root, "..", "elsewhere", "main.py")));
        Assert.False(EngineLayout.IsInside(root, root + "-evil" + Path.DirectorySeparatorChar + "main.py"));
    }
}

public class RequestBodyTests
{
    /// The engine refuses a JSON body without a Content-Length (bad_request).
    /// This was the "Use this account" bug on the Xbox page.
    [Fact]
    public async Task Json_bodies_are_sent_with_a_content_length()
    {
        using var handler = new CaptureHandler();
        using var client = new EngineClient(new Uri("http://127.0.0.1:51234/"), SessionToken.Create(), handler);

        await client.XboxConfirmAsync("2035456122", TestContext.Current.CancellationToken);

        Assert.Equal("""{"titleId":"2035456122"}""", handler.Body);
        Assert.Equal((long?)handler.Body!.Length, handler.ContentLength);
    }

    [Fact]
    public async Task Calls_without_a_body_send_an_empty_object()
    {
        using var handler = new CaptureHandler();
        using var client = new EngineClient(new Uri("http://127.0.0.1:51234/"), SessionToken.Create(), handler);

        await client.DownloadAsync(TestContext.Current.CancellationToken);

        Assert.Equal("{}", handler.Body);
        Assert.Equal((long?)2, handler.ContentLength);
    }

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public string? Body { get; private set; }
        public long? ContentLength { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            ContentLength = request.Content?.Headers.ContentLength;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent("{}") };
        }
    }
}
