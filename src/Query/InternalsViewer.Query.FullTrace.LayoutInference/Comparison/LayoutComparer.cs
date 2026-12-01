using InternalsViewer.Query.FullTrace.LayoutInference.Enums;
using InternalsViewer.Query.FullTrace.LayoutInference.Evidence;
using InternalsViewer.Query.FullTrace.LayoutInference.Inference;
using InternalsViewer.Query.FullTrace.LayoutInference.Output;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Comparison;

internal sealed class LayoutComparer(LayoutEvidence evidence)
{
    private const int PointerSize = sizeof(ulong);

    private const string WritersMatch = "Writers Match";

    private const string WritersDiffer = "Writers Differ";

    private const string NoteSeparator = ", ";

    private const int MaximumEmbeddedDepth = 4;

    private EngineLayout Layout => evidence.Layout;

    public List<FieldComparison> Compare(List<InferredField> fields)
    {
        var byClass = fields.ToLookup(f => f.ClassName);

        var comparisons = new List<FieldComparison>();

        foreach (var item in evidence.Classes.Values)
        {
            comparisons.AddRange(CompareClass(item, byClass[item.ClassName].ToDictionary(f => f.Offset)));
        }

        return comparisons;
    }

    private IEnumerable<FieldComparison> CompareClass(ClassEvidence item, Dictionary<int, InferredField> inferred)
    {
        var structure = FieldInferrer.GetStructureName(item.ClassName);

        var covered = new HashSet<int>();

        foreach (var field in Layout.GetFields(structure))
        {
            var slot = field.Offset / PointerSize * PointerSize;

            covered.Add(slot);

            if (field.Length != PointerSize || field.Offset != slot)
            {
                continue;
            }

            var declaredIn = GetDeclaringClass(structure, field);

            yield return inferred.TryGetValue(slot, out var found)
                ? Compare(item.ClassName, field, declaredIn, found)
                : new FieldComparison(item.ClassName, slot, FieldStatus.NotSeen, field, declaredIn, null, string.Empty);
        }

        foreach (var found in inferred.Values.Where(f => !covered.Contains(f.Offset)))
        {
            yield return new FieldComparison(item.ClassName, found.Offset, FieldStatus.New, null, null, found, string.Empty);
        }
    }

    public List<BaseComparison> CompareBases(List<InferredBase> bases) => [.. bases.Select(CompareBase)];

    public List<MatchComparison> CompareMatches(List<MatchedField> matches) => [.. matches.Select(CompareMatch)];

    private MatchComparison CompareMatch(MatchedField found)
    {
        var structure = FieldInferrer.GetStructureName(found.ClassName);

        var offset = found.Offset;

        var notes = new List<string>();

        for (var depth = 0; depth < MaximumEmbeddedDepth; depth++)
        {
            if (GetCovering(structure, offset, found.Size) is not { Structure: { } embedded } field || embedded == structure)
            {
                break;
            }

            notes.Add($"In {field.Name} At {LayoutText.Hex(field.Offset)}");

            offset -= field.Offset;

            structure = embedded;
        }

        var fields = Layout.GetFields(structure);

        var existing = fields.FirstOrDefault(f => f.Offset == offset)
                       ?? fields.FirstOrDefault(f => f.Offset < offset + found.Size && offset < f.Offset + f.Length);

        if (existing is null)
        {
            return new MatchComparison(found, structure, offset, FieldStatus.New, null, null, string.Join(NoteSeparator, notes));
        }

        var isValue = found.ValueType == KnownValueType.Text
            ? existing.IsText
            : existing is { IsPointer: false, IsText: false, IsFunction: false };

        var status = isValue && (existing.Offset == offset || found.ValueType != KnownValueType.Text)
            ? FieldStatus.Confirmed
            : FieldStatus.Conflict;

        if (existing.Offset != offset)
        {
            notes.Add($"Inside {existing.Name} At {LayoutText.Hex(existing.Offset)}");
        }
        else if (existing.Name != found.Name)
        {
            notes.Add($"Layout Name {existing.Name}");
        }

        if (existing.Offset == offset && existing.Length != found.Size)
        {
            notes.Add($"Layout Length {existing.Length}");
        }

        return new MatchComparison(found,
                                   structure,
                                   offset,
                                   status,
                                   existing,
                                   GetDeclaringClass(structure, existing),
                                   string.Join(NoteSeparator, notes));
    }

    private MemoryField? GetCovering(string structure, int offset, int size)
        => Layout.GetFields(structure).FirstOrDefault(f => f.Offset <= offset && offset + size <= f.Offset + f.Length);

    private BaseComparison CompareBase(InferredBase found)
    {
        var structure = FieldInferrer.GetStructureName(found.ClassName);

        var baseName = FieldInferrer.GetStructureName(found.BaseName);

        var layoutBase = Layout.GetClassNames(structure).Skip(1).FirstOrDefault();

        var status = layoutBase switch
        {
            null => FieldStatus.New,
            _ when layoutBase == baseName || Layout.IsClass(structure, baseName) => FieldStatus.Confirmed,
            _ when Layout.IsClass(baseName, layoutBase) => FieldStatus.New,
            _ when found.Ancestors.Any(a => FieldInferrer.GetStructureName(a) == layoutBase) => FieldStatus.New,
            _ when Layout.GetClassNames(baseName).Count == 0 => FieldStatus.New,
            _ => FieldStatus.Conflict
        };

        return new BaseComparison(found.ClassName, found.BaseName, layoutBase, status, found.InstanceCount);
    }

    private FieldComparison Compare(string className, MemoryField field, string? declaredIn, InferredField found)
    {
        var status = GetStatus(field, found);

        var note = field.Writers.Count == 0 || found.Writers.Count == 0
            ? string.Empty
            : found.Writers.Any(field.IsWrittenBy) ? WritersMatch : WritersDiffer;

        return new FieldComparison(className, field.Offset, status, field, declaredIn, found, note);
    }

    private FieldStatus GetStatus(MemoryField field, InferredField found) => found.ValueType switch
    {
        ObservedValueType.Embedded when field.Structure is { } embedded => IsCompatible(found.Target, embedded) ? FieldStatus.Confirmed
                                                                                                  : FieldStatus.Conflict,
        ObservedValueType.Embedded => field.IsFunction || field.IsPointer ? FieldStatus.Confirmed : FieldStatus.Conflict,
        ObservedValueType.Object or ObservedValueType.List when field.IsText || field.IsFunction || field.IsNumber => FieldStatus.Conflict,
        ObservedValueType.Object or ObservedValueType.List when field.Target is null
            => found.Target is null ? FieldStatus.Confirmed : FieldStatus.Typed,
        ObservedValueType.Object when field.IsArray => FieldStatus.Conflict,
        ObservedValueType.List when !field.IsArray => FieldStatus.Conflict,
        ObservedValueType.Object or ObservedValueType.List
            => IsCompatible(found.Target, field.Target!) ? FieldStatus.Confirmed : FieldStatus.Conflict,
        ObservedValueType.Text => field.IsText ? FieldStatus.Confirmed : IsUntypedPointer(field) ? FieldStatus.Typed : FieldStatus.Conflict,
        ObservedValueType.VirtualTable or ObservedValueType.Code
            => field.IsFunction || field.IsPointer ? FieldStatus.Confirmed : FieldStatus.Conflict,
        ObservedValueType.Block or ObservedValueType.Self or ObservedValueType.Owner or ObservedValueType.Address
            => field.IsPointer && !field.IsText && !field.IsFunction ? FieldStatus.Confirmed : FieldStatus.Conflict,
        _ => field.IsNumber || !field.IsPointer ? FieldStatus.Confirmed : FieldStatus.Conflict
    };

    private bool IsCompatible(string? inferred, string declared)
        => inferred is not null
           && FieldInferrer.GetStructureName(inferred) is var structure
           && (structure == declared || Layout.IsClass(structure, declared) || Layout.IsClass(declared, structure));

    private static bool IsUntypedPointer(MemoryField field)
        => field is { IsPointer: true, Target: null, IsText: false, IsFunction: false, IsArray: false };

    private string? GetDeclaringClass(string structure, MemoryField field)
        => Layout.GetClassNames(structure).FirstOrDefault(c => Layout.GetStructure(c).Fields.Contains(field));
}
