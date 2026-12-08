using System.Globalization;
using InternalsViewer.Internals.Extensions;
using InternalsViewer.Query.FullTrace.LayoutInference.Enums;
using InternalsViewer.Query.FullTrace.LayoutInference.Evidence;
using InternalsViewer.Query.FullTrace.LayoutInference.Known;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Inference;

internal sealed class FieldInferrer(InferenceDefinition definition, LayoutEvidence evidence)
{
    private const double Agreement = 0.9;

    private const double Dominance = 0.8;

    private const int MinimumFamilyLength = 4;

    private const int ConfidentInstances = 3;

    private const char TemplateStart = '<';

    private const int PointerSize = sizeof(ulong);

    private const string Separator = ", ";

    private const string VirtualTableName = "Virtual Table";

    private const string InterfaceName = "Interface";

    private const string ListName = "List";

    private const string TextName = "Text";

    private const string FunctionName = "Function";

    private const string BlockName = "Block";

    private const string LinkName = "Link";

    private const string SelfName = "Self";

    private const string OwnerName = "Owner";

    private const string AddressName = "Address";

    private const string SlotName = "Slot";

    private const string ScopeSeparator = "::";

    private const char DestructorMark = '~';

    private const string NumberName = "Number";

    private const string ConstantName = "Constant";

    private const int MaximumMatchSamples = 3;

    private const string NamedFromText = "Named From";

    private const string NamedFromReadText = "Named From Read By";

    public static string GetStructureName(string className)
        => className.IndexOf(TemplateStart) is > 0 and var start ? className[..start] : className;

    private Dictionary<string, List<string>> Chains { get; } = new(StringComparer.Ordinal);

    private Dictionary<string, string> KnownTypes => field ??= GetKnownTypes();

    public List<InferredField> Infer() => [.. evidence.Classes.Values.SelectMany(InferClass)];

    public List<MatchedField> InferMatches() => [.. evidence.Classes.Values.SelectMany(InferClassMatches)];

    public List<InferredBase> InferBases()
        => [.. evidence.Classes.Values.SelectMany(GetBases)
                                      .GroupBy(b => (b.ClassName, b.BaseName))
                                      .Select(g => g.MaxBy(b => b.InstanceCount)!)
                                      .OrderBy(b => b.ClassName, StringComparer.Ordinal)];

    public string? GetDeclaringClass(ClassEvidence item, int offset)
        => item.Slots.TryGetValue(offset / PointerSize * PointerSize, out var slot) ? GetDeclaringClass(slot, GetChain(item)) : null;

    public List<string> GetChain(ClassEvidence item)
    {
        if (!Chains.TryGetValue(item.ClassName, out var chain))
        {
            chain = item.Slots.TryGetValue(0, out var slot) && slot.Chains.Count > 0
                ? [.. slot.Chains.MaxBy(c => c.Value).Key.Split(EvidenceCollector.ChainSeparator)]
                : [];

            Chains[item.ClassName] = chain;
        }

        return chain;
    }

    private IEnumerable<InferredBase> GetBases(ClassEvidence item)
    {
        var chain = GetChain(item);

        for (var index = 1; index < chain.Count; index++)
        {
            yield return new InferredBase(chain[index], chain[index - 1], chain[..index], item.InstanceCount);
        }
    }

    private List<InferredField> InferClass(ClassEvidence item)
    {
        var fields = item.Slots.Values.Select(s => InferSlot(item, s)).OfType<InferredField>().ToList();

        var repeated = fields.GroupBy(f => f.Name).Where(g => g.Count() > 1).ToDictionary(g => g.Key, g => g.ToList());

        return [.. fields.Select(f => repeated.TryGetValue(f.Name, out var group) ? WithOrdinal(f, group.IndexOf(f) + 1) : f)];
    }

    private IEnumerable<MatchedField> InferClassMatches(ClassEvidence item)
    {
        var chain = GetChain(item);

        var offsets = item.Matches.Values
                          .GroupBy(m => (m.Offset, m.Name))
                          .Select(g => g.MinBy(m => m.Size)!)
                          .GroupBy(m => m.Offset)
                          .Select(g => GetOffsetMatches([.. g]))
                          .ToList();

        foreach (var group in offsets.GroupBy(o => o.Primary.Name))
        {
            var ordered = group.OrderBy(o => o.Primary.ChangedCount > 0).ThenBy(o => o.Primary.Offset).ToList();

            for (var index = 0; index < ordered.Count; index++)
            {
                yield return GetMatchedField(item, ordered[index], index, chain);
            }
        }
    }

    private static OffsetMatches GetOffsetMatches(List<MatchEvidence> matches)
    {
        var primary = matches.OrderByDescending(m => m.InstanceCount)
                             .ThenBy(m => m.ChangedCount > 0)
                             .ThenBy(m => m.Name, StringComparer.Ordinal)
                             .First();

        var others = matches.Where(m => m != primary).OrderBy(m => m.Name, StringComparer.Ordinal).ToList();

        var ambiguous = others.Where(m => m.Values.Overlaps(primary.Values)).ToList();

        return new OffsetMatches(primary, ambiguous, [.. others.Except(ambiguous)]);
    }

    private MatchedField GetMatchedField(ClassEvidence item, OffsetMatches matches, int index, List<string> chain)
    {
        var primary = matches.Primary;

        var name = index == 0 ? primary.Name : $"{primary.Name} {(index + 1).ToString(CultureInfo.InvariantCulture)}";

        var confidence = index == 0 && matches.Ambiguous.Count == 0 ? InferenceConfidence.High : InferenceConfidence.Medium;

        var declaredIn = item.Slots.TryGetValue(primary.Offset / PointerSize * PointerSize, out var slot)
            ? GetDeclaringClass(slot, chain)
            : null;

        var held = matches.Supporting.Prepend(primary).ToList();

        var writers = held.SelectMany(m => m.Writers)
                          .GroupBy(w => w.Key)
                          .OrderByDescending(g => g.Sum(w => w.Value))
                          .Select(g => g.Key)
                          .ToList();

        var size = primary.NarrowedCount > 0 ? KnownValueMatcher.NarrowSize : primary.Size;

        return new MatchedField(item.ClassName,
                                primary.Offset,
                                size,
                                primary.ValueType,
                                name,
                                confidence,
                                held.Sum(m => m.InstanceCount),
                                [.. held.SelectMany(m => m.Values).Distinct()],
                                [.. held.SelectMany(m => m.Sources).Distinct()],
                                writers,
                                GetMatchEvidence(matches),
                                declaredIn);
    }

    private static string GetMatchEvidence(OffsetMatches matches)
    {
        var primary = matches.Primary;

        var values = string.Join(Separator, primary.Values.Take(MaximumMatchSamples));

        var sources = string.Join(Separator, primary.Sources.Take(MaximumMatchSamples));

        var later = primary switch
        {
            { ValueType: KnownValueType.Text } => string.Empty,
            { ChangedCount: 0 } => $", {ConstantName}",
            _ => $", Then {string.Join(Separator, primary.LaterValues.Select(v => GetValueText(primary.ValueType, v)))}"
        };

        var upper = primary.UpperValues.Count > 0
            ? $", Next 4 Bytes Then {string.Join(Separator, primary.UpperValues.Select(v => v.ToString(CultureInfo.InvariantCulture)))}"
            : string.Empty;

        var supporting = matches.Supporting.Count > 0
            ? $", Also Holds {string.Join(Separator, matches.Supporting.Select(m => $"{m.Values.First()} As {m.Name}"))}"
            : string.Empty;

        var ambiguous = matches.Ambiguous.Count > 0
            ? $", Also Matches {string.Join(Separator, matches.Ambiguous.Select(m => m.Name))}"
            : string.Empty;

        return $"Holds {values} From {sources}{later}{upper}{supporting}{ambiguous}";
    }

    private static string GetValueText(KnownValueType valueType, ulong value) => valueType switch
    {
        KnownValueType.Page => KnownValue.GetPageText(value),
        KnownValueType.Double => BitConverter.UInt64BitsToDouble(value).ToString(CultureInfo.InvariantCulture),
        _ => value.ToString(CultureInfo.InvariantCulture)
    };

    private static InferredField WithOrdinal(InferredField field, int ordinal)
        => field with
        {
            Name = $"{field.Name} {ordinal.ToString(CultureInfo.InvariantCulture)}",
            Confidence = field.Confidence == InferenceConfidence.High ? InferenceConfidence.Medium : field.Confidence
        };

    private InferredField? InferSlot(ClassEvidence item, SlotEvidence slot)
    {
        var observed = slot.ValueTypeCounts.Where(k => k.Key != ObservedValueType.Null).ToList();

        if (observed.Count == 0)
        {
            return null;
        }

        var total = observed.Sum(k => k.Value);

        var (valueType, count) = observed.MaxBy(k => k.Value);

        var share = (double)count / total;

        var target = valueType switch
        {
            ObservedValueType.Object or ObservedValueType.VirtualTable => GetCommonClass(slot.Targets),
            ObservedValueType.List => GetCommonClass(slot.Elements),
            _ => null
        };

        var chain = GetChain(item);

        var face = slot.Interfaces.Count > 0 ? slot.Interfaces.MaxBy(i => i.Value).Key : null;

        if (valueType == ObservedValueType.VirtualTable && slot.Offset > 0 && face is null && target is not null && !chain.Contains(target))
        {
            valueType = ObservedValueType.Embedded;
        }

        var actor = GetActor(slot.Writers, definition.GetActedType);

        var reader = GetActor(slot.SoleReaders.Where(r => IsOwnFunction(item, chain, r.Key)), definition.GetReadType);

        var (name, isReadName) = GetFieldName(item, slot, valueType, target, face, chain, actor, reader);

        var confidence = share < Agreement
            ? InferenceConfidence.Low
            : slot.InstanceCount >= ConfidentInstances
              && valueType is not (ObservedValueType.Number or ObservedValueType.Block or ObservedValueType.Address)
                ? InferenceConfidence.High
                : InferenceConfidence.Medium;

        var writers = slot.Writers.OrderByDescending(w => w.Value).Select(w => w.Key).ToList();

        return new InferredField(item.ClassName,
                                 slot.Offset,
                                 valueType,
                                 target,
                                 name,
                                 confidence,
                                 slot.InstanceCount,
                                 writers,
                                 GetEvidence(valueType, slot, observed)
                                 + GetActorEvidence(actor, NamedFromText)
                                 + (isReadName ? GetActorEvidence(reader, NamedFromReadText) : string.Empty),
                                 face,
                                 GetDeclaringClass(slot, chain));
    }

    private static string? GetDeclaringClass(SlotEvidence slot, List<string> chain)
    {
        if (slot.FirstWriters.Count == 0)
        {
            return null;
        }

        var parts = slot.FirstWriters.MaxBy(w => w.Value).Key.Split(ScopeSeparator);

        return parts.Length >= 2 && GetStructureName(parts[^2]) == GetStructureName(parts[^1]) && chain.Contains(parts[^2])
            ? parts[^2]
            : null;
    }

    private string GetInterfaceName(string name, string face)
    {
        var words = definition.GetDisplayName(face);

        return words.StartsWith(name, StringComparison.Ordinal) ? words : $"{name} {words}";
    }

    private Dictionary<string, string> GetKnownTypes()
        => evidence.Classes.Keys
                   .Concat(evidence.Layout.GetStructureNames())
                   .Select(GetStructureName)
                   .Distinct()
                   .GroupBy(c => definition.GetDisplayName(c).Replace(" ", string.Empty, StringComparison.Ordinal))
                   .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

    private static (string Function, string Type)? GetActor(IEnumerable<KeyValuePair<string, int>> functions,
                                                            Func<string, string?> getType)
        => functions.OrderByDescending(f => f.Value)
                    .Select(f => f.Key)
                    .Where(f => !IsLifetimeFunction(f))
                    .Select(f => getType(f) is { Length: > 0 } type ? (f, type) : ((string, string)?)null)
                    .FirstOrDefault(a => a is not null);

    private (string Name, bool IsRead) GetFieldName(ClassEvidence item,
                                                    SlotEvidence slot,
                                                    ObservedValueType valueType,
                                                    string? target,
                                                    string? face,
                                                    List<string> chain,
                                                    (string Function, string Type)? actor,
                                                    (string Function, string Type)? reader)
    {
        if (face is not null && valueType == ObservedValueType.Object && slot.TargetOffsets.Any(o => o > 0))
        {
            return (GetInterfaceName(GetName(valueType, target, slot), face), false);
        }

        if (valueType is not (ObservedValueType.Number or ObservedValueType.Address or ObservedValueType.Block or ObservedValueType.Code))
        {
            return valueType switch
            {
                ObservedValueType.Self when actor is { } found => (found.Type, false),
                ObservedValueType.Self or ObservedValueType.Text when reader is { } found => (found.Type, true),
                _ => (GetName(valueType, target, slot, face), false)
            };
        }

        var owner = GetWriterClass(slot);

        if (owner is not null && !IsOwnClass(item, chain, owner))
        {
            return (GetSlotName(owner), false);
        }

        if (actor is { } writer)
        {
            return (writer.Type, false);
        }

        if (reader is { } read)
        {
            return (read.Type, true);
        }

        return (owner is null ? GetName(valueType, target, slot, face) : GetSlotName(owner), false);
    }

    private static string? GetWriterClass(SlotEvidence slot)
    {
        var writers = slot.Writers.OrderByDescending(w => w.Value)
                                  .Select(w => w.Key.Split(ScopeSeparator))
                                  .Where(p => p.Length >= 2)
                                  .ToList();

        return (writers.FirstOrDefault(p => !IsLifetimeFunction(string.Join(ScopeSeparator, p))) ?? writers.FirstOrDefault())?[^2];
    }

    private string GetSlotName(string owner) => $"{definition.GetDisplayName(owner)} {SlotName}";

    private static bool IsOwnFunction(ClassEvidence item, List<string> chain, string function)
        => function.Split(ScopeSeparator) is { Length: >= 2 } parts && IsOwnClass(item, chain, parts[^2]);

    private static bool IsOwnClass(ClassEvidence item, List<string> chain, string className)
        => chain.Contains(className) || GetStructureName(className) == GetStructureName(item.ClassName);

    private string GetActorEvidence((string Function, string Type)? actor, string source)
    {
        if (actor is not { } found)
        {
            return string.Empty;
        }

        var hint = KnownTypes.GetValueOrDefault(found.Type.Replace(" ", string.Empty, StringComparison.Ordinal));

        return hint is null ? $" {source} {found.Function}" : $" {source} {found.Function}, Type Hint {hint}";
    }

    private static bool IsLifetimeFunction(string function)
    {
        var parts = function.Split(ScopeSeparator);

        return parts.Length >= 2
               && GetStructureName(parts[^1]).TrimStart(DestructorMark) == GetStructureName(parts[^2]);
    }

    private string GetName(ObservedValueType valueType, string? target, SlotEvidence slot, string? face = null) => valueType switch
    {
        ObservedValueType.VirtualTable when slot.Offset == 0 => VirtualTableName,
        ObservedValueType.VirtualTable => face is null ? InterfaceName : $"{definition.GetDisplayName(face)} {InterfaceName}",
        ObservedValueType.Embedded when target is not null
            => definition.GetName(GetClassChain(target)) ?? definition.GetDisplayName(target),
        ObservedValueType.Object when target is not null => definition.GetName(GetClassChain(target)) ?? definition.GetDisplayName(target),
        ObservedValueType.List when target is not null
            => definition.GetListName(GetClassChain(target)) ?? $"{definition.GetDisplayName(target)} {ListName}",
        ObservedValueType.List => ListName,
        ObservedValueType.Text => TextName,
        ObservedValueType.Code => FunctionName,
        ObservedValueType.Number => NumberName,
        ObservedValueType.Self when slot.TargetOffsets.All(o => o == slot.Offset || o == slot.Offset - PointerSize) => LinkName,
        ObservedValueType.Self => SelfName,
        ObservedValueType.Owner => OwnerName,
        ObservedValueType.Address => AddressName,
        _ => BlockName
    };

    private IEnumerable<string> GetClassChain(string className)
        => new[] { className, GetStructureName(className) }.Concat(evidence.Layout.GetClassNames(GetStructureName(className)))
                                                         .Distinct();

    private string? GetCommonClass(Dictionary<string, int> counts)
    {
        if (counts.Count <= 1)
        {
            return counts.Keys.FirstOrDefault();
        }

        var structures = counts.Keys.Select(GetStructureName).ToList();

        var layout = evidence.Layout;

        if (layout.GetClassNames(structures[0]).FirstOrDefault(c => structures.TrueForAll(s => layout.IsClass(s, c))) is { } shared)
        {
            return shared;
        }

        var (top, count) = counts.MaxBy(c => c.Value);

        if ((double)count / counts.Values.Sum() >= Dominance)
        {
            return top;
        }

        return GetFamily(structures);
    }

    private string? GetFamily(List<string> structures)
    {
        var prefix = structures.Aggregate((a, b) => a[..a.Zip(b).TakeWhile(p => p.First == p.Second).Count()]);

        for (var length = prefix.Length; length >= MinimumFamilyLength; length--)
        {
            if (evidence.Layout.GetClassNames(prefix[..length]).Count > 0)
            {
                return prefix[..length];
            }
        }

        return null;
    }

    private static string GetEvidence(ObservedValueType valueType, SlotEvidence slot, List<KeyValuePair<ObservedValueType, int>> observed)
    {
        var detail = valueType switch
        {
            ObservedValueType.Object or ObservedValueType.VirtualTable or ObservedValueType.Embedded => Describe(slot.Targets)
                                                          + (slot.TargetOffsets.Any(o => o != 0)
                                                              ? $" Into {string.Join(Separator, slot.TargetOffsets.Select(Hex))}"
                                                              : string.Empty),
            ObservedValueType.List => Describe(slot.Elements),
            ObservedValueType.Text => string.Join(Separator, slot.Texts.Select(t => $"'{t}'")),
            ObservedValueType.Number or ObservedValueType.Address => string.Join(Separator, slot.Numbers.Select(n => $"0x{n:X}")),
            ObservedValueType.Self or ObservedValueType.Owner => $"Into {string.Join(Separator, slot.TargetOffsets.Select(Hex))}",
            ObservedValueType.Block when slot.Followed.Count > 0
                => $"{string.Join(Separator, slot.Sites)} -> {string.Join(Separator, slot.Followed)}",
            ObservedValueType.Block => string.Join(Separator, slot.Sites),
            _ => string.Empty
        };

        return observed.Count > 1
            ? $"{detail} ({string.Join(Separator, observed.Select(k => $"{k.Key.GetDescription()} {k.Value}"))})"
            : detail;
    }

    private static string Describe(Dictionary<string, int> counts)
        => string.Join(Separator, counts.OrderByDescending(c => c.Value).Select(c => counts.Count > 1 ? $"{c.Key} {c.Value}" : c.Key));

    private static string Hex(int value) => $"+0x{value:X}";

    private sealed record OffsetMatches(MatchEvidence Primary, List<MatchEvidence> Ambiguous, List<MatchEvidence> Supporting);
}
