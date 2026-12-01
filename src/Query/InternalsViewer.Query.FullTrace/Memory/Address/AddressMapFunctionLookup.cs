using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.Query.Events.Parsing;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Arguments.Enums;
using InternalsViewer.Query.FullTrace.Memory.Address.Enums;
using InternalsViewer.Query.FullTrace.Symbols.Signatures.Enums;

namespace InternalsViewer.Query.FullTrace.Memory.Address;

/// <summary>
/// Resolves functions that contribute to the memory map by declaring, constructing or visiting class instances
/// </summary>
/// <remarks>
/// A function contributes to the memory map in one of three ways, derived from its decorated name:
///
/// - Constructed
///     Member function whose decorated name starts with ??0 (a constructor). The address in RCX (this) is a new instance of the class.
/// 
/// - Visited
///     Any other member function. The address in RCX is an existing instance of the class.
///
/// - Declared
///     A non-member function that takes or returns class pointers. Each pointer argument/return associates an address with a class.
///     Member functions can also carry declared classes for their class pointer arguments in addition to their operation.
/// 
/// GetDeclared maps register passed class pointer arguments (and a class pointer return value in RAX) to their argument slot index and
/// class name, skipping the hidden return buffer slot.
/// </remarks>
internal static class AddressMapFunctionLookup
{
    internal static DeclaredClass[] GetDeclared(ArgumentLayout layout, StringInternPool? strings = null)
    {
        List<DeclaredClass>? declared = null;

        var slots = layout.Slots;

        for (var index = 0; index < slots.Count; index++)
        {
            var slot = slots[index];

            if (slot.Location == ArgumentLocation.Register
                && slot.Name != ArgumentLayout.ReturnBuffer
                && ArgumentValue.GetPointeeClass(slot.Type, strings) is { } className)
            {
                (declared ??= []).Add(new DeclaredClass(slot.Index, className));
            }
        }

        if (layout.ReturnType is { } returnType && ArgumentValue.GetPointeeClass(returnType, strings) is { } returned)
        {
            (declared ??= []).Add(new DeclaredClass(ArgumentLayout.ReturnArgumentSlot, returned));
        }

        return declared is null ? [] : [.. declared];
    }

    internal static int[] GetPointers(ArgumentLayout layout)
    {
        List<int>? pointers = null;

        var slots = layout.Slots;

        for (var index = 0; index < slots.Count; index++)
        {
            var slot = slots[index];

            if (slot.Location is ArgumentLocation.Register or ArgumentLocation.Stack
                && slot.Index < ArgumentLayout.CapturedSlotCount
                && slot.Name != ArgumentLayout.ReturnBuffer
                && ArgumentValue.IsPointer(slot.Type)
                && !ArgumentValue.IsClassPointer(slot.Type))
            {
                (pointers ??= []).Add(slot.Index);
            }
        }

        return pointers is null ? [] : [.. pointers];
    }

    internal static AddressMapFunction? GetFunction(SymbolTable.Reader symbol, ArgumentLayout? layout, StringInternPool classes)
    {
        DeclaredClass[] declared = [];

        int[] pointers = [];

        if (layout is not null && !symbol.HasFoldedParameters)
        {
            declared = GetDeclared(layout, classes);

            pointers = GetPointers(layout);
        }

        var operation = symbol.FunctionType == FunctionType.Member
                         ? symbol.IsConstructor
                             ? AddressMapOperation.Constructed
                             : AddressMapOperation.Visited
                         : AddressMapOperation.Declared;

        if (operation == AddressMapOperation.Constructed && symbol.HasFoldedName)
        {
            operation = AddressMapOperation.Visited;
        }
        else if (operation == AddressMapOperation.Visited && symbol.HasFoldedClass)
        {
            operation = AddressMapOperation.Declared;

            declared = [.. declared.Where(d => d.ArgumentSlot != ArgumentLayout.ReturnArgumentSlot)];
        }

        return operation != AddressMapOperation.Declared || declared.Length > 0 || pointers.Length > 0
            ? new AddressMapFunction(symbol.Rva, operation) { DeclaredClasses = declared, Pointers = pointers }
            : null;
    }
}
