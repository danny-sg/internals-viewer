using InternalsViewer.Query.FullTrace.Symbols.Enums;

namespace InternalsViewer.Query.FullTrace.Symbols;

public sealed record PrimitiveType(string Name, int Size, PrimitiveValueType ValueType, bool IsCharacter = false)
{
    public bool IsInteger => ValueType is PrimitiveValueType.SignedInteger or PrimitiveValueType.UnsignedInteger;
}
