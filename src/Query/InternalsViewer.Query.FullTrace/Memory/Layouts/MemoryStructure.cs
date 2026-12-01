using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.Memory.Layouts;

public sealed class MemoryStructure(string name)
{
    public string Name { get; } = name;

    public string? Base { get; internal set; }

    public int Size { get; internal set; }

    public IReadOnlyList<MemoryField> Fields => MergedList ?? FieldList;

    public bool HasUserFields => MergedList is not null;

    private List<MemoryField> FieldList { get; } = [];

    private List<MemoryField>? MergedList { get; set; }

    private Dictionary<int, (MemoryField Field, int Count)> UserFields { get; } = [];

    private Dictionary<string, List<MemoryField>> Rows { get; } = [];

    private Dictionary<string, List<MemoryField>> Elements { get; } = [];

    private Dictionary<string, int> Values { get; } = [];

    public MemoryField Get(string fieldName)
        => Rows.TryGetValue(fieldName, out var rows) && rows.Count == 1
            ? rows[0]
            : throw new InvalidDataException(rows is null
                                                 ? $"{Name} has no {fieldName} field"
                                                 : $"{Name} has more than one {fieldName} field");

    public MemoryField? Find(string fieldName) => Rows.TryGetValue(fieldName, out var rows) && rows.Count == 1 ? rows[0] : null;

    public IReadOnlyList<MemoryField> GetAll(string fieldName)
        => Elements.TryGetValue(fieldName, out var elements) ? elements : throw new InvalidDataException($"{Name} has no {fieldName} field");

    public int GetValue(string valueName)
        => Values.TryGetValue(valueName, out var value) ? value : throw new InvalidDataException($"{Name} has no {valueName} value");

    internal void Add(MemoryField field, int count)
    {
        AddTo(Rows, field.Name, field);

        foreach (var element in GetElements(field, count))
        {
            FieldList.Add(element);

            AddTo(Elements, field.Name, element);
        }
    }

    internal void SetUserField(MemoryField field, int count)
    {
        lock (UserFields)
        {
            UserFields[field.Offset] = (field, count);

            var elements = UserFields.Values.SelectMany(u => GetElements(u.Field, u.Count)).ToList();

            var offsets = elements.Select(e => e.Offset).ToHashSet();

            MergedList = [.. FieldList.Where(f => !offsets.Contains(f.Offset)).Concat(elements).OrderBy(f => f.Offset)];
        }
    }

    internal void AddValue(string valueName, int value) => Values[valueName] = value;

    internal bool SetCondition(string fieldName, string condition)
    {
        if (!Elements.TryGetValue(fieldName, out var elements) || !Rows.ContainsKey(condition))
        {
            return false;
        }

        for (var index = 0; index < FieldList.Count; index++)
        {
            if (elements.Contains(FieldList[index]))
            {
                FieldList[index] = FieldList[index] with { Condition = condition };
            }
        }

        Rows[fieldName] = [.. Rows[fieldName].Select(f => f with { Condition = condition })];

        Elements[fieldName] = [.. elements.Select(f => f with { Condition = condition })];

        return true;
    }

    private static IEnumerable<MemoryField> GetElements(MemoryField field, int count)
        => count == 1
            ? [field]
            : Enumerable.Range(0, count).Select(i => field with { Name = $"{field.Name} {i}", Offset = field.Offset + i * field.Length });

    private static void AddTo(Dictionary<string, List<MemoryField>> lookup, string key, MemoryField field)
    {
        if (!lookup.TryGetValue(key, out var fields))
        {
            fields = [];

            lookup[key] = fields;
        }

        fields.Add(field);
    }
}
