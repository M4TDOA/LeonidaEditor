using System.Text.Json.Nodes;
using LeonidaEditor.Core.Engine;
using Xunit;

namespace LeonidaEditor.Core.Tests;

public class EngineStateTests
{
    // Shape taken from the engine's docs/API.md (GET /api/state).
    private const string Sample = """
    {
      "console": {"host": "192.168.1.20", "name": "PS5", "hostId": "AABBCCDDEEFF", "firmware": "14230000", "sameSubnet": true},
      "paired": true,
      "hasSession": true,
      "readyToUpload": false,
      "slots": [{
        "file": "sdimg_SAVEDATASARC0001",
        "subtitle": "Mission name",
        "items": [
          {"inv": 0, "idx": 384, "kind": "bank", "value": 85000, "max": 500000},
          {"inv": 1, "idx": 12, "kind": "cash", "value": 300, "max": 20000},
          {"inv": 1, "idx": 13, "kind": "other", "value": 2}
        ],
        "ammo": [{"inv": 0, "idx": 120, "type": "rifle", "label": "Assault rifle ammo", "value": 280, "full": 300, "max": 300}],
        "modified": false,
        "savedAt": "2026-11-27T14:02:34Z"
      }],
      "job": {"id": 3, "kind": "download", "status": "running", "stage": "need_power", "progress": {"files": 2, "total": 5}, "error": null},
      "version": "1.60.1",
      "garlic": {"signedIn": true, "username": "name", "signin": {"status": "idle"}},
      "xboxCloud": {"supported": true, "identity": {"gamertag": "Player", "xuid": "1"}, "games": [{"id": "2035456122", "name": "Grand Theft Auto VI"}],
                    "connected": true, "batch": "2026-12-13_11-51-02", "pending": 1, "transfer": null, "canRestore": false,
                    "saves": [{"container": "SARC0003,savedgame", "slot": "SARC0003", "title": "Mission", "percent": 41.5, "savedAt": "2026-12-13T16:48:26Z"}]}
    }
    """;

    private static EngineState Parse(string json) => new((JsonObject)JsonNode.Parse(json)!);

    private static JsonObject Node(string json) => (JsonObject)JsonNode.Parse(json)!;

    [Fact]
    public void Reads_the_ps5_side()
    {
        var state = Parse(Sample);
        Assert.Equal("1.60.1", state.Version);
        Assert.Equal("14.23", state.Console!.FirmwareText);
        Assert.True(state.Paired);
        Assert.True(state.GarlicSignedIn);
        Assert.True(state.JobRunning);
        Assert.Equal(0.4, state.Job!.Fraction);
    }

    [Fact]
    public void Reads_money_and_ammo_with_owners()
    {
        var slot = Assert.Single(Parse(Sample).Slots);
        Assert.Equal(3, slot.Money.Count);
        Assert.Equal("Bank", slot.Money[0].Label);
        Assert.Equal("Jason's cash", slot.Money[1].Label);
        Assert.False(slot.Money[2].Editable);
        Assert.Equal("Lucia", slot.Ammo[0].Owner);
        Assert.Equal(300, slot.Ammo[0].Full);
    }

    [Fact]
    public void Reads_the_xbox_side()
    {
        var xbox = Parse(Sample).Xbox!;
        Assert.Equal("Player", xbox.Gamertag);
        Assert.Equal("2035456122", Assert.Single(xbox.Games).Id);
        Assert.Equal("SARC0003", Assert.Single(xbox.Saves).Slot);
    }

    [Fact]
    public void A_minimal_state_does_not_throw()
    {
        var state = Parse("""{"version": "2.0.0"}""");
        Assert.Null(state.Console);
        Assert.Empty(state.Slots);
        Assert.Null(state.Xbox);
        Assert.False(state.JobRunning);
    }

    [Fact]
    public void Unknown_error_codes_fall_back_to_the_detail()
    {
        Assert.Equal("Something specific.", ErrorText.Describe("new_code", "Something specific."));
        Assert.Contains("GarlicSaves", ErrorText.Describe("not_signed_in", null), StringComparison.Ordinal);
    }

    [Fact]
    public void A_second_plate_for_the_same_car_replaces_the_first()
    {
        var applied = SaveEdits.Merge(null, Node("""{"garage":{"plates":[{"key":"a","from":"X","to":"ONE"}]}}"""));
        applied = SaveEdits.Merge(applied, Node("""{"garage":{"plates":[{"key":"b","from":"Y","to":"TWO"}]}}"""));
        applied = SaveEdits.Merge(applied, Node("""{"garage":{"plates":[{"key":"a","from":"X","to":"THREE"}]}}"""));
        var plates = applied["garage"]!["plates"]!.AsArray();
        Assert.Equal(2, plates.Count);
        Assert.Equal("TWO", plates[0]!["to"]!.GetValue<string>());
        Assert.Equal("THREE", plates[1]!["to"]!.GetValue<string>());
    }

    [Fact]
    public void Removed_cars_and_garage_flags_are_kept_together()
    {
        var applied = SaveEdits.Merge(null, Node("""{"garage":{"remove":["a"]}}"""));
        applied = SaveEdits.Merge(applied, Node("""{"garage":{"condition":[{"key":"b","repair":true}],"experimental":true}}"""));
        applied = SaveEdits.Merge(applied, Node("""{"garage":{"remove":["a"]}}"""));
        Assert.Single(applied["garage"]!["remove"]!.AsArray());
        Assert.True(applied["garage"]!["experimental"]!.GetValue<bool>());
        Assert.Single(applied["garage"]!["condition"]!.AsArray());
    }
}
