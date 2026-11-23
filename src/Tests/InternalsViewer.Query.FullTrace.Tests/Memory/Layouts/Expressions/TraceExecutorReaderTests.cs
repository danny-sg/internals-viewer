using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Graph;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Expressions;
using static InternalsViewer.Query.FullTrace.Tests.Memory.History.MemoryHistoryStoreHelper;

namespace InternalsViewer.Query.FullTrace.Tests.Memory.Layouts.Expressions;

[Trait("Category", "Unit")]
public class TraceExecutorReaderTests
{
    private const ulong Iterator = 0x1F4_0000_1000;

    private const ulong Executor = 0x1F4_0000_2000;

    private const ulong Program = 0x1F4_0000_3000;

    private const ulong Instructions = 0x1F4_0000_4000;

    private const ulong Operands = 0x1F4_0000_5000;

    private const ulong Array = 0x1F4_0000_6000;

    private const ulong Runtime = 0x1F4_0000_7000;

    private const ulong Load = 0x7FF8_0000_1000;

    private const ulong Arithmetic = 0x7FF8_0000_2000;

    private const ulong Operand = 0x1F4_0000_8000;

    private const string IteratorClass = "CQScanStreamAggregateNew";

    [Fact]
    public void An_Executor_Is_Named_By_The_Field_That_Points_At_It()
        => Assert.Equal("Aggregate Executor", Read(0x68, isArray: false).Field);

    [Fact]
    public void An_Executor_In_An_Array_Is_Named_By_The_Array_Field_And_Its_Position()
        => Assert.Equal("Compare Executors 2", Read(0xA8, isArray: true).Field);

    [Fact]
    public void A_Holder_That_Stores_The_Executor_After_Its_Last_Write_Still_Names_It()
        => Assert.Equal("Aggregate Executor", Read(0x68, isArray: false, holderSequence: 5).Field);

    [Fact]
    public void A_Field_The_Vtable_Class_Does_Not_Declare_Is_Named_From_The_Calling_Class()
        => Assert.Equal("Aggregate Executor", Read(0x68, isArray: false, vtableClass: "CQScanUnknown").Field);

    [Fact]
    public void The_Runtime_That_Builds_An_Executor_Is_Not_Its_Holder()
    {
        var executor = Read(0x68, isArray: false);

        Assert.Equal((Iterator, 1), (executor.Holder?.Instance, executor.Path.Count));
    }

    [Fact]
    public void Instructions_Are_Read_To_The_End_Of_Their_Array_With_The_Operands_They_Load()
    {
        var executor = Read(0x68, isArray: false);

        Assert.Equal([(Load, -1, 1, (ulong?)Operand), (Arithmetic, 1, 0, null)],
                     executor.Instructions.Select(i => (i.Handler, i.Count, i.Operand, i.OperandValue)));
    }

    private static TraceExecutor Read(int offset, bool isArray, ulong holderSequence = 2, string vtableClass = IteratorClass)
    {
        var pointer = isArray ? Array : Executor;

        var store = Build([Block(Iterator, 0x100),
                           Block(Executor, 0x88),
                           Block(Program, 0x80),
                           Block(Instructions, 0x60),
                           Block(Operands, 0x10),
                           Block(Array, 0x10)],
                          [(holderSequence, Iterator + (ulong)offset, BitConverter.GetBytes(pointer)),
                           (2, Array + 8, BitConverter.GetBytes(Executor)),
                           (2, Program + 0x18, BitConverter.GetBytes(Instructions)),
                           (2, Program + 0x28, BitConverter.GetBytes(Operands)),
                           (2, Program + 0x30, BitConverter.GetBytes(2)),
                           (2, Operands + 8, BitConverter.GetBytes(Operand)),
                           (2, Instructions, GetInstruction(Load, -1, 1)),
                           (2, Instructions + 0x20, GetInstruction(Arithmetic, 1, 0)),
                           (3, Executor + 0x10, BitConverter.GetBytes(Program))])
            .WithLayout(EngineLayout.Latest);

        var executor = GetBlock(store, Executor);

        return Assert.Single(TraceExecutorReader.Read(store,
                                                      b => b == executor,
                                                      _ => [new MemoryHistoryCallObject(IteratorClass, Iterator),
                                                            new MemoryHistoryCallObject("CEsRuntime", Runtime)],
                                                      b => b == GetBlock(store, Iterator) ? vtableClass : null,
                                                      a => a == Load ? "GetData" : "RsltArithArgArg"));
    }

    private static byte[] GetInstruction(ulong handler, int count, int operand)
        => [.. BitConverter.GetBytes(handler), .. BitConverter.GetBytes(count), .. BitConverter.GetBytes(operand)];
}
