using System.Text.Json.Nodes;
using LeonidaEditor.Core;
using Xunit;

namespace LeonidaEditor.Core.Tests;

public class DiagnosticsTests
{
    [Fact]
    public void Personal_details_are_taken_out()
    {
        var log = """
        2026-12-13 PS5 at 192.168.1.44 paired; console fe80::1c2b:3a4d:5e6f:7a8b%12
        xuid=2533274812345678 gamertag: "Mathias123" token=abc.def.ghi
        Authorization: XBL3.0 x=1234;eyJhbGciOi
        Saved to C:\Users\Mathias\AppData\Local\LeonidaEditor\engine-data
        mail me@example.com, key 9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08
        save SARC0003 money 500000
        """;
        var r = Diagnostics.Redact(log);
        foreach (var leak in new[] { "192.168.1.44", "fe80::1c2b", "2533274812345678", "Mathias123", "abc.def.ghi", "eyJhbGciOi", @"Users\Mathias", "me@example.com", "9f86d081884c7d65" })
        {
            Assert.DoesNotContain(leak, r, StringComparison.Ordinal);
        }
        Assert.Contains("SARC0003", r, StringComparison.Ordinal);   // useful details stay
        Assert.Contains("500000", r, StringComparison.Ordinal);
        Assert.Contains(@"C:\Users\<user>\AppData", r, StringComparison.Ordinal);
    }

    [Fact]
    public void Report_keeps_only_the_end_of_each_log()
    {
        var text = string.Join("\n", Enumerable.Range(1, 100).Select(i => $"line {i}"));
        var d = Diagnostics.Build("1.3.0", "Engine running", "Windows 11", [("engine.log", text)], 10);
        Assert.Contains("line 100", d, StringComparison.Ordinal);
        Assert.DoesNotContain("line 90\n", d.Replace("\r", "", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("App: 1.3.0", d, StringComparison.Ordinal);
    }
}

public class UpdateCheckTests
{
    private static JsonNode Latest(string tag, bool draft = false, string url = "https://github.com/M4TDOA/LeonidaEditor/releases/tag/v1.4.0") =>
        JsonNode.Parse($$"""{"tag_name":"{{tag}}","draft":{{(draft ? "true" : "false")}},"prerelease":false,"html_url":"{{url}}"}""")!;

    [Fact]
    public void A_newer_release_is_offered()
    {
        var u = UpdateCheck.Newer(Latest("v1.4.0"), "1.3.0+abc123");
        Assert.Equal("1.4.0", u!.Version);
        Assert.Equal("https://github.com/M4TDOA/LeonidaEditor/releases/tag/v1.4.0", u.PageUrl);
    }

    [Fact]
    public void Same_older_draft_or_odd_answers_offer_nothing()
    {
        Assert.Null(UpdateCheck.Newer(Latest("v1.3.0"), "1.3.0"));
        Assert.Null(UpdateCheck.Newer(Latest("v1.2.9"), "1.3.0"));
        Assert.Null(UpdateCheck.Newer(Latest("v9.0.0", draft: true), "1.3.0"));
        Assert.Null(UpdateCheck.Newer(JsonNode.Parse("""{"message":"Not Found"}"""), "1.3.0"));
        Assert.Null(UpdateCheck.Newer(null, "1.3.0"));
    }

    [Fact]
    public void A_link_elsewhere_falls_back_to_the_project_page()
    {
        Assert.Equal(UpdateCheck.ReleasesPage, UpdateCheck.Newer(Latest("v2.0.0", url: "https://evil.example/x"), "1.3.0")!.PageUrl);
    }
}
