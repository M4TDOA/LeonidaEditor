using System.Text.Json.Nodes;
using LeonidaEditor.Core.Engine;
using Xunit;

namespace LeonidaEditor.Core.Tests;

public class CompletionPlannerTests
{
    private static JsonNode Completion() => JsonNode.Parse("""
    {"checklist":{"lines":[
        {"key":"story","done":false,"percent":9.9},
        {"key":"bankjobs","done":false,"percent":40},
        {"key":"narcotics","done":false,"percent":0},
        {"key":"styles","done":false,"percent":92.8},
        {"key":"waink","done":false,"percent":0},
        {"key":"kenton","done":false,"percent":0},
        {"key":"races","done":true,"percent":100},
        {"key":"hoops","done":false,"percent":50},
        {"key":"animals","done":false,"percent":10}]},
     "robberies":{"lines":[{"key":"bankjobs","done":false},{"key":"convenience","done":false}]},
     "fencing":{"lines":[]},
     "collectibles":{"categories":[{"key":"watches","found":26,"entries":34},{"key":"kenton","blocked":"kenton_missions"}]},
     "hoops":{},
     "compendium":{},
     "activities2":{"lines":[]},
     "discovery":{"possible":["2cddda1c"]},
     "gyms":{"possible":0}}
    """)!;

    [Fact]
    public void Everything_takes_safe_lines_only()
    {
        var edit = CompletionPlanner.Everything(Completion(), out var lines)!["completion"]!;
        Assert.Equal(5, lines);   // bankjobs, narcotics, styles, hoops, animals; story, waink, kenton and races are left out
        Assert.Equal(["bankjobs"], edit["robberies"]!["lines"]!.AsArray().Select(x => x!.GetValue<string>()));
        Assert.Equal("large", edit["robberies"]!["vaults"]!.GetValue<string>());
        Assert.Equal("narcotics", edit["fencing"]!["lines"]![0]!.GetValue<string>());
        Assert.Equal("watches", edit["collectibles"]!["categories"]![0]!.GetValue<string>());
        Assert.Equal("skip", edit["collectibles"]!["watch_items"]!.GetValue<string>());
        Assert.Equal("all", edit["hoops"]!["hoops"]!.GetValue<string>());
        Assert.Equal("animals", edit["compendium"]!["groups"]![0]!.GetValue<string>());
        Assert.Equal("all", edit["discovery"]!["categories"]!.GetValue<string>());
        Assert.Null(edit["gyms"]);
        Assert.Null(edit["activities2"]);
    }

    [Fact]
    public void Lines_that_must_be_played_or_are_held_back_are_not_offered()
    {
        var c = Completion();
        Assert.False(CompletionPlanner.CanComplete(c, "story", false));
        Assert.False(CompletionPlanner.CanComplete(c, "waink", false));
        Assert.False(CompletionPlanner.CanComplete(c, "races", true));
        Assert.True(CompletionPlanner.CanComplete(c, "styles", false));
        Assert.Null(CompletionPlanner.ForLine(c, "kenton"));
        Assert.False(CompletionPlanner.CanComplete(JsonNode.Parse("""{"robberies":null}"""), "bankjobs", false));
    }

    [Fact]
    public void Nothing_left_gives_no_edit()
    {
        var done = JsonNode.Parse("""{"checklist":{"lines":[{"key":"bankjobs","done":true}]},"robberies":{"lines":[]}}""");
        Assert.Null(CompletionPlanner.Everything(done, out var n));
        Assert.Equal(0, n);
    }

    [Fact]
    public void Only_lines_the_preview_moves_are_kept()
    {
        var c = Completion();
        var preview = JsonNode.Parse("""
        {"ok":true,"lines":[{"key":"bankjobs","percent":100,"done":true},{"key":"styles","percent":92.8},{"key":"hoops","percent":100},{"key":"story","percent":9.9}]}
        """);
        var up = CompletionPlanner.Improved(c, preview);
        Assert.Equal(["bankjobs", "hoops"], up.Order(StringComparer.Ordinal));
        var edit = CompletionPlanner.Everything(c, out var n, up)!["completion"]!;
        Assert.Equal(2, n);
        Assert.Null(edit["collectibles"]);
        Assert.Empty(CompletionPlanner.Improved(c, JsonNode.Parse("""{"ok":false,"failed":["hoops"]}""")));
        Assert.Equal("f.sav", CompletionPlanner.PreviewBody(c, "f.sav")["file"]!.GetValue<string>());
    }
}
