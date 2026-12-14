using System.Text.Json.Nodes;
using LeonidaEditor.Core.Engine;
using Xunit;

namespace LeonidaEditor.Core.Tests;

public class SendBackTests
{
    private static EngineState State(string json) => new((JsonObject)JsonNode.Parse(json)!);
    private static readonly JsonNode KeysOk = JsonNode.Parse("""{"ready":true}""")!;

    [Fact]
    public void Delete_is_only_allowed_once_packed_backed_up_and_keys_ready()
    {
        Assert.Equal(SendGate.NothingToSend, SendBack.Evaluate(State("""{"readyToUpload":false}"""), KeysOk));
        Assert.Equal(SendGate.NeedsPacking, SendBack.Evaluate(State("""{"readyToUpload":true}"""), KeysOk));
        Assert.Equal(SendGate.NeedsPacking, SendBack.Evaluate(State("""{"readyToUpload":true,"sendPrep":{"pending":1},"backupReady":true}"""), KeysOk));
        Assert.Equal(SendGate.CheckingBackup, SendBack.Evaluate(State("""{"readyToUpload":true,"sendPrep":{"pending":0}}"""), KeysOk));
        Assert.Equal(SendGate.KeysBusy, SendBack.Evaluate(State("""{"readyToUpload":true,"sendPrep":{"pending":0},"backupReady":true}"""), null));
        Assert.Equal(SendGate.KeysBusy, SendBack.Evaluate(State("""{"readyToUpload":true,"sendPrep":{"pending":0},"backupReady":true}"""),
            JsonNode.Parse("""{"ready":false,"why":"limited","seconds":130}""")));
        Assert.Equal(SendGate.Ready, SendBack.Evaluate(State("""{"readyToUpload":true,"sendPrep":{"pending":0},"backupReady":true}"""), KeysOk));
    }

    [Fact]
    public void Packing_and_failed_packing_are_told_apart()
    {
        Assert.Equal(SendGate.Packing, SendBack.Evaluate(State("""{"readyToUpload":true,"job":{"kind":"send-prep","status":"running"}}"""), KeysOk));
        Assert.Equal(SendGate.PackFailed, SendBack.Evaluate(State(
            """{"readyToUpload":true,"sendPrep":{"pending":1},"job":{"kind":"send-prep","status":"error","error":{"code":"garlic_unavailable"}}}"""), KeysOk));
        Assert.Equal(SendGate.NeedsPacking, SendBack.Evaluate(State(
            """{"readyToUpload":true,"sendPrep":{"pending":1},"job":{"kind":"send-prep","status":"error","error":{"code":"cancelled"}}}"""), KeysOk));
    }

    [Fact]
    public void Busy_keys_say_when_to_try_again()
    {
        Assert.Contains("about 3 min", SendBack.KeysText(JsonNode.Parse("""{"ready":false,"why":"limited","seconds":130}""")), StringComparison.Ordinal);
        Assert.Contains("can't be reached", SendBack.KeysText(JsonNode.Parse("""{"ready":false,"why":"unreachable"}""")), StringComparison.Ordinal);
    }
}
