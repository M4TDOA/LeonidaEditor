using System.Text.Json.Nodes;
using LeonidaEditor.Core.Engine;
using Xunit;

namespace LeonidaEditor.Core.Tests;

public class WardrobeTests
{
    private static readonly JsonNode Items = JsonNode.Parse("""
    {"characters":[{"key":"lucia","name":"Lucia","have":["t1"]},{"key":"jason","name":"Jason","have":[]}],
     "removableClothing":{"lucia":{"items":["t1","zz"]}},
     "barber":{"characters":[{"key":"jason","current":{"beard":{"id":"b2"}},"problem":null},{"key":"lucia","current":{},"problem":"barber_no_hair"}],
               "offer":{"jason":{"beard":[{"id":"b1","name":"Heavy Stubble"},{"id":"b2","name":"Smart Stubble"}],"chest":[{"id":"c1","name":"x"}]},
                        "lucia":{"style":[{"id":"s1","name":"Ponytail"}]}}},
     "tattoos":{"offer":[{"id":"ta","who":"jason","name":"Abstract Line","way":"experimental"},{"id":"tb","who":"lucia","name":"Old","retired":true}],
                "characters":{"jason":{"have":{"ta":1}}}},
     "charLooks":{"presets":{"lucia":[{"id":"mandy","name":"Mandy","about":"the neighbour"}]}}}
    """)!;

    private static readonly JsonNode Catalog = JsonNode.Parse("""
    {"items":[{"id":"t1","cat":"tops","c":"L","tg":["game"]},
              {"id":"t2","cat":"tops","c":"LJ","tg":["edited"]},
              {"id":"t3","cat":"tops","c":"J","tg":["game","story"]},
              {"id":"g1","cat":"gear","c":"LJ","tg":["game"]},
              {"id":"t4","cat":"tops","c":"L","tg":["game"]}],
     "labels":{"t1":["Scoop Neck Tank",0],"t2":["Edited Hoodie"],"t3":["Story Jacket"],"g1":["Rope"]}}
    """)!;

    [Fact]
    public void Wardrobe_lists_named_clothes_with_their_caveats()
    {
        var w = WardrobeReader.Read(Items, Catalog);
        Assert.Equal(["Edited Hoodie", "Scoop Neck Tank", "Story Jacket"], w.Items.Select(i => i.Name));
        Assert.True(w.Items.Single(i => i.Id == "t2").Experimental);
        Assert.False(w.Items.Single(i => i.Id == "t1").Experimental);
        Assert.StartsWith("Story item", w.Items.Single(i => i.Id == "t3").Note, StringComparison.Ordinal);
        Assert.True(w.Items.Single(i => i.Id == "t2").Jason);
        Assert.False(w.Items.Single(i => i.Id == "t1").Jason);
        Assert.True(w.Have["lucia"].Contains("t1"));
        Assert.Equal(["Scoop Neck Tank"], w.Removable["lucia"].Select(i => i.Name));
    }

    [Fact]
    public void Looks_read_barber_tattoos_and_presets()
    {
        var l = LooksReader.Read(Items);
        var beard = l.Barber["jason"].Single();
        Assert.Equal("Beard", beard.Label);
        Assert.Equal("b2", beard.Current);
        Assert.Equal(2, beard.Options.Count);
        Assert.Equal("barber_no_hair", l.BarberProblem["lucia"]);
        Assert.Equal(["Abstract Line"], l.Tattoos.Select(t => t.Name));
        Assert.True(l.Tattoos[0].Experimental);
        Assert.True(l.TattoosHave["jason"].Contains("ta"));
        Assert.Equal("Mandy", l.Presets["lucia"].Single().Name);
        Assert.Empty(l.Presets["jason"]);
    }
}
