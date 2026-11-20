using System.Collections.Generic;
using InternalsViewer.Query.FullTrace.DataPath;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output;
using InternalsViewer.Query.FullTrace.Iterators.PlanNodes.Output.Enums;
using InternalsViewer.Query.Plans.Operators;
using InternalsViewer.UI.App.Helpers.Converters.Calls;
using Windows.UI;

namespace InternalsViewer.UI.App.Helpers;

public static class PlanOutputLinkText
{
    public const string RowBufferReference = "Row Buffer";

    public const string HashReference = "Hash";

    public const string ScalarReference = "Scalar";

    public const string RowsetReference = "Rowset";

    public const string RecordReference = "Record";

    public const string BatchRedirectReference = "Batch Redirect";

    public const string VariablesReference = "Variables";

    public const string CounterReference = "Counter";

    private const string ReferencePrefix = "CValRef";

    private static readonly Dictionary<string, OperatorCategory> ReferenceCategories = new()
    {
        [RowBufferReference] = OperatorCategory.Modification,
        [HashReference] = OperatorCategory.Join,
        [ScalarReference] = OperatorCategory.Transformation,
        [RowsetReference] = OperatorCategory.DataAccess,
        [RecordReference] = OperatorCategory.DataAccess,
        [VariablesReference] = OperatorCategory.Transformation,
        [CounterReference] = OperatorCategory.Transformation
    };

    public static Color? GetReferenceColour(string reference)
        => ReferenceCategories.TryGetValue(reference, out var category) ? OperatorCategoryToBrushConverter.ColourFor(category) : null;

    public static string GetReferenceName(DataPathField field, DataPathLink? link)
        => link is { IsRecordRead: true } ? RecordReference
            : field.Stage is { } stage ? GetReferenceName(stage)
            : string.Empty;

    public static string GetReferenceName(PlanOutputStage stage) => stage.ReferenceClass switch
    {
        "CValRefOrdinal" => stage.Type switch
        {
            PlanOutputStageType.Variables => VariablesReference,
            PlanOutputStageType.Counter => CounterReference,
            _ => RowBufferReference
        },
        "CValRefJoin" => HashReference,
        "CValRefCalculated" => ScalarReference,
        "CValRefBatchRedirect" => BatchRedirectReference,
        "CValRefSS" => RowsetReference,
        { } className when className.StartsWith(ReferencePrefix, StringComparison.Ordinal) => className[ReferencePrefix.Length..],
        { } className => className,
        null => string.Empty
    };

    public static string? GetObjectName(string? className) => className switch
    {
        "CValHashSwitch" => "Hash Switch",
        "CValHashCachedSwitch" => "Cached Switch",
        "CValHash" => "Hash Value",
        "CValSSTable" => "Rowset Value",
        "CValExpr" => "Expression",
        "CEsExec" => "Executor",
        "CValEsConstXVar" => "Constant",
        "CValXVarTable" => "Variable",
        "CValXVarTableRow" => "Variable Row",
        "CValRowNoHrow" => "Row",
        _ => null
    };
}
