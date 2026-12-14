using LeonidaEditor.Core;
using Xunit;

namespace LeonidaEditor.Core.Tests;

public class AppSettingsTests
{
    [Fact]
    public void Settings_round_trip_and_keep_unknown_keys()
    {
        var path = Path.Combine(Path.GetTempPath(), "le-settings-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            File.WriteAllText(path, """{"theme":"Dark","future":42}""");
            var s = AppSettings.Load(path);
            Assert.Equal("Dark", s.Theme);
            Assert.False(s.Experimental);
            s.Experimental = true;
            s.Theme = "Weird";
            s.Save();
            var again = AppSettings.Load(path);
            Assert.True(again.Experimental);
            Assert.Equal("System", again.Theme);
            Assert.Contains("\"future\":42", File.ReadAllText(path), StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_broken_file_gives_defaults()
    {
        var path = Path.Combine(Path.GetTempPath(), "le-settings-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            File.WriteAllText(path, "{not json");
            var s = AppSettings.Load(path);
            Assert.Equal("System", s.Theme);
            Assert.False(s.Experimental);
            Assert.False(AppSettings.Load(path + ".missing").Experimental);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
