using System.Text.Json.Nodes;
using LeonidaEditor.Core.Engine;
using Xunit;

namespace LeonidaEditor.Core.Tests;

public class GarageExtrasTests
{
    private static readonly JsonNode Garage = JsonNode.Parse("""
    {"catalogue":[
       {"model":"aa","label":"Buzzard","class":"Aircraft","tag":"garage_unseen"},
       {"model":"bb","label":"Flatbed Trailer","class":"Trailers","tag":"garage_unseen"},
       {"model":"cc","label":"Crane","class":"Industrial","tag":"garage_unseen","crashWarn":true},
       {"model":"dd","label":"Elegy","class":"Sports","tag":"garage_seen"}],
     "policeLooks":[{"model":"pp","label":"Police '19 Buffalo","variant":null},{"model":"pq","label":"Police Bison","variant":"v18","experimental":true},
                   {"model":"ps","label":"Aleutian (police spec)","policeSpec":true,"experimental":true}],
     "paintFinishes":{"items":[{"item":"f1","name":"Flip"},{"item":"f2","name":null}]},
     "properties":[{"id":"g1","label":"Garage g1","name":"","owned":true,"removal":{"removable":true}},
                   {"id":"g2","label":"Story garage","owned":true,"removal":{"removable":false,"detail":"the story gives it"}},
                   {"id":"g3","label":"Not mine","owned":false,"removal":{"removable":true}}],
     "vehicles":[{"key":"k1","label":"'70 Ganado","model":"m1","modEdit":true,"paintFinish":{"item":"f9","name":"Gloss","edit":true},
                  "mods":{"slots":{"spoiler":{"part":"p1"},"bumper_f":{"part":null}}}}]}
    """)!;

    [Fact]
    public void Special_vehicles_leave_out_trailers_and_crash_risks()
    {
        var info = GarageReader.Read(Garage);
        Assert.Equal(["Buzzard"], info.Special.Select(c => c.Label));
        Assert.True(info.Special[0].Experimental);
        Assert.Equal(["Elegy"], info.Cars.Select(c => c.Label));
    }

    [Fact]
    public void Police_looks_carry_their_variant()
    {
        var police = GarageReader.Read(Garage).Police;
        Assert.Equal(3, police.Count);
        Assert.Equal("v18", police.Single(p => p.Model == "pq").Variant);
        Assert.True(police.Single(p => p.Model == "pq").Experimental);
        var spec = police.Single(p => p.Model == "ps");
        Assert.True(spec.PoliceSpec);
        Assert.False(spec.Police);
        Assert.False(police.Single(p => p.Model == "pp").Experimental);
        Assert.Null(police.Single(p => p.Model == "pp").Variant);
    }

    [Fact]
    public void Paint_mods_and_garages_are_read()
    {
        var info = GarageReader.Read(Garage);
        Assert.Equal(["Flip"], info.Finishes.Select(f => f.Name));
        Assert.Equal(["g1", "g2"], info.Properties.Select(p => p.Id));
        Assert.True(info.Properties[0].Removable);
        Assert.Equal("the story gives it", info.Properties[1].Why);
        var car = info.Owned.Single();
        Assert.True(car.CanMod);
        Assert.True(car.CanPaint);
        Assert.Equal("f9", car.Finish);
        Assert.Equal("p1", car.Parts["spoiler"]);
        Assert.Null(car.Parts["bumper_f"]);
    }

    [Fact]
    public void Mod_catalogue_names_parts_and_drops_slots_with_nothing_to_choose()
    {
        var cat = JsonNode.Parse("""
        {"models":{"m1":[
            {"slot":"spoiler","label":"Spoiler","options":["p1","p2"],"nullable":true},
            {"slot":"grill","label":"Grille","options":["g1"],"nullable":false},
            {"slot":"skirts","label":"Side skirts","options":["s1"],"nullable":true}]},
         "names":{"p1":"Ducktail","p2":"Wing"}}
        """);
        var slots = ModCatalogReader.Read(cat, "m1");
        Assert.Equal(["spoiler", "skirts"], slots.Select(s => s.Slot));
        Assert.Equal("Ducktail", slots[0].Options[0].Name);
        Assert.Equal("Part s1", slots[1].Options[0].Name);
        Assert.Empty(ModCatalogReader.Read(cat, "other"));
    }

    [Fact]
    public void A_second_mod_shop_visit_replaces_the_first_for_that_car()
    {
        var applied = SaveEdits.Merge(null, (JsonObject)JsonNode.Parse("""{"garage":{"mods":[{"key":"k1","set":{"spoiler":"p2"}}],"experimental":true}}""")!);
        applied = SaveEdits.Merge(applied, (JsonObject)JsonNode.Parse("""{"garage":{"mods":[{"key":"k1","set":{"spoiler":"p1","grill":"g1"}}],"experimental":true}}""")!);
        var mods = applied["garage"]!["mods"]!.AsArray();
        Assert.Single(mods);
        Assert.Equal("g1", mods[0]!["set"]!["grill"]!.GetValue<string>());
    }
}
