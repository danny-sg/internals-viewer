using InternalsViewer.Internals.Engine.Pages;
using InternalsViewer.Query.Extensions;
using InternalsViewer.Query.Interfaces;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using StructureTable
    = System.Collections.Generic.IReadOnlyDictionary<string, InternalsViewer.Query.FullTrace.Memory.Layouts.MemoryStructure>;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts;

public sealed class EngineLayout(string name, Version minimumVersion, Version maximumVersion, StructureTable structures)
{
    private const char TemplateStart = '<';

    private const char FieldPathSeparator = '.';

    public static EngineLayout Latest => All[^1];

    public string Name { get; } = name;

    public Version MinimumVersion { get; } = minimumVersion;

    public Version MaximumVersion { get; } = maximumVersion;

    public BaseIteratorLayout Iterator { get; } = new(Get(structures, "CQScanNew"));

    public BatchIteratorLayout BatchIterator { get; } = new(Get(structures, "CBpQScan"));

    public BatchPlanObjectLayout BatchPlanObject { get; } = new(Get(structures, "CBpXte"));

    public RowsetIteratorLayout RowsetIterator { get; } = new(Get(structures, "CQScanRowsetNew"), Get(structures, "CPrefetchMgr"));

    public StreamAggregateIteratorLayout StreamAggregateIterator { get; } =
        new(Get(structures, "CQScanStreamAggregateNew"), Get(structures, "VariableTable"));

    public HashIteratorLayout HashIterator { get; } = new(Get(structures, "CQScanHash"), Get(structures, "HashValue"));

    public BatchAdapterLayout BatchAdapter { get; } = new(Get(structures, "CQScanBatchHelper"), Get(structures, "BatchOutputValue"));

    public PlanObjectLayout PlanObject { get; } = new(Get(structures, "CXte"), Get(structures, "CXteStreamAggregate"));

    public OutputListLayout OutputList { get; } = new(Get(structures, "CBndOutputs"), Get(structures, "OutputColumn"));

    public RowBindingsLayout RowBindings { get; } = new(Get(structures, "AccBindings"));

    public ColumnBindingLayout ColumnBinding { get; } = new(Get(structures, "ColumnBinding"), Get(structures, "ColumnBindingInfrequent"));

    public ColumnReferenceLayout ColumnReference { get; } = new(Get(structures, "CValRefComp"),
                                                                Get(structures, "CValRefSS"),
                                                                Get(structures, "CTypeInfo"),
                                                                Get(structures, "CColumnInfo"),
                                                                Get(structures, "CValRefJoin"),
                                                                Get(structures, "CValRefOrdinal"),
                                                                Get(structures, "CValRefCalculated"),
                                                                Get(structures, "CValRefBatchRedirect"));

    public TypeInfoLayout TypeInfo { get; } = new(Get(structures, "CTypeInfo"));

    public ExpressionLayout Expression { get; } = new(Get(structures, "Expression"),
                                                      Get(structures, "Operand"),
                                                      Get(structures, "CEsComp"));

    public CodeInstructionLayout CodeInstruction { get; } = new(Get(structures, "CXCodeInst"));

    public ExecutionContextLayout ExecutionContext { get; } = new(Get(structures, "CExecContext"));

    public QueryContextLayout QueryContext { get; } = new(Get(structures, "CQueryExecContext"));

    public QueryScanLayout QueryScan { get; } = new(Get(structures, "CQueryScan"));

    public QueryScanContextLayout QueryScanContext { get; } = new(Get(structures, "CQECtxt"));

    public StatementLayout Statement { get; } = new(Get(structures, "CXStmtQuery"));

    public RowContextLayout RowContext { get; } = new(Get(structures, "RowContext"));

    public HashValueLayout HashValue { get; } = new(Get(structures, "CValHash"));

    public StorageValueLayout StorageValue { get; } = new(Get(structures, "CValSSTable"));

    public SwitchValueLayout SwitchValue { get; } = new(Get(structures, "CValHashSwitch"));

    public CachedSwitchLayout CachedSwitch { get; } = new(Get(structures, "CValHashCachedSwitch"));

    public ExpressionValueLayout ExpressionValue { get; } = new(Get(structures, "CValExpr"));

    public ExecutorLayout Executor { get; } = new(Get(structures, "CEsExec"),
                                                  Get(structures, "ExecutorValue"));

    public ExecValueLayout ExecValue { get; } = new(Get(structures, "CValExec"));

    public OptimizerExpressionLayout OptimizerExpression { get; } = new(Get(structures, "COptExpr"));

    public OptimizerGroupLayout OptimizerGroup { get; } = new(Get(structures, "CGroup"));

    public GroupExpressionLayout GroupExpression { get; } = new(Get(structures, "CGroupExpr"), Get(structures, "GroupChild"));

    public RowsetLayout Rowset { get; } = new(Get(structures, "RowsetNewSS"));

    public RowLayout Row { get; } = new(Get(structures, "BTreeRow"));

    public HeapRowLayout HeapRow { get; } = new(Get(structures, "HeapRowObject"), Get(structures, "HeapFragment"));

    public RowBufferLayout RowBuffer { get; } = new(Get(structures, "CXVariant"));

    public SortRowsetLayout SortRowset { get; } = new(Get(structures, "RowsetSorted"));

    public TopNRowsetLayout TopNRowset { get; } = new(Get(structures, "RowsetTopN"), Get(structures, "TOPNDES"));

    public SortDescriptorLayout SortDescriptor { get; } = new(Get(structures, "SORTDES"));

    public SortEntryLayout SortEntry { get; } = new(Get(structures, "SortEntry"));

    public HashGroupLayout HashGroup { get; } = new(Get(structures, "CHashWorkfilePartitionGroup"));

    public HashPartitionLayout HashPartition { get; } = new(Get(structures, "CHashWorkfilePartitionInstance"));

    public HashItemLayout HashItem { get; } = new(Get(structures, "HashItem"));

    public BufferLayout Buffer { get; } = new(Get(structures, "BUF"));

    public LockResourceLayout? LockResource { get; } = structures.TryGetValue("LockRes", out var lockResource) ? new(lockResource) : null;

    public TransactionLockLayout? TransactionLock { get; } = structures.TryGetValue("LockRequest", out var lockRequest)
        ? new(lockRequest, Get(structures, "XactLockInfo"), Get(structures, "LockOwner"), Get(structures, "Lock"))
        : null;

    public BatchLayout Batch { get; } = new(Get(structures, "CBpBatch"), Get(structures, "BatchVector"));

    public DeepDataPageLayout DeepDataPage { get; } = new(Get(structures, "DeepDataPage"));

    public PageLocationLayout PageLocation { get; } = new(Get(structures, "AllocationPageId"), Get(structures, "PageHandle"));

    public ColumnStoreObjectKeyLayout ColumnStoreObjectKey { get; } = new(Get(structures, "ColumnStoreObjectKey"));

    public OleDbBindingLayout OleDbBinding { get; } = new(Get(structures, "tagDBBINDING"));

    internal static IReadOnlyList<EngineLayout> All => AllLazy.Value;

    private static Lazy<IReadOnlyList<EngineLayout>> AllLazy { get; } = new(EngineLayoutReader.ReadAll);

    private Dictionary<string, MemoryStructure> Structures { get; set; } = new(structures);

    public static EngineLayout Get(Version? version)
    {
        if (version is null)
        {
            return Latest;
        }

        var normalised = new Version(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0));

        return All.FirstOrDefault(l => l.MinimumVersion <= normalised && normalised <= l.MaximumVersion)
               ?? All.LastOrDefault(l => l.MinimumVersion <= normalised)
               ?? All[0];
    }

    public MemoryStructure GetStructure(string type) => Get(Structures, type);

    public int GetKnownSize(string type)
        => Structures.TryGetValue(type, out var structure) && structure.Size > 0
            ? structure.Size
            : GetFields(type).Select(f => f.Offset + f.Length).DefaultIfEmpty(0).Max();

    public bool IsClass(string? className, string baseClass)
    {
        for (var structure = GetFirstStructure(className); structure is not null; structure = GetBaseStructure(structure))
        {
            if (structure.Name == baseClass)
            {
                return true;
            }
        }

        return false;
    }

    public bool HasUserFields(string? className)
    {
        for (var structure = GetFirstStructure(className); structure is not null; structure = GetBaseStructure(structure))
        {
            if (structure.HasUserFields)
            {
                return true;
            }
        }

        return false;
    }

    public bool HasFields(string? className)
    {
        for (var structure = GetFirstStructure(className); structure is not null; structure = GetBaseStructure(structure))
        {
            if (structure.Fields.Count > 0)
            {
                return true;
            }
        }

        return false;
    }

    public List<string> GetClassNames(string? className)
    {
        var names = new List<string>();

        for (var structure = GetFirstStructure(className); structure is not null; structure = GetBaseStructure(structure))
        {
            names.Add(structure.Name);
        }

        return names;
    }

    public List<string> GetStructureNames() => [.. Structures.Keys.Order(StringComparer.Ordinal)];

    public string? ResolveClass(string? label, string? vtableClass)
    {
        string? resolved = null;

        for (var structure = GetFirstStructure(vtableClass); structure is not null; structure = GetBaseStructure(structure))
        {
            if (structure.Name == label)
            {
                return resolved ?? label;
            }

            if (resolved is null && structure.Fields.Count > 0)
            {
                resolved = structure.Name;
            }
        }

        return label;
    }

    public string? GetFieldPath(string? className, int offset)
    {
        foreach (var field in GetFields(className))
        {
            if (offset == field.Offset)
            {
                return field.Name;
            }

            if (field.Structure is { } embedded
                && offset > field.Offset
                && offset < field.Offset + field.Length
                && GetFieldPath(embedded, offset - field.Offset) is { } inner)
            {
                return $"{field.Name}.{inner}";
            }
        }

        return null;
    }

    /// <summary>
    /// Finds a field of className by its path through embedded objects, such as Prefetch Manager.Prefetch Buffer, with its
    /// offset measured from the start of className.
    /// </summary>
    public MemoryField? FindPath(string? className, string path)
    {
        MemoryField? found = null;

        var offset = 0;

        foreach (var name in path.Split(FieldPathSeparator))
        {
            if (found is not null)
            {
                if (found.Structure is not { } embedded)
                {
                    return null;
                }

                className = embedded;
            }

            found = GetFields(className).Find(f => f.Name == name);

            if (found is null)
            {
                return null;
            }

            offset += found.Offset;
        }

        return found! with { Offset = offset };
    }

    public MemoryFieldLocation? FindField(string? className, int offset)
    {
        foreach (var field in GetFields(className))
        {
            if (offset < field.Offset || offset >= field.Offset + Math.Max(field.Length, 1))
            {
                continue;
            }

            if (field.Structure is { } embedded && FindField(embedded, offset - field.Offset) is { } inner)
            {
                return inner with { Path = $"{field.Name}.{inner.Path}", Offset = field.Offset + inner.Offset };
            }

            return new MemoryFieldLocation(field.Name, field.Offset, field);
        }

        return null;
    }

    public bool IsPresent(string className, MemoryField field, IMemoryReader memory, ulong address)
        => field.Condition is not { } condition
           || GetFields(className).Find(f => f.Name == condition) is not { } found
           || IsNonZero(memory, address + (ulong)found.Offset, found.Length);

    public List<MemoryField> GetFields(string? className)
    {
        var fields = new Dictionary<int, MemoryField>();

        foreach (var structure in GetClassChain(className).Reverse())
        {
            foreach (var field in structure.Fields)
            {
                fields[field.Offset] = field;
            }
        }

        return [.. fields.Values.OrderBy(f => f.Offset)];
    }

    private static bool IsNonZero(IMemoryReader memory, ulong address, int length) => length switch
    {
        sizeof(byte) => memory.TryRead(address, out byte value) && value != 0,
        sizeof(ushort) => memory.TryRead(address, out ushort value) && value != 0,
        sizeof(uint) => memory.TryRead(address, out uint value) && value != 0,
        _ => memory.TryRead(address, out ulong value) && value != 0
    };

    internal static EngineLayout Find(MemoryHistoryStore store, IReadOnlyList<IteratorPlanNode> planNodes)
    {
        var planObjects = new Dictionary<ulong, ulong>();

        foreach (var planNode in planNodes)
        {
            if (planNode is { IsBatchHelper: false, BatchPlanObject: 0 })
            {
                planObjects.TryAdd(planNode.Iterator, planNode.PlanObject);
            }
        }

        var counts = new int[All.Count];

        for (var block = 0; block < store.Blocks.Count; block++)
        {
            var address = store.Blocks[block].Address;

            if (!planObjects.TryGetValue(address, out var planObject) || store.GetWrites(block) is not { Count: > 0 } writes)
            {
                continue;
            }

            var memory = new MemoryHistoryReader(store, writes[^1].Position);

            for (var index = 0; index < All.Count; index++)
            {
                if (memory.TryRead(address + (ulong)All[index].Iterator.PlanObjectField.Offset, out ulong value) && value == planObject)
                {
                    counts[index]++;
                }
            }
        }

        var best = All.Count - 1;

        for (var index = All.Count - 1; index >= 0; index--)
        {
            if (counts[index] > counts[best])
            {
                best = index;
            }
        }

        return All[best];
    }

    private static MemoryStructure Get(StructureTable structures, string type)
        => structures.TryGetValue(type, out var structure)
            ? structure
            : throw new InvalidDataException($"The engine layout has no {type} structure");

    private static MemoryField GetEmbedded(MemoryField container, MemoryField field)
        => field with { Offset = container.Offset + field.Offset };

    internal void SetUserField(string type, MemoryField field, int count)
    {
        if (!Structures.TryGetValue(type, out var structure))
        {
            structure = new MemoryStructure(type);

            Structures = new Dictionary<string, MemoryStructure>(Structures) { [type] = structure };
        }

        structure.SetUserField(field, count);
    }

    private IEnumerable<MemoryStructure> GetClassChain(string? className)
    {
        for (var structure = GetFirstStructure(className); structure is not null; structure = GetBaseStructure(structure))
        {
            yield return structure;
        }
    }

    private MemoryStructure? GetFirstStructure(string? className)
    {
        if (className is null)
        {
            return null;
        }

        if (Structures.TryGetValue(className, out var structure))
        {
            return structure;
        }

        return className.IndexOf(TemplateStart) is > 0 and var start
               && Structures.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(className.AsSpan(0, start), out structure)
            ? structure
            : null;
    }

    private MemoryStructure? GetBaseStructure(MemoryStructure structure)
        => structure.Base is { } name && Structures.TryGetValue(name, out var next) ? next : null;

    public sealed class BaseIteratorLayout(MemoryStructure structure)
    {
        public MemoryField InputsField { get; } = structure.Get("Inputs");

        public MemoryField PlanObjectField { get; } = structure.Get("Plan Object");

        public MemoryField ExecutionContextField { get; } = structure.Get("Execution Context");

        public uint EndOfRowsStatus { get; } = (uint)structure.GetValue("End Of Rows Status");

        public uint FakeRowStatus { get; } = (uint)structure.GetValue("Fake Row Status");
    }

    public sealed class BatchIteratorLayout(MemoryStructure structure)
    {
        public MemoryField PlanObjectField { get; } = structure.Get("Plan Object");
    }

    public sealed class BatchPlanObjectLayout(MemoryStructure structure)
    {
        public MemoryField PlanObjectField { get; } = structure.Get("Plan Object");
    }

    /// <summary>
    /// The rowset scan iterator, CQScanRowsetNew. Its prefetch manager, CPrefetchMgr, is embedded in it and holds the
    /// prefetch buffer and the accessor's row bindings. RowBufferField and RowBindingsField are measured from the
    /// iterator, through the embedded manager. ManagerBufferField and ManagerBindingsField are measured from the manager.
    /// </summary>
    public sealed class RowsetIteratorLayout(MemoryStructure structure, MemoryStructure manager)
    {
        public string ClassName { get; } = structure.Name;

        public string ManagerClassName { get; } = manager.Name;

        public MemoryField RowsetField { get; } = structure.Get("Rowset");

        public MemoryField ManagerField { get; } = structure.Get("Prefetch Manager");

        public MemoryField ManagerBufferField { get; } = manager.Get("Prefetch Buffer");

        public MemoryField ManagerBindingsField { get; } = manager.Get("Row Bindings");

        public MemoryField RowBufferField { get; } = GetEmbedded(structure.Get("Prefetch Manager"), manager.Get("Prefetch Buffer"));

        public MemoryField RowBindingsField { get; } = GetEmbedded(structure.Get("Prefetch Manager"), manager.Get("Row Bindings"));
    }

    public sealed class StreamAggregateIteratorLayout(MemoryStructure structure, MemoryStructure variables)
    {
        public const int GroupRowSlot = 1;

        public MemoryField CountField { get; } = structure.Get("Count");

        public MemoryField VariableTableField { get; } = structure.Get("Variable Table");

        public MemoryField VariablesField { get; } = variables.Get("Variables");
    }

    public sealed class HashIteratorLayout(MemoryStructure structure, MemoryStructure values)
    {
        public MemoryField BuildOutputValuesField { get; } = structure.Get("Build Output Values");

        public MemoryField ProbeOutputValuesField { get; } = structure.Get("Probe Output Values");

        public MemoryField BuildInputValuesField { get; } = structure.Get("Build Input Values");

        public MemoryField ProbeInputValuesField { get; } = structure.Get("Probe Input Values");

        public MemoryField ValueField { get; } = values.Get("Value");

        public IReadOnlyList<MemoryField> GroupFields { get; } =
        [
            structure.Get("Build Partition Group"),
            structure.Get("Build Worktable Group"),
            structure.Get("Build Rebuild Group"),
            structure.Get("Probe Partition Group"),
            structure.Get("Probe Worktable Group"),
            structure.Get("Probe Rebuild Group")
        ];

        public MemoryField PartitionMaskField { get; } = structure.Get("Partition Mask");

        public MemoryField PartitionShiftField { get; } = structure.Get("Partition Shift");

        public MemoryField WorkfileResourceManagerField { get; } = structure.Get("Workfile Resource Manager");

        public MemoryField WorkfileManagerField { get; } = structure.Get("Workfile Manager");

        public MemoryField CurrentGroupField { get; } = structure.Get("Current Partition Group");

        public IReadOnlyList<MemoryField> ValueArrayFields
            => field ??= [BuildOutputValuesField, ProbeOutputValuesField, BuildInputValuesField, ProbeInputValuesField];

        public IReadOnlyList<MemoryField> TableFields
            => field ??=
            [
                .. GroupFields,
                PartitionMaskField,
                PartitionShiftField,
                WorkfileResourceManagerField,
                WorkfileManagerField,
                CurrentGroupField
            ];
    }

    public sealed class BatchAdapterLayout(MemoryStructure structure, MemoryStructure values)
    {
        public MemoryField OutputValuesField { get; } = structure.Get("Output Values");

        public MemoryField OutputValueField { get; } = values.Get("Output Value");

        public MemoryField ChildField { get; } = structure.Get("Child");

        public MemoryField RowBufferField { get; } = structure.Get("Row Buffer");
    }

    public sealed class PlanObjectLayout(MemoryStructure structure, MemoryStructure streamAggregate)
    {
        public MemoryField NodeIdField { get; } = structure.Get("Node Id");

        public MemoryField QueryField { get; } = structure.Get("Query");

        public MemoryField OutputColumnsField { get; } = structure.Get("Output Columns");

        public MemoryField GroupCountField { get; } = streamAggregate.Get("Group Count");

        public MemoryField AggregateCountField { get; } = streamAggregate.Get("Aggregate Count");

        public MemoryField CountColumnCountField { get; } = streamAggregate.Get("Count Column Count");

        public MemoryField GroupColumnsField { get; } = streamAggregate.Get("Group Columns");

        public MemoryField AggregateColumnsField { get; } = streamAggregate.Get("Aggregate Columns");

        public MemoryField CountColumnsField { get; } = streamAggregate.Get("Count Columns");
    }

    public sealed class OutputListLayout(MemoryStructure structure, MemoryStructure columns)
    {
        public MemoryField CountField { get; } = structure.Get("Count");

        public MemoryField ColumnsField { get; } = structure.Get("Columns");

        public MemoryField ColumnField { get; } = columns.Get("Column");
    }

    public sealed class RowBindingsLayout(MemoryStructure structure)
    {
        public MemoryField ColumnCountField { get; } = structure.Get("Column Count");

        public MemoryField ColumnBindingsField { get; } = structure.Get("Column Bindings");
    }

    public sealed class ColumnBindingLayout(MemoryStructure structure, MemoryStructure infrequent)
    {
        public int Size { get; } = structure.Size;

        public MemoryField RecordOffsetField { get; } = structure.Get("Record Offset");

        public MemoryField OrdinalField { get; } = structure.Get("Ordinal");

        public MemoryField ColumnAttributesField { get; } = structure.Get("Column Attributes");

        public MemoryField ValueOffsetField { get; } = structure.Get("Value Offset");

        public MemoryField StatusOffsetField { get; } = structure.Get("Status Offset");

        public MemoryField MaximumLengthField { get; } = structure.Get("Maximum Length");

        public MemoryField TypeField { get; } = structure.Get("Type");

        public MemoryField FlagsField { get; } = structure.Get("Flags");

        public MemoryField? PrecisionField { get; } = structure.Find("Precision");

        public MemoryField? ScaleField { get; } = structure.Find("Scale");

        public MemoryField InfrequentDataField { get; } = structure.Get("Infrequent Data");

        public MemoryField LengthOffsetField { get; } = infrequent.Get("Length Offset");
    }

    public sealed class ColumnReferenceLayout(MemoryStructure structure,
                                              MemoryStructure storage,
                                              MemoryStructure typeInfo,
                                              MemoryStructure columnInfo,
                                              MemoryStructure join,
                                              MemoryStructure ordinal,
                                              MemoryStructure calculated,
                                              MemoryStructure redirect)
    {
        public ulong InterfaceOffset { get; } = (ulong)structure.Get("Interface").Offset;

        public MemoryField TypeField { get; } = structure.Get("Type");

        public MemoryField TypeDetailsField { get; } = structure.Get("Type Details");

        public MemoryField ProducerField { get; } = structure.Get("Producer");

        public MemoryField StorageProducerField { get; } = storage.Get("Producer");

        public MemoryField StorageTypeField { get; } = GetEmbedded(storage.Get("Column Info"), typeInfo.Get("Type"));

        public MemoryField StorageTypeDetailsField { get; } = GetEmbedded(storage.Get("Column Info"), typeInfo.Get("Type Details"));

        public MemoryField StorageColumnIdField { get; } = GetEmbedded(storage.Get("Column Info"), columnInfo.Get("Column Id"));

        public MemoryField JoinSideField { get; } = join.Get("Side");

        public MemoryField JoinColumnField { get; } = join.Get("Column");

        public MemoryField OrdinalColumnField { get; } = ordinal.Get("Column");

        public MemoryField CalculatedProducerField { get; } = calculated.Get("Producer");

        public MemoryField ExpressionField { get; } = calculated.Get("Expression");

        public MemoryField RedirectTargetField { get; } = redirect.Get("Target");

        public MemoryField RedirectProducerField { get; } = redirect.Get("Producer");

        public MemoryField RedirectColumnField { get; } = redirect.Get("Column");
    }

    public sealed class TypeInfoLayout(MemoryStructure structure)
    {
        public MemoryField TypeField { get; } = structure.Get("Type");

        public MemoryField TypeDetailsField { get; } = structure.Get("Type Details");
    }

    public sealed class ExpressionLayout(MemoryStructure structure, MemoryStructure operands, MemoryStructure program)
    {
        public MemoryField InstructionsField { get; } = program.Get("Instructions");

        public MemoryField OperandsField { get; } = structure.Get("Operands");

        public MemoryField OperandCountField { get; } = structure.Get("Operand Count");

        public MemoryField DirectOperandCountField { get; } = structure.Get("Direct Operand Count");

        public MemoryField DirectOperandBitmapField { get; } = structure.Get("Direct Operand Bitmap");

        public MemoryField OperandField { get; } = operands.Get("Operand");
    }

    public sealed class CodeInstructionLayout(MemoryStructure structure)
    {
        public string Name { get; } = structure.Name;

        public MemoryField HandlerField { get; } = structure.Get("Handler");

        public MemoryField StackChangeField { get; } = structure.Get("Stack Change");

        public MemoryField FirstParameterField { get; } = structure.Get("Parameter 1");

        public MemoryField SecondParameterField { get; } = structure.Get("Parameter 2");

        public int Size { get; } = structure.Size;
    }

    public sealed class ExecutionContextLayout(MemoryStructure structure)
    {
        public MemoryField QueryContextField { get; } = structure.Get("Query Execution Context");
    }

    public sealed class QueryContextLayout(MemoryStructure structure)
    {
        public MemoryField QueryScanField { get; } = structure.Get("Query Scan");
    }

    public sealed class QueryScanLayout(MemoryStructure structure)
    {
        public MemoryField ContextField { get; } = structure.Get("Query Scan Context");
    }

    public sealed class QueryScanContextLayout(MemoryStructure structure)
    {
        public MemoryField StatementField { get; } = structure.Get("Statement");
    }

    public sealed class StatementLayout(MemoryStructure structure)
    {
        public MemoryField RowContextField { get; } = structure.Get("Row Context");

        public MemoryField ExecutorField { get; } = structure.Get("Output Executor");
    }

    public sealed class RowContextLayout(MemoryStructure structure)
    {
        public MemoryField SlotField { get; } = structure.Get("Slot");
    }

    public sealed class HashValueLayout(MemoryStructure structure)
    {
        public MemoryField SlotField { get; } = structure.Get("Slot");

        public MemoryField RecordOffsetField { get; } = structure.Get("Record Offset");

        public MemoryField AccessorField { get; } = structure.Get("Accessor");
    }

    public sealed class StorageValueLayout(MemoryStructure structure)
    {
        public MemoryField SlotField { get; } = structure.Get("Slot");

        public MemoryField AccessorField { get; } = structure.Get("Accessor");
    }

    public sealed class SwitchValueLayout(MemoryStructure structure)
    {
        public MemoryField ReaderField { get; } = structure.Get("Reader");

        public MemoryField InputField { get; } = structure.Get("Input");
    }

    public sealed class CachedSwitchLayout(MemoryStructure structure)
    {
        public MemoryField ValueField { get; } = structure.Get("Value");

        public IReadOnlyList<MemoryField> EntryFields { get; } =
        [
            structure.Get("Cached Status"),
            structure.Get("Cached Type"),
            structure.Get("Cached Value"),
            structure.Get("Cached Length")
        ];

        public int EntryOffset => EntryFields[0].Offset;
    }

    public sealed class ExpressionValueLayout(MemoryStructure structure)
    {
        public MemoryField ExecutorField { get; } = structure.Get("Executor");
    }

    public sealed class ExecutorLayout(MemoryStructure structure, MemoryStructure values)
    {
        public string Name { get; } = structure.Name;

        public MemoryField ProgramField { get; } = structure.Get("Program");

        public MemoryField StackField { get; } = structure.Get("Evaluation Stack");

        public MemoryField CurrentInstructionField { get; } = structure.Get("Current Instruction");

        public MemoryField ValuesField { get; } = structure.Get("Operand Values");

        public MemoryField DirectValuesField { get; } = structure.Get("Direct Values");

        public MemoryField ValueField { get; } = values.Get("Value");
    }

    public sealed class ExecValueLayout(MemoryStructure structure)
    {
        public MemoryField EntryField { get; } = structure.Get("Entry");
    }

    public sealed class OptimizerExpressionLayout(MemoryStructure structure)
    {
        public MemoryField OperatorField { get; } = structure.Get("Operator");

        public MemoryField ChildCountField { get; } = structure.Get("Child Count");

        public MemoryField ChildrenField { get; } = structure.Get("Children");
    }

    public sealed class OptimizerGroupLayout(MemoryStructure structure)
    {
        public MemoryField GroupIdField { get; } = structure.Get("Group Id");
    }

    public sealed class GroupExpressionLayout(MemoryStructure structure, MemoryStructure children)
    {
        public MemoryField GroupIdField { get; } = structure.Get("Group Id");

        public MemoryField ChildCountField { get; } = structure.Get("Child Count");

        public MemoryField ChildGroupsField { get; } = structure.Get("Child Groups");

        public MemoryField ChildGroupField { get; } = children.Get("Group Id");
    }

    public sealed class RowsetLayout(MemoryStructure structure)
    {
        public ulong InterfaceOffset { get; } = (ulong)structure.Get("Interface").Offset;

        public MemoryField DataSetSessionField { get; } = structure.Get("Data Set Session");

        public MemoryField RowField { get; } = structure.Get("Row");
    }

    public sealed class RowLayout(MemoryStructure structure)
    {
        public MemoryField RecordField { get; } = structure.Get("Record");
    }

    public sealed class HeapRowLayout(MemoryStructure structure, MemoryStructure fragment)
    {
        public MemoryField PageHandleField { get; } = GetEmbedded(structure.Get("Primary"), fragment.Get("Page Handle"));

        public MemoryField SlotField { get; } = GetEmbedded(structure.Get("Primary"), fragment.Get("Slot"));
    }

    public sealed class RowBufferLayout(MemoryStructure structure)
    {
        public MemoryField EntryField { get; } = structure.Get("Entry");

        public MemoryField StatusField { get; } = structure.Get("Status");

        public MemoryField TypeField { get; } = structure.Get("Type");

        public MemoryField ValueField { get; } = structure.Get("Value");

        public MemoryField LengthField { get; } = structure.Get("Length");

        public IReadOnlyList<MemoryField> EntryFields => field ??= [StatusField, TypeField, ValueField, LengthField];
    }

    public sealed class SortRowsetLayout(MemoryStructure structure)
    {
        public MemoryField DescriptorField { get; } = structure.Get("Sort Descriptor");

        public IReadOnlyList<MemoryField> Fields => structure.Fields;
    }

    public sealed class TopNRowsetLayout(MemoryStructure rowset, MemoryStructure descriptor)
    {
        public MemoryField DescriptorField { get; } = rowset.Get("Top N Descriptor");

        public MemoryField SortDescriptorField { get; } = descriptor.Get("Sort Descriptor");
    }

    public sealed class SortDescriptorLayout(MemoryStructure structure)
    {
        public IReadOnlyList<MemoryField> RunFields { get; } = structure.GetAll("Run");

        public MemoryField CursorField { get; } = structure.Get("Cursor");

        public MemoryField CurrentListField { get; } = structure.Get("Current List");

        public IReadOnlyList<MemoryField> RunHeadFields => field ??= [.. RunFields, CursorField, CurrentListField];

        public IReadOnlyList<MemoryField> Fields => structure.Fields;
    }

    public sealed class SortEntryLayout(MemoryStructure structure)
    {
        public int Size { get; } = structure.Size;

        public MemoryField RecordField { get; } = structure.Get("Record");

        public MemoryField KeyField { get; } = structure.Get("Key");

        public MemoryField RecordLengthField { get; } = structure.Get("Record Length");

        public MemoryField KeyLengthField { get; } = structure.Get("Key Length");

        public MemoryField NextField { get; } = structure.Get("Next");

        public IReadOnlyList<MemoryField> Fields => structure.Fields;
    }

    public sealed class HashGroupLayout(MemoryStructure structure)
    {
        public MemoryField IteratorField { get; } = structure.Get("Iterator");

        public MemoryField ColumnsField { get; } = structure.Get("Columns");

        public MemoryField ScanColumnsField { get; } = structure.Get("Scan Columns");

        public MemoryField ActivePartitionField { get; } = structure.Get("Active Partition");

        public MemoryField LastPartitionField { get; } = structure.Get("Last Partition");

        public MemoryField FirstPartitionField { get; } = structure.Get("First Partition");

        public IReadOnlyList<MemoryField> Fields => structure.Fields;
    }

    public sealed class HashPartitionLayout(MemoryStructure structure)
    {
        private const int ActiveWorkfile = 1;

        public MemoryField GroupField { get; } = structure.Get("Group");

        public MemoryField RowCountField { get; } = structure.Get("Row Count");

        public MemoryField WorkfileField { get; } = structure.GetAll("Workfile Rowset")[ActiveWorkfile];

        public MemoryField DirectoryField { get; } = structure.Get("Directory");

        public MemoryField DirectoryCountField { get; } = structure.Get("Directory Count");

        public MemoryField BucketMaskField { get; } = structure.Get("Bucket Mask");

        public MemoryField PreviousPartitionField { get; } = structure.Get("Previous Partition");

        public MemoryField NextPartitionField { get; } = structure.Get("Next Partition");

        public MemoryField BitmapPagesField { get; } = structure.Get("Bitmap Pages");

        public MemoryField CurrentItemField { get; } = structure.Get("Current Item");

        public MemoryField EntryIndexField { get; } = structure.Get("Entry Index");

        public IReadOnlyList<MemoryField> Fields => structure.Fields;
    }

    public sealed class HashItemLayout(MemoryStructure structure)
    {
        public int Size { get; } = structure.Size;

        public int BucketsPerPage => PageData.Size / Size;

        public int PointersPerPage => PageData.Size / sizeof(ulong);

        public MemoryField CountField { get; } = structure.Get("Count");

        public MemoryField HeadField { get; } = structure.Get("Head");

        public MemoryField NextField { get; } = structure.Get("Next");

        public MemoryField KeyField { get; } = structure.Get("Key");

        public MemoryField RowField { get; } = structure.Get("Row");

        public IReadOnlyList<MemoryField> KeyFields { get; } = structure.GetAll("Key");

        public IReadOnlyList<MemoryField> RowFields { get; } = structure.GetAll("Row");

        public IReadOnlyList<MemoryField> Fields => field ??= [CountField, HeadField, NextField, KeyField, RowField];
    }

    public sealed class BufferLayout(MemoryStructure structure)
    {
        public int Size { get; } = structure.Size;

        public MemoryField FrameField { get; } = structure.Get("Frame");

        public MemoryField DatabaseIdField { get; } = structure.Get("Database Id");

        public MemoryField PageField { get; } = structure.Get("Page");

        public MemoryField LatchWaitersField { get; } = structure.Get("Latch Waiters");

        public MemoryField LatchStateField { get; } = structure.Get("Latch State");

        public ulong LatchExclusiveFlag { get; } = (ulong)structure.GetValue("Latch Exclusive Flag");

        public ulong LatchWaitersFlag { get; } = (ulong)structure.GetValue("Latch Waiters Flag");

        public int LatchSharedShift { get; } = structure.GetValue("Latch Shared Shift");

        public int LatchKeepShift { get; } = structure.GetValue("Latch Keep Shift");
    }

    public sealed class LockResourceLayout(MemoryStructure structure)
    {
        public string ClassName { get; } = structure.Name;

        public IReadOnlyList<MemoryField> ResourceFields { get; } = structure.GetAll("Resource");

        public MemoryField DatabaseIdField { get; } = structure.Get("Database Id");

        public MemoryField ResourceTypeField { get; } = structure.Get("Resource Type");
    }

    public sealed class TransactionLockLayout(MemoryStructure request,
                                              MemoryStructure transaction,
                                              MemoryStructure owner,
                                              MemoryStructure lockStructure)
    {
        public MemoryField TransactionField { get; } = request.Get("Transaction");

        public MemoryField LastLockOwnerField { get; } = transaction.Get("Last Lock Owner");

        public MemoryField NextTransactionLockField { get; } = owner.Get("Next Transaction Lock");

        public MemoryField LockField { get; } = owner.Get("Lock");

        public string LockClassName { get; } = lockStructure.Name;

        public MemoryField GrantedOwnerField { get; } = lockStructure.Get("Granted Owner");
    }

    public sealed class BatchLayout(MemoryStructure structure, MemoryStructure vector)
    {
        public int VectorSize { get; } = vector.Size;

        public MemoryField AllocationBitmapField { get; } = structure.Get("Allocation Bitmap");

        public MemoryField VectorArrayField { get; } = structure.Get("Vector Array");

        public MemoryField PureBitmapField { get; } = structure.Get("Pure Bitmap");

        public MemoryField VectorCountField { get; } = structure.Get("Vector Count");

        public MemoryField CapacityField { get; } = structure.Get("Capacity");

        public MemoryField ActiveRowCountField { get; } = structure.Get("Active Rows");

        public MemoryField SelectionField { get; } = structure.Get("Selection Vector");

        public MemoryField VectorBufferField { get; } = vector.Get("Buffer");

        public MemoryField CurrentDeepPageField { get; } = vector.Get("Current Deep Page");

        public MemoryField FirstDeepPageField { get; } = vector.Get("First Deep Page");

        public IReadOnlyList<MemoryField> Fields => structure.Fields;
    }

    public sealed class DeepDataPageLayout(MemoryStructure structure)
    {
        public int HeaderSize { get; } = structure.Size;

        public MemoryField NextPageField { get; } = structure.Get("Next Page");

        public MemoryField MagicField { get; } = structure.Get("Magic");

        public MemoryField CapacityField { get; } = structure.Get("Capacity");
    }

    public sealed class PageLocationLayout(MemoryStructure allocationPage, MemoryStructure pageHandle)
    {
        public MemoryField AllocationPageIdField { get; } = allocationPage.Get("Page Id");

        public MemoryField PageHandleBufferField { get; } = pageHandle.Get("Buffer Descriptor");
    }

    public sealed class ColumnStoreObjectKeyLayout(MemoryStructure structure)
    {
        public MemoryField HoBtIdField { get; } = structure.Get("HoBt Id");

        public MemoryField ColumnIdField { get; } = structure.Get("Column Id");

        public MemoryField ObjectIdField { get; } = structure.Get("Object Id");

        public MemoryField ObjectTypeField { get; } = structure.Get("Object Type");
    }

    public sealed class OleDbBindingLayout(MemoryStructure structure)
    {
        public int Size { get; } = structure.Size;

        public MemoryField OrdinalField { get; } = structure.Get("Ordinal");

        public MemoryField ValueOffsetField { get; } = structure.Get("Value Offset");

        public MemoryField LengthOffsetField { get; } = structure.Get("Length Offset");

        public MemoryField StatusOffsetField { get; } = structure.Get("Status Offset");

        public MemoryField PartsField { get; } = structure.Get("Parts");

        public MemoryField TypeField { get; } = structure.Get("Type");
    }
}
