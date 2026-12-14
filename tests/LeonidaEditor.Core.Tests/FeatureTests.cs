using System.Text.Json.Nodes;
using LeonidaEditor.Core.Engine;
using Xunit;

namespace LeonidaEditor.Core.Tests;

public class SaveEditsTests
{
    private static JsonObject Obj(string json) => (JsonObject)JsonNode.Parse(json)!;

    [Fact]
    public void A_second_edit_keeps_the_first()
    {
        var applied = Obj("""{"money":[{"inv":1,"idx":42,"value":20000,"newValue":1000}],"ammo":[],"stats":[]}""");
        var merged = SaveEdits.Merge(applied, Obj("""{"world":{"teleport":{"spot":"s-1"}}}"""));

        Assert.Equal(1000, (int)merged["money"]![0]!["newValue"]!);
        Assert.Equal("s-1", (string)merged["world"]!["teleport"]!["spot"]!);
    }

    [Fact]
    public void Editing_the_same_row_again_keeps_the_original_value()
    {
        var applied = Obj("""{"money":[{"inv":1,"idx":42,"value":20000,"newValue":1000}]}""");
        var merged = SaveEdits.Merge(applied, Obj("""{"money":[{"inv":1,"idx":42,"value":1000,"newValue":5000}]}"""));

        var row = Assert.Single(merged["money"]!.AsArray());
        Assert.Equal(20000, (int)row!["value"]!);
        Assert.Equal(5000, (int)row["newValue"]!);
    }

    [Fact]
    public void Setting_a_row_back_to_its_original_removes_the_edit()
    {
        var applied = Obj("""{"money":[{"inv":1,"idx":42,"value":20000,"newValue":1000}]}""");
        var merged = SaveEdits.Merge(applied, Obj("""{"money":[{"inv":1,"idx":42,"value":1000,"newValue":20000}]}"""));

        Assert.Empty(merged["money"]!.AsArray());
    }

    [Fact]
    public void Lists_of_ids_are_combined_and_all_wins()
    {
        var applied = Obj("""{"guns":{"lucia":["a","b"]},"completion":{"cheats":{"cheats":["x"]}}}""");
        var merged = SaveEdits.Merge(applied, Obj("""{"guns":{"lucia":["b","c"],"jason":"all"},"completion":{"cheats":{"cheats":"all"}}}"""));

        Assert.Equal("""["a","b","c"]""", merged["guns"]!["lucia"]!.ToJsonString());
        Assert.Equal("all", (string)merged["guns"]!["jason"]!);
        Assert.Equal("all", (string)merged["completion"]!["cheats"]!["cheats"]!);
    }

    [Fact]
    public void Cars_added_twice_are_both_kept()
    {
        var applied = Obj("""{"garage":{"add":[{"model":"440851d8"}]}}""");
        var merged = SaveEdits.Merge(applied, Obj("""{"garage":{"add":[{"model":"440851d8"}]}}"""));

        Assert.Equal(2, merged["garage"]!["add"]!.AsArray().Count);
    }

    [Fact]
    public void A_new_teleport_replaces_the_old_one()
    {
        var applied = Obj("""{"world":{"teleport":{"custom":{"x":1,"y":2,"z":3}},"health":250}}""");
        var merged = SaveEdits.Merge(applied, Obj("""{"world":{"teleport":{"spot":"s-9"}}}"""));

        Assert.Equal("""{"spot":"s-9"}""", merged["world"]!["teleport"]!.ToJsonString());
        Assert.Equal(250, (int)merged["world"]!["health"]!);
    }

    [Fact]
    public void Nothing_applied_yet_starts_empty()
    {
        var merged = SaveEdits.Merge(null, Obj("""{"world":{"health":250}}"""));
        Assert.Empty(merged["money"]!.AsArray());
        Assert.Equal(250, (int)merged["world"]!["health"]!);
    }
}

public class FeatureReaderTests
{
    private static JsonNode Parse(string json) => JsonNode.Parse(json)!;

    [Fact]
    public void Weapons_list_offered_guns_missing_ammo_and_consumables()
    {
        var slot = Parse("""
        {"guns":{"characters":[{"key":"lucia","problem":null,"owned":[{"id":"o"}],
           "offered":[{"id":"6b992eee","label":"Hunting Knife","kind":"","type":"melee","thrown":false}]}]},
         "missingAmmo":{"characters":[{"key":"lucia","missing":[{"id":"743d4f54","label":"Pistol ammo","full":100}]}]},
         "consumables":{"characters":[{"key":"lucia","consumables":[{"id":"11b52f05","label":"Adrenaline","value":1,"max":3}]}]}}
        """);
        var lucia = Assert.Single(WeaponsReader.Read(slot));
        Assert.Equal("Lucia", lucia.Name);
        Assert.Equal("Melee", Assert.Single(lucia.Guns).Kind);
        Assert.Equal(1, lucia.GunsOwned);
        Assert.Equal(100, Assert.Single(lucia.MissingAmmo).Full);
        Assert.False(Assert.Single(lucia.Consumables).IsFull);
    }

    [Fact]
    public void Garage_offers_only_seen_road_cars_without_crash_warnings()
    {
        var garage = Parse("""
        {"maxVehicles":40,"problem":null,
         "spots":[{"free":true,"experimental":false},{"free":true,"experimental":true},{"free":false}],
         "catalogue":[
           {"model":"1","label":"Akane","class":"Coupes","tag":"garage_seen","edition":null,"editionCar":null,"crashWarn":false,"owned":false},
           {"model":"2","label":"Police Buffalo","class":"Other","tag":"garage_unseen","edition":null,"crashWarn":false},
           {"model":"3","label":"Deviant","class":"Muscle","tag":"edition","edition":"Ultimate","crashWarn":false},
           {"model":"4","label":"Crashy","class":"Sports","tag":"garage_seen","edition":null,"crashWarn":true}]}
        """);
        var info = GarageReader.Read(garage);
        Assert.Equal("Akane", Assert.Single(info.Cars).Label);
        Assert.Equal(1, info.FreeSpots);
    }

    [Fact]
    public void Teleport_spots_are_grouped_by_area()
    {
        var world = Parse("""
        {"teleport":{"character":"jason","area":"Leonida Keys","problem":null,"nearest":{"label":"Lock-up"},
          "spots":[{"id":"g1","label":"Ammu-Nation 1","area":"Vice City","kind":"ground"},
                   {"id":"s1","label":"Save spot 1","area":"Vice City","kind":"save"},
                   {"id":"g2","label":"Lock-up","area":"Leonida Keys","kind":"ground"}]}}
        """);
        var info = TeleportReader.Read(world);
        Assert.Equal(["Leonida Keys", "Vice City"], info.Areas);
        Assert.Equal("Lock-up", info.Nearest);
        Assert.Equal(3, info.Spots.Count);
    }

    [Fact]
    public void Cheats_and_progress_are_read()
    {
        var completion = Parse("""
        {"cheats":{"problem":null,"storyFlag":{"set":false},
           "cheats":[{"id":"1dbf68a3","name":"Drunk","effect":"Makes you drunk.","condition":"Spend $2,500 on alcohol.",
                      "buttons":["UP","LEFT"],"unlocked":true}]},
         "checklist":{"overall":{"stored":49.87},
           "lines":[{"label":"STORY COMPLETION","section":"STORY & TASKS","percent":9.9,"shown":9.9,"unit":"percent","done":false},
                    {"label":"OPTIONAL TASKS COMPLETED","section":"STORY & TASKS","percent":100,"shown":100,"of":100,"unit":"count","done":true}]}}
        """);
        var cheats = CompletionReader.ReadCheats(completion);
        Assert.Equal(1, cheats.Unlocked);
        Assert.Equal("↑  ←", Assert.Single(cheats.Cheats).ButtonText);

        var progress = CompletionReader.ReadProgress(completion);
        Assert.Equal(49.87, progress.Overall);
        Assert.Equal("Story completion", progress.Lines[0].Label);
        Assert.True(progress.Lines[1].Done);
    }

    [Fact]
    public void Missing_parts_give_empty_results_not_errors()
    {
        Assert.Empty(WeaponsReader.Read(null));
        Assert.Empty(GarageReader.Read(null).Cars);
        Assert.Empty(TeleportReader.Read(null).Spots);
        Assert.Empty(CompletionReader.ReadCheats(null).Cheats);
        Assert.Empty(PlayerReader.Read(null).Characters);
    }

    [Fact]
    public void Owned_cars_carry_only_the_edits_the_engine_allows()
    {
        var garage = Parse("""
        {"upgrades":{"supported":["turbo","nitrous"],"items":[{"id":"turbo","label":"Turbo"},{"id":"nitrous","label":"Nitrous"},{"id":"stage1","label":"Stage 1"}]},
         "plates":{"chars":"ABC123","length":8},
         "vehicles":[{"key":"8530fc4e","label":"'70 Ganado","where":"storage","owner":"jason","plate":"J26 4B7",
                      "plateEdit":false,"upgradeEdit":false,"conditionEdit":true,"condition":{"fuel":0.53,"dirt":0.09,"damaged":true},
                      "trackerEdit":false,"tracked":true},
                     {"key":"00000001","label":"Elegy","where":"garage","plate":"ABC 123","plateEdit":true,"upgradeEdit":true,
                      "upgrades":["turbo"],"conditionEdit":true,"condition":{"fuel":1.0,"dirt":0.0,"damaged":false}},
                     {"label":"No record"}]}
        """);
        var info = GarageReader.Read(garage);
        Assert.Equal(["turbo", "nitrous"], info.Upgrades.Select(u => u.Id));
        Assert.Equal(2, info.Owned.Count);
        var ganado = info.Owned.Single(c => c.Key == "8530fc4e");
        Assert.False(ganado.CanPlate);
        Assert.True(ganado.CanService);
        Assert.True(ganado.NeedsService);
        Assert.Equal("In storage", ganado.Where);
        var elegy = info.Owned.Single(c => c.Key == "00000001");
        Assert.True(elegy.CanPlate);
        Assert.False(elegy.NeedsService);
        Assert.Equal(["turbo"], elegy.Fitted);
    }

    [Fact]
    public void Plates_are_cleaned_the_way_the_engine_takes_them()
    {
        const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        Assert.Equal("ABC 123", GarageReader.CleanPlate(" abc 123 ", chars, 8));
        Assert.Equal("LEONIDA", GarageReader.CleanPlate("leo-nida!", chars, 8));
        Assert.Equal("ABCDEFGH", GarageReader.CleanPlate("abcdefghij", chars, 8));
        Assert.Null(GarageReader.CleanPlate("  ", chars, 8));
        Assert.Null(GarageReader.CleanPlate("!!", chars, 8));
    }

    [Fact]
    public void Phone_contacts_and_news_are_read()
    {
        var world = Parse("""
        {"contacts":{"add":[{"id":"86199a43"},{"id":"7deb89e3"}],"restore":[{"id":"0000abcd"}]},
         "news":{"unread":30,"canMarkRead":true}}
        """);
        var phone = PhoneReader.Read(world);
        Assert.Equal(3, phone.ContactsMissing);
        Assert.Equal(30, phone.NewsUnread);
        var all = PhoneReader.AllContacts(world);
        Assert.Equal(2, all["add"]!.AsArray().Count);
        Assert.Equal("0000abcd", all["restore"]![0]!.GetValue<string>());
        Assert.Equal(0, PhoneReader.Read(null).ContactsMissing);
    }

    [Fact]
    public void Patch_refusals_with_a_save_prefix_get_plain_words()
    {
        Assert.StartsWith("That vehicle is out in the game", ErrorText.Describe("save_vehicle_active", null), StringComparison.Ordinal);
        Assert.Equal("The engine reported an error (save_something_new).", ErrorText.Describe("save_something_new", null));
    }
}
