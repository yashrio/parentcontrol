using System.Text.Json;
using parentcontrol.Models;
using Xunit;

namespace parentcontrol.Tests;

public class UsageModelTests
{
    [Fact]
    public void Legacy_Second_Field_Loads_Into_Millisecond_Field()
    {
        var json = """
            {"ForegroundSeconds":12,"BackgroundSeconds":34}
            """;

        var item = JsonSerializer.Deserialize<AppUsageItem>(json);

        Assert.NotNull(item);
        Assert.Equal(12_000, item.ForegroundMilliseconds);
        Assert.Equal(34_000, item.BackgroundMilliseconds);
    }

    [Fact]
    public void Millisecond_Field_Wins_Over_Compatible_Second_Field()
    {
        var item = new AppUsageItem
        {
            ForegroundSeconds = 13,
            ForegroundMilliseconds = 12_500
        };

        var json = JsonSerializer.Serialize(item);
        var restored = JsonSerializer.Deserialize<AppUsageItem>(json);

        Assert.NotNull(restored);
        Assert.Equal(12_500, restored.ForegroundMilliseconds);
        Assert.Equal(13, restored.ForegroundSeconds);
    }

    [Fact]
    public void App_Total_Usage_Excludes_Background_Runtime()
    {
        var item = new AppUsageItem
        {
            ForegroundMilliseconds = 12_500,
            BackgroundMilliseconds = 100_000
        };

        Assert.Equal(13, item.TotalSeconds);
        Assert.Equal(113, item.RunningSeconds);
    }

    [Fact]
    public void Daily_Second_Field_Loads_Into_Millisecond_Field()
    {
        var json = """{"TotalSeconds":652}""";

        var record = JsonSerializer.Deserialize<DailyUsageRecord>(json);

        Assert.NotNull(record);
        Assert.Equal(652_000, record.TotalMilliseconds);
    }
}
