using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Replay.Hooks;
using InternalsViewer.Query.FullTrace.Locators;
using InternalsViewer.Query.Events.BatchMode.Enums;
using InternalsViewer.Query.FullTrace.Replay;
using InternalsViewer.Query.FullTrace.Locators.Search;
using InternalsViewer.Query.FullTrace.Locators.Values;

namespace InternalsViewer.Query.FullTrace.Tests;

[Trait("Category", "Unit")]
public class ColumnStoreLocatorTests
{
    private const ulong HobtId = 0x0100_0000_02A7_0000;

    private const ulong KeyAddress = 0x21C_0BB4_C180;

    [Fact]
    public void A_Key_Is_Read_From_Its_Three_Words()
    {
        var locator = Key(ColumnStoreObjectType.ColumnSegment, column: 2, objectId: 3);

        Assert.Equal((HobtId, ColumnStoreObjectType.ColumnSegment, 2, 3, 3),
                     (locator.HoBtId, locator.ObjectType, locator.ColumnId, locator.ObjectId, locator.RowGroupId));

        Assert.Equal("Segment (Rowgroup 3, Column 2)", locator.ToString());
        Assert.Equal("rowgroup:3 column:2", locator.SearchText);
    }

    [Theory]
    [InlineData(ColumnStoreObjectType.PrimaryDictionary, 2, 0, "Primary Dictionary (Column 2)", "column:2")]
    [InlineData(ColumnStoreObjectType.SecondaryDictionary, 2, 4, "Secondary Dictionary 4 (Column 2)", "column:2")]
    [InlineData(ColumnStoreObjectType.DeleteBitmap, -1, 1, "Delete Bitmap (Rowgroup 1)", "rowgroup:1")]
    public void Each_Object_Type_Is_Named(ColumnStoreObjectType type, int column, int objectId, string label, string search)
    {
        var locator = Key(type, column, objectId);

        Assert.Equal((label, search), (locator.ToString(), locator.SearchText));
    }

    [Fact]
    public void Only_Segments_And_Delete_Bitmaps_Belong_To_A_Rowgroup()
    {
        Assert.Null(Key(ColumnStoreObjectType.SecondaryDictionary, 2, 4).RowGroupId);
        Assert.Equal(1, Key(ColumnStoreObjectType.DeleteBitmap, -1, 1).RowGroupId);
    }

    [Theory]
    [InlineData("rowgroup:3", 3, null)]
    [InlineData("rg:3 col:2", 3, 2)]
    [InlineData("Column:2", null, 2)]
    public void A_Rowgroup_Or_Column_Search_Is_Read(string text, int? rowGroup, int? column)
    {
        Assert.True(LocatorSearch.TryParse(text, out var search));

        Assert.Equal(LocatorSearch.CreateColumnStoreSearch(rowGroup, column), search);
    }

    [Theory]
    [InlineData("")]
    [InlineData("rowgroup")]
    [InlineData("rowgroup:x")]
    [InlineData("segment:3")]
    [InlineData("1:336")]
    public void Anything_Else_Is_Not_A_Columnstore_Search(string text)
        => Assert.False(LocatorSearch.TryParse(text, out var search) && search.IsColumnStore);

    [Fact]
    public void A_Search_Matches_On_Every_Part_It_Names()
    {
        var segment = Key(ColumnStoreObjectType.ColumnSegment, 2, 3);

        Assert.True(LocatorSearch.CreateColumnStoreSearch(3, null).Matches(segment.Locator));
        Assert.True(LocatorSearch.CreateColumnStoreSearch(3, 2).Matches(segment.Locator));
        Assert.False(LocatorSearch.CreateColumnStoreSearch(3, 1).Matches(segment.Locator));
        Assert.False(LocatorSearch.CreateColumnStoreSearch(3, null).Matches(Key(ColumnStoreObjectType.SecondaryDictionary, 2, 3).Locator));
    }

    [Fact]
    public void A_Node_Counts_Its_Columnstore_Objects()
    {
        var set = new LocatorSet();

        set.Add(Key(ColumnStoreObjectType.ColumnSegment, 2, 3).Locator);
        set.Add(Key(ColumnStoreObjectType.ColumnSegment, 2, 3).Locator);

        Assert.Equal("Segment (Rowgroup 3, Column 2)", set.Label);

        set.Add(Key(ColumnStoreObjectType.PrimaryDictionary, 2, 0).Locator);

        Assert.Equal("2 Columnstore Objects", set.Label);
        Assert.True(set.Contains(LocatorSearch.CreateColumnStoreSearch(3, 2)));
        Assert.False(set.Contains(LocatorSearch.CreateColumnStoreSearch(4, null)));
    }

    [Fact]
    public void A_Key_Is_Only_Kept_When_All_Three_Words_Are_In_The_Trace()
    {
        const ulong complete = 0x21C_0BB4_C180;

        const ulong partial = 0x21C_0BB4_D180;

        var builder = new ReplayCallLog();

        builder.AddChunk(0x1000, 0, Columns(2), 2);

        var (first, second, third) = Words(ColumnStoreObjectType.ColumnSegment, 2, 3);

        var replay = new FakeTraceReplay().Write(complete, first)
                                          .Write(complete + 8, second)
                                          .Write(complete + 16, third)
                                          .Write(partial, first);

        var signature = Fix();

        var reads = new List<LocatorRead>();

        LocatorReadLookup.AddReads(reads, 0x1000, signature, ArgumentLayout.GetLayout(signature));

        var hook = new LocatorHook([.. reads], builder);

        hook.OnEntry(new TraceHookCall { FunctionAddress = 0x1000, CallIndex = 0, Arguments = new[] { 0ul, complete, 0ul, 0ul } }, replay);
        hook.OnEntry(new TraceHookCall { FunctionAddress = 0x1000, CallIndex = 1, Arguments = new[] { 0ul, partial, 0ul, 0ul } }, replay);

        var calls = builder.Build().GetCallList(0x1000, 0)!;

        Assert.Equal("Segment (Rowgroup 3, Column 2)", calls[0].GetLocator(1)?.ToString());
        Assert.Empty(calls[1].Locators);
    }

    private static FullTrace.Symbols.Signatures.FunctionSignature Fix()
        => FunctionSignatureHelper.Parse(
            "ColumnStoreObjectRef::Fix(ColumnStoreObjectKey const &,bool,HoBtAccess *,XDES *,DeserializeFromDiskConstructor *)",
            "?Fix@ColumnStoreObjectRef@@QEAAPEAVColumnStoreObject@@AEBVColumnStoreObjectKey@@_NPEAVHoBtAccess@@PEAVXDES@@"
            + "PEAUDeserializeFromDiskConstructor@@@Z")!;

    private static ColumnStoreObjectLocator Key(ColumnStoreObjectType type, int column, int objectId)
    {
        var (first, second, third) = Words(type, column, objectId);

        var memory = new FakeTraceReplay().Write(KeyAddress, first).Write(KeyAddress + 8, second).Write(KeyAddress + 16, third);

        return new ColumnStoreObjectLocator(ColumnStoreObjectLocator.Read(memory, 1, KeyAddress)!.Value);
    }

    private static (ulong First, ulong Second, ulong Third) Words(ColumnStoreObjectType type, int column, int objectId)
    {
        const ulong databaseId = 5;

        var shifted = HobtId >> 16;

        return (databaseId | ((ulong)(uint)shifted << 32),
                (ushort)(shifted >> 32) | ((ulong)(uint)column << 32),
                (uint)objectId | ((ulong)(uint)type << 32));
    }

    private static ulong[] Columns(int calls) => new ulong[calls * TraceCallColumnSet.ValueCount];
}
