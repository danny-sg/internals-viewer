using System.ComponentModel;

namespace InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output.Enums;

public enum PlanOutputLinkType
{
    [Description("Output List")]
    OutputList,

    [Description("Output Array")]
    OutputArray,

    [Description("Reference")]
    Reference,

    [Description("Expression")]
    Expression,

    [Description("Producer")]
    Producer,

    [Description("Execution Context")]
    ExecutionContext,

    [Description("Query Execution Context")]
    QueryContext,

    [Description("Iterator")]
    Iterator,

    [Description("Output Values")]
    OutputValues,

    [Description("Input Values")]
    InputValues,

    [Description("Input Value")]
    InputValue,

    [Description("Value")]
    Value,

    [Description("Reader")]
    Reader,

    [Description("Query Scan")]
    QueryScan,

    [Description("Query Scan Context")]
    QueryScanContext,

    [Description("Statement")]
    Statement,

    [Description("Row Context")]
    RowContext,

    [Description("Row Slot")]
    RowSlot,

    [Description("Rowset")]
    Rowset,

    [Description("Row")]
    Row,

    [Description("Record")]
    Record,

    [Description("Row Buffer")]
    RowBuffer,

    [Description("Buffer Entry")]
    BufferEntry,

    [Description("Input Column")]
    Input,

    [Description("Group Columns")]
    GroupColumns,

    [Description("Aggregate Columns")]
    AggregateColumns,

    [Description("Variable Table")]
    VariableTable,

    [Description("Count Columns")]
    CountColumns,

    [Description("Variables")]
    Variables,

    [Description("Plan Object")]
    PlanObject,

    [Description("Row Bindings")]
    RowBindings,

    [Description("Column Bindings")]
    ColumnBindings,

    [Description("Column Binding")]
    ColumnBinding,

    [Description("Executor")]
    Executor,

    [Description("Executors")]
    Executors
}
