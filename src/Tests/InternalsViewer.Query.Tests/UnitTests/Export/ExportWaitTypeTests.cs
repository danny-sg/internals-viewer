using System.Text.Json;
using InternalsViewer.Query.Events.Latches;
using InternalsViewer.Query.Events.Waits;
using InternalsViewer.Query.Export;

namespace InternalsViewer.Query.Tests.UnitTests.Export;

/// <summary>
/// Wait and latch names in an export
/// </summary>
/// <remarks>
/// The export keeps the name the server gave, so a wait the WaitType enum does not know survives a round trip. An export from before
/// the name was kept holds only the enum value and still reads.
/// </remarks>
[Trait("Category", "Unit")]
public class ExportWaitTypeTests
{
    [Fact]
    public void Wait_Type_The_Enum_Does_Not_Know_Round_Trips_With_Its_Name()
    {
        var wait = new WaitEvent { Name = "wait_info", WaitTypeName = "HASH_TABLE_BUILD_AGG", WaitType = WaitType.UNKNOWN };

        var json = JsonSerializer.Serialize(wait, ExportPackage.Plain);

        var read = JsonSerializer.Deserialize<WaitEvent>(json, ExportPackage.Plain)!;

        Assert.Equal("HASH_TABLE_BUILD_AGG", read.WaitTypeName);
        Assert.Equal(WaitType.UNKNOWN, read.WaitType);
    }

    [Fact]
    public void Export_Written_Before_The_Name_Was_Kept_Still_Reads()
    {
        var read = JsonSerializer.Deserialize<WaitEvent>("""{"Name":"wait_info","WaitType":"LCK_M_X","DurationUs":5}""",
                                                         ExportPackage.Plain)!;

        Assert.Equal(WaitType.LCK_M_X, read.WaitType);
        Assert.Equal("LCK_M_X", read.WaitTypeName);
    }

    [Fact]
    public void Latch_Class_Round_Trips_With_Its_Name()
    {
        var latch = new LatchEvent { Name = "latch_acquired", LatchClassName = "SOME_NEW_CLASS", LatchClass = LatchClass.UNKNOWN };

        var json = JsonSerializer.Serialize(latch, ExportPackage.Plain);

        var read = JsonSerializer.Deserialize<LatchEvent>(json, ExportPackage.Plain)!;

        Assert.Equal("SOME_NEW_CLASS", read.LatchClassName);
        Assert.Equal(LatchClass.UNKNOWN, read.LatchClass);
    }
}
