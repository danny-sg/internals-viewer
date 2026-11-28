using InternalsViewer.Query.FullTrace.Recording;

namespace InternalsViewer.Query.FullTrace.Tests.Recording;

public class TimeTravelRecordingArgumentsTests
{
    [Fact]
    public void BuildArguments_Passes_The_App_Process_Id_So_The_Helper_Can_Watch_It()
    {
        var arguments = TimeTravelRecording.BuildArguments("ttd", "trace", 4321, "abc", 9876);

        Assert.Contains("--parent 9876", arguments);
    }

    [Fact]
    public void BuildArguments_Keeps_The_Existing_Arguments()
    {
        var arguments = TimeTravelRecording.BuildArguments("ttd", "trace", 4321, "abc", 9876);

        Assert.Equal("--ttd \"ttd\" --out \"trace\" --pid 4321 --id abc --module sqlmin.dll --module sqllang.dll --parent 9876",
                     arguments);
    }
}
