using System.Collections.Concurrent;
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

    internal Version MinimumVersion { get; } = minimumVersion;

    internal Version MaximumVersion { get; } = maximumVersion;

    internal int ChangeCount { get; private set; }

    public BaseIteratorLayout Iterator { get; } = new(Get(structures, "CQScanNew"));

    internal BatchIteratorLayout BatchIterator { get; } = new(Get(structures, "CBpQScan"));

    internal BatchPlanObjectLayout BatchPlanObject { get; } = new(Get(structures, "CBpXte"));

    internal RowsetIteratorLayout RowsetIterator { get; } = new(Get(structures, "CQScanRowsetNew"), Get(structures, "CPrefetchMgr"));

    internal StreamAggregateIteratorLayout StreamAggregateIterator { get; } =
        new(Get(structures, "CQScanStreamAggregateNew"), Get(structures, "VariableTable"));

    public HashIteratorLayout HashIterator { get; } = new(Get(structures, "CQScanHash"), Get(structures, "HashValue"));

    internal BatchAdapterLayout BatchAdapter { get; } = new(Get(structures, "CQScanBatchHelper"), Get(structures, "BatchOutputValue"));

    internal PlanObjectLayout PlanObject { get; } = new(Get(structures, "CXte"), Get(structures, "CXteStreamAggregate"));

    internal OutputListLayout OutputList { get; } = new(Get(structures, "CBndOutputs"), Get(structures, "OutputColumn"));

    internal RowBindingsLayout RowBindings { get; } = new(Get(structures, "AccBindings"));

    internal ColumnBindingLayout ColumnBinding { get; } = new(Get(structures, "ColumnBinding"), Get(structures, "ColumnBindingInfrequent"));

    internal ColumnReferenceLayout ColumnReference { get; } = new(Get(structures, "CValRefComp"),
                                                                  Get(structures, "CValRefSS"),
                                                                  Get(structures, "CTypeInfo"),
                                                                  Get(structures, "CColumnInfo"),
                                                                  Get(structures, "CValRefJoin"),
                                                                  Get(structures, "CValRefOrdinal"),
                                                                  Get(structures, "CValRefCalculated"),
                                                                  Get(structures, "CValRefBatchRedirect"));

    internal TypeInfoLayout TypeInfo { get; } = new(Get(structures, "CTypeInfo"));

    public ExpressionLayout Expression { get; } = new(Get(structures, "Expression"),
                                                      Get(structures, "Operand"),
                                                      Get(structures, "CEsComp"));

    public CodeInstructionLayout CodeInstruction { get; } = new(Get(structures, "CXCodeInst"));

    internal ExecutionContextLayout ExecutionContext { get; } = new(Get(structures, "CExecContext"));

    internal QueryContextLayout QueryContext { get; } = new(Get(structures, "CQueryExecContext"));

    internal QueryScanLayout QueryScan { get; } = new(Get(structures, "CQueryScan"));

    internal QueryScanContextLayout QueryScanContext { get; } = new(Get(structures, "CQECtxt"));

    public StatementLayout Statement { get; } = new(Get(structures, "CXStmtQuery"));

    public RowContextLayout RowContext { get; } = new(Get(structures, "RowContext"));

    internal HashValueLayout HashValue { get; } = new(Get(structures, "CValHash"));

    internal StorageValueLayout StorageValue { get; } = new(Get(structures, "CValSSTable"));

    internal SwitchValueLayout SwitchValue { get; } = new(Get(structures, "CValHashSwitch"));

    internal CachedSwitchLayout CachedSwitch { get; } = new(Get(structures, "CValHashCachedSwitch"));

    internal ExpressionValueLayout ExpressionValue { get; } = new(Get(structures, "CValExpr"));

    public ExecutorLayout Executor { get; } = new(Get(structures, "CEsExec"),
                                                  Get(structures, "ExecutorValue"));

    internal ExecValueLayout ExecValue { get; } = new(Get(structures, "CValExec"));

    internal OptimizerExpressionLayout OptimizerExpression { get; } = new(Get(structures, "COptExpr"));

    internal OptimizerGroupLayout OptimizerGroup { get; } = new(Get(structures, "CGroup"));

    internal GroupExpressionLayout GroupExpression { get; } = new(Get(structures, "CGroupExpr"), Get(structures, "GroupChild"));

    public RowsetLayout Rowset { get; } = new(Get(structures, "RowsetNewSS"));

    public RowLayout Row { get; } = new(Get(structures, "BTreeRow"));

    internal HeapRowLayout HeapRow { get; } = new(Get(structures, "HeapRowObject"), Get(structures, "HeapFragment"));

    public RowBufferLayout RowBuffer { get; } = new(Get(structures, "CXVariant"));

    public SortRowsetLayout SortRowset { get; } = new(Get(structures, "RowsetSorted"));

    internal TopNRowsetLayout TopNRowset { get; } = new(Get(structures, "RowsetTopN"), Get(structures, "TOPNDES"));

    public SortDescriptorLayout SortDescriptor { get; } = new(Get(structures, "SORTDES"));

    public SortEntryLayout SortEntry { get; } = new(Get(structures, "SortEntry"));

    public HashGroupLayout HashGroup { get; } = new(Get(structures, "CHashWorkfilePartitionGroup"));

    public HashPartitionLayout HashPartition { get; } = new(Get(structures, "CHashWorkfilePartitionInstance"));

    public HashItemLayout HashItem { get; } = new(Get(structures, "HashItem"));

    public BufferLayout Buffer { get; } = new(Get(structures, "BUF"));

    internal LockResourceLayout? LockResource { get; } = structures.TryGetValue("LockRes", out var lockResource) ? new(lockResource) : null;

    internal TransactionLockLayout? TransactionLock { get; } = structures.TryGetValue("LockRequest", out var lockRequest)
        ? new(lockRequest, Get(structures, "XactLockInfo"), Get(structures, "LockOwner"), Get(structures, "Lock"))
        : null;

    public BatchLayout Batch { get; } = new(Get(structures, "CBpBatch"), Get(structures, "BatchVector"));

    internal DeepDataPageLayout DeepDataPage { get; } = new(Get(structures, "DeepDataPage"));

    internal PageLocationLayout PageLocation { get; } = new(Get(structures, "AllocationPageId"), Get(structures, "PageHandle"));

    internal ColumnStoreObjectKeyLayout ColumnStoreObjectKey { get; } = new(Get(structures, "ColumnStoreObjectKey"));

    internal OleDbBindingLayout OleDbBinding { get; } = new(Get(structures, "tagDBBINDING"));

    internal static IReadOnlyList<EngineLayout> All => AllLazy.Value;

    private static Lazy<IReadOnlyList<EngineLayout>> AllLazy { get; } = new(EngineLayoutReader.ReadAll);

    private Dictionary<string, MemoryStructure> Structures { get; set; } = new(structures);

    private ConcurrentDictionary<string, List<MemoryField>> FieldsByClass { get; } = new();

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

    internal MemoryStructure GetStructure(string type) => Get(Structures, type);

    internal int GetKnownSize(string type)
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

    internal string? ResolveClass(string? label, string? vtableClass)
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
    internal MemoryField? FindPath(string? className, string path)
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

    internal bool IsPresent(string className, MemoryField field, IMemoryReader memory, ulong address)
        => field.Condition is not { } condition
           || FindByName(GetFields(className), condition) is not { } found
           || IsNonZero(memory, address + (ulong)found.Offset, found.Length);

    public List<MemoryField> GetFields(string? className)
    {
        if (className is null)
        {
            return [];
        }

        return FieldsByClass.TryGetValue(className, out var fields)
            ? fields
            : FieldsByClass.GetOrAdd(className, ReadFields(className));
    }

    private static MemoryField? FindByName(List<MemoryField> fields, string name)
    {
        foreach (var field in fields)
        {
            if (field.Name == name)
            {
                return field;
            }
        }

        return null;
    }

    private List<MemoryField> ReadFields(string className)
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
                if (memory.TryRead(address, All[index].Iterator.PlanObjectField, out ulong value) && value == planObject)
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

        FieldsByClass.Clear();

        ChangeCount++;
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
        internal MemoryField InputsField { get; } = structure.Get("Inputs");

        internal MemoryField PlanObjectField { get; } = structure.Get("Plan Object");

        internal MemoryField ExecutionContextField { get; } = structure.Get("Execution Context");

        internal uint EndOfRowsStatus { get; } = (uint)structure.GetValue("End Of Rows Status");

        internal uint FakeRowStatus { get; } = (uint)structure.GetValue("Fake Row Status");
    }

    public sealed class BatchIteratorLayout(MemoryStructure structure)
    {
        internal MemoryField PlanObjectField { get; } = structure.Get("Plan Object");
    }

    public sealed class BatchPlanObjectLayout(MemoryStructure structure)
    {
        internal MemoryField PlanObjectField { get; } = structure.Get("Plan Object");
    }

    /// <summary>
    /// The rowset scan iterator, CQScanRowsetNew. Its prefetch manager, CPrefetchMgr, is embedded in it and holds the
    /// prefetch buffer and the accessor's row bindings. RowBufferField and RowBindingsField are measured from the
    /// iterator, through the embedded manager. ManagerBufferField and ManagerBindingsField are measured from the manager.
    /// </summary>
    public sealed class RowsetIteratorLayout(MemoryStructure structure, MemoryStructure manager)
    {
        internal string ManagerClassName { get; } = manager.Name;

        internal MemoryField RowsetField { get; } = structure.Get("Rowset");

        internal MemoryField ManagerField { get; } = structure.Get("Prefetch Manager");

        internal MemoryField ManagerBufferField { get; } = manager.Get("Prefetch Buffer");

        internal MemoryField RowBufferField { get; } = GetEmbedded(structure.Get("Prefetch Manager"), manager.Get("Prefetch Buffer"));

        internal MemoryField RowBindingsField { get; } = GetEmbedded(structure.Get("Prefetch Manager"), manager.Get("Row Bindings"));
    }

    public sealed class StreamAggregateIteratorLayout(MemoryStructure structure, MemoryStructure variables)
    {
        internal const int GroupRowSlot = 1;

        internal MemoryField CountField { get; } = structure.Get("Count");

        internal MemoryField VariableTableField { get; } = structure.Get("Variable Table");

        internal MemoryField VariablesField { get; } = variables.Get("Variables");
    }

    public sealed class HashIteratorLayout(MemoryStructure structure, MemoryStructure values)
    {
        internal MemoryField BuildOutputValuesField { get; } = structure.Get("Build Output Values");

        internal MemoryField ProbeOutputValuesField { get; } = structure.Get("Probe Output Values");

        internal MemoryField BuildInputValuesField { get; } = structure.Get("Build Input Values");

        internal MemoryField ProbeInputValuesField { get; } = structure.Get("Probe Input Values");

        internal MemoryField ValueField { get; } = values.Get("Value");

        internal IReadOnlyList<MemoryField> GroupFields { get; } =
        [
            structure.Get("Build Partition Group"),
            structure.Get("Build Worktable Group"),
            structure.Get("Build Rebuild Group"),
            structure.Get("Probe Partition Group"),
            structure.Get("Probe Worktable Group"),
            structure.Get("Probe Rebuild Group")
        ];

        internal MemoryField PartitionMaskField { get; } = structure.Get("Partition Mask");

        internal MemoryField PartitionShiftField { get; } = structure.Get("Partition Shift");

        internal MemoryField WorkfileResourceManagerField { get; } = structure.Get("Workfile Resource Manager");

        internal MemoryField WorkfileManagerField { get; } = structure.Get("Workfile Manager");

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
        internal MemoryField OutputValuesField { get; } = structure.Get("Output Values");

        internal MemoryField OutputValueField { get; } = values.Get("Output Value");

        internal MemoryField ChildField { get; } = structure.Get("Child");

        internal MemoryField RowBufferField { get; } = structure.Get("Row Buffer");
    }

    public sealed class PlanObjectLayout(MemoryStructure structure, MemoryStructure streamAggregate)
    {
        internal MemoryField NodeIdField { get; } = structure.Get("Node Id");

        internal MemoryField QueryField { get; } = structure.Get("Query");

        internal MemoryField OutputColumnsField { get; } = structure.Get("Output Columns");

        internal MemoryField GroupCountField { get; } = streamAggregate.Get("Group Count");

        internal MemoryField AggregateCountField { get; } = streamAggregate.Get("Aggregate Count");

        internal MemoryField CountColumnCountField { get; } = streamAggregate.Get("Count Column Count");

        internal MemoryField GroupColumnsField { get; } = streamAggregate.Get("Group Columns");

        internal MemoryField AggregateColumnsField { get; } = streamAggregate.Get("Aggregate Columns");

        internal MemoryField CountColumnsField { get; } = streamAggregate.Get("Count Columns");
    }

    public sealed class OutputListLayout(MemoryStructure structure, MemoryStructure columns)
    {
        internal MemoryField CountField { get; } = structure.Get("Count");

        internal MemoryField ColumnsField { get; } = structure.Get("Columns");

        internal MemoryField ColumnField { get; } = columns.Get("Column");
    }

    public sealed class RowBindingsLayout(MemoryStructure structure)
    {
        internal MemoryField ColumnCountField { get; } = structure.Get("Column Count");

        internal MemoryField ColumnBindingsField { get; } = structure.Get("Column Bindings");
    }

    public sealed class ColumnBindingLayout(MemoryStructure structure, MemoryStructure infrequent)
    {
        public int Size { get; } = structure.Size;

        internal MemoryField RecordOffsetField { get; } = structure.Get("Record Offset");

        internal MemoryField OrdinalField { get; } = structure.Get("Ordinal");

        internal MemoryField ColumnAttributesField { get; } = structure.Get("Column Attributes");

        internal MemoryField ValueOffsetField { get; } = structure.Get("Value Offset");

        internal MemoryField StatusOffsetField { get; } = structure.Get("Status Offset");

        internal MemoryField MaximumLengthField { get; } = structure.Get("Maximum Length");

        internal MemoryField TypeField { get; } = structure.Get("Type");

        internal MemoryField FlagsField { get; } = structure.Get("Flags");

        internal MemoryField? PrecisionField { get; } = structure.Find("Precision");

        internal MemoryField? ScaleField { get; } = structure.Find("Scale");

        internal MemoryField InfrequentDataField { get; } = structure.Get("Infrequent Data");

        internal MemoryField LengthOffsetField { get; } = infrequent.Get("Length Offset");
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
        internal ulong InterfaceOffset { get; } = (ulong)structure.Get("Interface").Offset;

        internal MemoryField TypeField { get; } = structure.Get("Type");

        internal MemoryField TypeDetailsField { get; } = structure.Get("Type Details");

        internal MemoryField ProducerField { get; } = structure.Get("Producer");

        internal MemoryField StorageProducerField { get; } = storage.Get("Producer");

        internal MemoryField StorageTypeField { get; } = GetEmbedded(storage.Get("Column Info"), typeInfo.Get("Type"));

        internal MemoryField StorageTypeDetailsField { get; } = GetEmbedded(storage.Get("Column Info"), typeInfo.Get("Type Details"));

        internal MemoryField StorageColumnIdField { get; } = GetEmbedded(storage.Get("Column Info"), columnInfo.Get("Column Id"));

        internal MemoryField JoinSideField { get; } = join.Get("Side");

        internal MemoryField JoinColumnField { get; } = join.Get("Column");

        internal MemoryField OrdinalColumnField { get; } = ordinal.Get("Column");

        internal MemoryField CalculatedProducerField { get; } = calculated.Get("Producer");

        internal MemoryField ExpressionField { get; } = calculated.Get("Expression");

        internal MemoryField RedirectTargetField { get; } = redirect.Get("Target");

        internal MemoryField RedirectProducerField { get; } = redirect.Get("Producer");

        internal MemoryField RedirectColumnField { get; } = redirect.Get("Column");
    }

    public sealed class TypeInfoLayout(MemoryStructure structure)
    {
        internal MemoryField TypeField { get; } = structure.Get("Type");

        internal MemoryField TypeDetailsField { get; } = structure.Get("Type Details");
    }

    public sealed class ExpressionLayout(MemoryStructure structure, MemoryStructure operands, MemoryStructure program)
    {
        internal MemoryField InstructionsField { get; } = program.Get("Instructions");

        internal MemoryField OperandsField { get; } = structure.Get("Operands");

        internal MemoryField OperandCountField { get; } = structure.Get("Operand Count");

        internal MemoryField DirectOperandCountField { get; } = structure.Get("Direct Operand Count");

        internal MemoryField DirectOperandBitmapField { get; } = structure.Get("Direct Operand Bitmap");

        internal MemoryField OperandField { get; } = operands.Get("Operand");
    }

    public sealed class CodeInstructionLayout(MemoryStructure structure)
    {
        public string Name { get; } = structure.Name;

        internal MemoryField HandlerField { get; } = structure.Get("Handler");

        public MemoryField StackChangeField { get; } = structure.Get("Stack Change");

        internal MemoryField FirstParameterField { get; } = structure.Get("Parameter 1");

        internal MemoryField SecondParameterField { get; } = structure.Get("Parameter 2");

        public int Size { get; } = structure.Size;
    }

    public sealed class ExecutionContextLayout(MemoryStructure structure)
    {
        internal MemoryField QueryContextField { get; } = structure.Get("Query Execution Context");
    }

    public sealed class QueryContextLayout(MemoryStructure structure)
    {
        internal MemoryField QueryScanField { get; } = structure.Get("Query Scan");
    }

    public sealed class QueryScanLayout(MemoryStructure structure)
    {
        internal MemoryField ContextField { get; } = structure.Get("Query Scan Context");
    }

    public sealed class QueryScanContextLayout(MemoryStructure structure)
    {
        internal MemoryField StatementField { get; } = structure.Get("Statement");
    }

    public sealed class StatementLayout(MemoryStructure structure)
    {
        internal MemoryField RowContextField { get; } = structure.Get("Row Context");

        internal MemoryField ExecutorField { get; } = structure.Get("Output Executor");
    }

    public sealed class RowContextLayout(MemoryStructure structure)
    {
        internal MemoryField SlotField { get; } = structure.Get("Slot");
    }

    public sealed class HashValueLayout(MemoryStructure structure)
    {
        internal MemoryField SlotField { get; } = structure.Get("Slot");

        internal MemoryField RecordOffsetField { get; } = structure.Get("Record Offset");

        internal MemoryField AccessorField { get; } = structure.Get("Accessor");
    }

    public sealed class StorageValueLayout(MemoryStructure structure)
    {
        internal MemoryField SlotField { get; } = structure.Get("Slot");

        internal MemoryField AccessorField { get; } = structure.Get("Accessor");
    }

    public sealed class SwitchValueLayout(MemoryStructure structure)
    {
        internal MemoryField ReaderField { get; } = structure.Get("Reader");

        internal MemoryField InputField { get; } = structure.Get("Input");
    }

    public sealed class CachedSwitchLayout(MemoryStructure structure)
    {
        internal MemoryField ValueField { get; } = structure.Get("Value");

        internal IReadOnlyList<MemoryField> EntryFields { get; } =
        [
            structure.Get("Cached Status"),
            structure.Get("Cached Type"),
            structure.Get("Cached Value"),
            structure.Get("Cached Length")
        ];

        internal int EntryOffset => EntryFields[0].Offset;
    }

    public sealed class ExpressionValueLayout(MemoryStructure structure)
    {
        internal MemoryField ExecutorField { get; } = structure.Get("Executor");
    }

    public sealed class ExecutorLayout(MemoryStructure structure, MemoryStructure values)
    {
        public string Name { get; } = structure.Name;

        internal MemoryField ProgramField { get; } = structure.Get("Program");

        internal MemoryField StackField { get; } = structure.Get("Evaluation Stack");

        internal MemoryField CurrentInstructionField { get; } = structure.Get("Current Instruction");

        internal MemoryField ValuesField { get; } = structure.Get("Operand Values");

        internal MemoryField DirectValuesField { get; } = structure.Get("Direct Values");

        internal MemoryField ValueField { get; } = values.Get("Value");
    }

    public sealed class ExecValueLayout(MemoryStructure structure)
    {
        internal MemoryField EntryField { get; } = structure.Get("Entry");
    }

    public sealed class OptimizerExpressionLayout(MemoryStructure structure)
    {
        internal MemoryField OperatorField { get; } = structure.Get("Operator");

        internal MemoryField ChildCountField { get; } = structure.Get("Child Count");

        internal MemoryField ChildrenField { get; } = structure.Get("Children");
    }

    public sealed class OptimizerGroupLayout(MemoryStructure structure)
    {
        internal MemoryField GroupIdField { get; } = structure.Get("Group Id");
    }

    public sealed class GroupExpressionLayout(MemoryStructure structure, MemoryStructure children)
    {
        internal MemoryField GroupIdField { get; } = structure.Get("Group Id");

        internal MemoryField ChildCountField { get; } = structure.Get("Child Count");

        internal MemoryField ChildGroupsField { get; } = structure.Get("Child Groups");

        internal MemoryField ChildGroupField { get; } = children.Get("Group Id");
    }

    public sealed class RowsetLayout(MemoryStructure structure)
    {
        internal ulong InterfaceOffset { get; } = (ulong)structure.Get("Interface").Offset;

        internal MemoryField DataSetSessionField { get; } = structure.Get("Data Set Session");

        internal MemoryField RowField { get; } = structure.Get("Row");
    }

    public sealed class RowLayout(MemoryStructure structure)
    {
        internal MemoryField RecordField { get; } = structure.Get("Record");
    }

    public sealed class HeapRowLayout(MemoryStructure structure, MemoryStructure fragment)
    {
        internal MemoryField PageHandleField { get; } = GetEmbedded(structure.Get("Primary"), fragment.Get("Page Handle"));

        internal MemoryField SlotField { get; } = GetEmbedded(structure.Get("Primary"), fragment.Get("Slot"));
    }

    public sealed class RowBufferLayout(MemoryStructure structure)
    {
        public MemoryField EntryField { get; } = structure.Get("Entry");

        internal MemoryField StatusField { get; } = structure.Get("Status");

        internal MemoryField TypeField { get; } = structure.Get("Type");

        internal MemoryField ValueField { get; } = structure.Get("Value");

        internal MemoryField LengthField { get; } = structure.Get("Length");

        public IReadOnlyList<MemoryField> EntryFields => field ??= [StatusField, TypeField, ValueField, LengthField];
    }

    public sealed class SortRowsetLayout(MemoryStructure structure)
    {
        internal MemoryField DescriptorField { get; } = structure.Get("Sort Descriptor");

        public IReadOnlyList<MemoryField> Fields => structure.Fields;
    }

    public sealed class TopNRowsetLayout(MemoryStructure rowset, MemoryStructure descriptor)
    {
        internal MemoryField DescriptorField { get; } = rowset.Get("Top N Descriptor");

        internal MemoryField SortDescriptorField { get; } = descriptor.Get("Sort Descriptor");
    }

    public sealed class SortDescriptorLayout(MemoryStructure structure)
    {
        public IReadOnlyList<MemoryField> RunFields { get; } = structure.GetAll("Run");

        public MemoryField CursorField { get; } = structure.Get("Cursor");

        internal MemoryField CurrentListField { get; } = structure.Get("Current List");

        internal IReadOnlyList<MemoryField> RunHeadFields => field ??= [.. RunFields, CursorField, CurrentListField];

        public IReadOnlyList<MemoryField> Fields => structure.Fields;
    }

    public sealed class SortEntryLayout(MemoryStructure structure)
    {
        public int Size { get; } = structure.Size;

        internal MemoryField RecordField { get; } = structure.Get("Record");

        public MemoryField KeyField { get; } = structure.Get("Key");

        public MemoryField RecordLengthField { get; } = structure.Get("Record Length");

        public MemoryField KeyLengthField { get; } = structure.Get("Key Length");

        internal MemoryField NextField { get; } = structure.Get("Next");

        public IReadOnlyList<MemoryField> Fields => structure.Fields;
    }

    public sealed class HashGroupLayout(MemoryStructure structure)
    {
        internal MemoryField IteratorField { get; } = structure.Get("Iterator");

        internal MemoryField ColumnsField { get; } = structure.Get("Columns");

        internal MemoryField ScanColumnsField { get; } = structure.Get("Scan Columns");

        public MemoryField ActivePartitionField { get; } = structure.Get("Active Partition");

        public MemoryField LastPartitionField { get; } = structure.Get("Last Partition");

        public MemoryField FirstPartitionField { get; } = structure.Get("First Partition");

        public IReadOnlyList<MemoryField> Fields => structure.Fields;
    }

    public sealed class HashPartitionLayout(MemoryStructure structure)
    {
        private const int ActiveWorkfile = 1;

        internal MemoryField GroupField { get; } = structure.Get("Group");

        internal MemoryField RowCountField { get; } = structure.Get("Row Count");

        internal MemoryField WorkfileField { get; } = structure.GetAll("Workfile Rowset")[ActiveWorkfile];

        internal MemoryField DirectoryField { get; } = structure.Get("Directory");

        internal MemoryField DirectoryCountField { get; } = structure.Get("Directory Count");

        internal MemoryField BucketMaskField { get; } = structure.Get("Bucket Mask");

        internal MemoryField PreviousPartitionField { get; } = structure.Get("Previous Partition");

        internal MemoryField NextPartitionField { get; } = structure.Get("Next Partition");

        internal MemoryField BitmapPagesField { get; } = structure.Get("Bitmap Pages");

        internal MemoryField CurrentItemField { get; } = structure.Get("Current Item");

        internal MemoryField EntryIndexField { get; } = structure.Get("Entry Index");

        public IReadOnlyList<MemoryField> Fields => structure.Fields;
    }

    public sealed class HashItemLayout(MemoryStructure structure)
    {
        public int Size { get; } = structure.Size;

        internal int BucketsPerPage => PageData.Size / Size;

        internal int PointersPerPage => PageData.Size / sizeof(ulong);

        internal MemoryField CountField { get; } = structure.Get("Count");

        internal MemoryField HeadField { get; } = structure.Get("Head");

        internal MemoryField NextField { get; } = structure.Get("Next");

        internal MemoryField KeyField { get; } = structure.Get("Key");

        internal MemoryField RowField { get; } = structure.Get("Row");

        public IReadOnlyList<MemoryField> KeyFields { get; } = structure.GetAll("Key");

        public IReadOnlyList<MemoryField> RowFields { get; } = structure.GetAll("Row");

        public IReadOnlyList<MemoryField> Fields => field ??= [CountField, HeadField, NextField, KeyField, RowField];
    }

    public sealed class BufferLayout(MemoryStructure structure)
    {
        public int Size { get; } = structure.Size;

        internal MemoryField FrameField { get; } = structure.Get("Frame");

        internal MemoryField DatabaseIdField { get; } = structure.Get("Database Id");

        internal MemoryField PageField { get; } = structure.Get("Page");

        internal MemoryField LatchWaitersField { get; } = structure.Get("Latch Waiters");

        internal MemoryField LatchStateField { get; } = structure.Get("Latch State");

        internal ulong LatchExclusiveFlag { get; } = (ulong)structure.GetValue("Latch Exclusive Flag");

        internal ulong LatchWaitersFlag { get; } = (ulong)structure.GetValue("Latch Waiters Flag");

        internal int LatchSharedShift { get; } = structure.GetValue("Latch Shared Shift");

        internal int LatchKeepShift { get; } = structure.GetValue("Latch Keep Shift");
    }

    public sealed class LockResourceLayout(MemoryStructure structure)
    {
        internal string ClassName { get; } = structure.Name;

        internal IReadOnlyList<MemoryField> ResourceFields { get; } = structure.GetAll("Resource");

        internal MemoryField DatabaseIdField { get; } = structure.Get("Database Id");

        internal MemoryField ResourceTypeField { get; } = structure.Get("Resource Type");
    }

    public sealed class TransactionLockLayout(MemoryStructure request,
                                              MemoryStructure transaction,
                                              MemoryStructure owner,
                                              MemoryStructure lockStructure)
    {
        internal MemoryField TransactionField { get; } = request.Get("Transaction");

        internal MemoryField LastLockOwnerField { get; } = transaction.Get("Last Lock Owner");

        internal MemoryField NextTransactionLockField { get; } = owner.Get("Next Transaction Lock");

        internal MemoryField LockField { get; } = owner.Get("Lock");

        internal string LockClassName { get; } = lockStructure.Name;

        internal MemoryField GrantedOwnerField { get; } = lockStructure.Get("Granted Owner");
    }

    public sealed class BatchLayout(MemoryStructure structure, MemoryStructure vector)
    {
        public int VectorSize { get; } = vector.Size;

        internal MemoryField AllocationBitmapField { get; } = structure.Get("Allocation Bitmap");

        internal MemoryField VectorArrayField { get; } = structure.Get("Vector Array");

        internal MemoryField PureBitmapField { get; } = structure.Get("Pure Bitmap");

        internal MemoryField VectorCountField { get; } = structure.Get("Vector Count");

        internal MemoryField CapacityField { get; } = structure.Get("Capacity");

        internal MemoryField ActiveRowCountField { get; } = structure.Get("Active Rows");

        internal MemoryField SelectionField { get; } = structure.Get("Selection Vector");

        internal MemoryField VectorBufferField { get; } = vector.Get("Buffer");

        internal MemoryField CurrentDeepPageField { get; } = vector.Get("Current Deep Page");

        internal MemoryField FirstDeepPageField { get; } = vector.Get("First Deep Page");

        public IReadOnlyList<MemoryField> Fields => structure.Fields;
    }

    public sealed class DeepDataPageLayout(MemoryStructure structure)
    {
        internal int HeaderSize { get; } = structure.Size;

        internal MemoryField NextPageField { get; } = structure.Get("Next Page");

        internal MemoryField MagicField { get; } = structure.Get("Magic");

        internal MemoryField CapacityField { get; } = structure.Get("Capacity");
    }

    public sealed class PageLocationLayout(MemoryStructure allocationPage, MemoryStructure pageHandle)
    {
        internal MemoryField AllocationPageIdField { get; } = allocationPage.Get("Page Id");

        internal MemoryField PageHandleBufferField { get; } = pageHandle.Get("Buffer Descriptor");
    }

    public sealed class ColumnStoreObjectKeyLayout(MemoryStructure structure)
    {
        internal MemoryField HoBtIdField { get; } = structure.Get("HoBt Id");

        internal MemoryField ColumnIdField { get; } = structure.Get("Column Id");

        internal MemoryField ObjectIdField { get; } = structure.Get("Object Id");

        internal MemoryField ObjectTypeField { get; } = structure.Get("Object Type");
    }

    public sealed class OleDbBindingLayout(MemoryStructure structure)
    {
        public int Size { get; } = structure.Size;

        internal MemoryField OrdinalField { get; } = structure.Get("Ordinal");

        internal MemoryField ValueOffsetField { get; } = structure.Get("Value Offset");

        internal MemoryField LengthOffsetField { get; } = structure.Get("Length Offset");

        internal MemoryField StatusOffsetField { get; } = structure.Get("Status Offset");

        internal MemoryField PartsField { get; } = structure.Get("Parts");

        internal MemoryField TypeField { get; } = structure.Get("Type");
    }
}
