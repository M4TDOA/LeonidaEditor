using System.Text.Json.Nodes;
using LeonidaEditor.Core.Engine;
using Xunit;

namespace LeonidaEditor.Core.Tests;

public class EditGroupsTests
{
    private static JsonObject Applied() => (JsonObject)JsonNode.Parse("""
    {"money":[{"inv":1,"idx":0,"value":5,"newValue":9},{"inv":1,"idx":1,"value":5,"newValue":9}],
     "ammo":[],
     "garage":{"add":[{"model":"a"}],"experimental":true},
     "world":{"teleport":{"spot":"x"},"news":{"read":"all"}},
     "cheats":{"unlock":"all"},
     "mystery":{"x":1},
     "slot":"SARC0003","selectionId":"s1"}
    """)!;

    [Fact]
    public void Edits_are_grouped_by_area_with_counts()
    {
        var g = EditGroups.Read(Applied());
        Assert.Equal(["Money and ammo", "Vehicles and garages", "World, phone and player", "Cheats", "Other changes (mystery)"], g.Select(x => x.Label));
        Assert.Equal(2, g[0].Count);
        Assert.Equal(["money"], g[0].Keys);          // empty ammo isn't listed
        Assert.Equal(2, g[2].Count);
        Assert.Empty(EditGroups.Read(null));
    }

    [Fact]
    public void Removing_a_group_keeps_the_rest()
    {
        var applied = Applied();
        var vehicles = EditGroups.Read(applied).Single(x => x.Label == "Vehicles and garages");
        var rest = EditGroups.Without(applied, vehicles)!;
        Assert.Null(rest["garage"]);
        Assert.NotNull(rest["money"]);
        Assert.Null(rest["slot"]);
        Assert.Equal(4, EditGroups.Read(rest).Count);
    }

    [Fact]
    public void Removing_the_last_group_leaves_nothing()
    {
        var only = (JsonObject)JsonNode.Parse("""{"cheats":{"unlock":"all"},"garage":{"experimental":true}}""")!;
        Assert.Single(EditGroups.Read(only));
        Assert.Null(EditGroups.Without(only, EditGroups.Read(only)[0]));
    }
}
