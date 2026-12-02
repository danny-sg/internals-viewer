using InternalsViewer.Query.FullTrace.Memory.Address;
using InternalsViewer.Query.FullTrace.Memory.MemoryObject;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Calls;
using InternalsViewer.Query.FullTrace.Iterators;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Helpers.Trace;
using InternalsViewer.UI.App.Models.Query.Trace.Calls.Arguments;
using InternalsViewer.UI.App.Models.Query.Trace.Calls.Signatures;
using InternalsViewer.UI.App.Models.Query.Trace.Calls.Stack;
using InternalsViewer.UI.App.Models.Query.Trace.Calls.Values;
using InternalsViewer.Query.FullTrace.Calls.Values;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Attribution;
using InternalsViewer.Query.FullTrace.Memory.History.Labels;
using InternalsViewer.Query.FullTrace.Memory.History.Values;
using InternalsViewer.Query.FullTrace.Symbols.Signatures.Enums;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Calls;

public sealed class CallStoreLookup(TraceCallStore store,
                                    CallTree? tree,
                                    IReadOnlyDictionary<ulong, IteratorTarget> iterators,
                                    HoBtAccessMap hobtAccess,
                                    AddressMap addressMap,
                                    MemoryHistoryStore memoryHistory,
                                    TraceBufferPool bufferPool,
                                    Func<int, string?> getContentLabel,
                                    Func<ulong, string?> getModuleLabel,
                                    Func<ulong, TracePosition, string?> getInterfaceName,
                                    MemoryObjectMap memoryObjects,
                                    StorageIdMap storageIds,
                                    Func<int, string?> getAllocationName,
                                    SymbolsViewModel symbols) : ITraceSignatureSource
{
    private const string ThisType = "this";

    public TraceCallStore Store { get; } = store;

    private Dictionary<ulong, Task<ResolvedSignature?>> Signatures { get; } = [];

    private TraceReferenceFinder References
        => field ??= new(Store, tree, iterators, hobtAccess, addressMap, memoryObjects, storageIds, this);

    public IteratorTarget? GetIterator(ulong value) => iterators.GetValueOrDefault(value);

    public CallTreeFrame? GetFrame(TraceValueUse use) => References.GetFrame(use);

    public StorageId? GetStorageId(ArgumentSlot slot, ulong value, TraceArgumentCall call)
    {
        if (slot.IsHoBtId)
        {
            return storageIds.GetHoBt(value);
        }

        if (ArgumentValue.GetHoBtId(slot.Type, value) is { } hobtId)
        {
            return storageIds.GetHoBt(hobtId);
        }

        if (slot.Type == ThisType || ArgumentValue.IsPointer(slot.Type))
        {
            return hobtAccess.GetHoBtId(value, call.FromPosition) is { } accessed ? storageIds.GetHoBt(accessed) : null;
        }

        return ArgumentValue.IsAddressSized(slot.Type) ? storageIds.GetStorageId(value) : null;
    }

    public ValueDescription? Describe(ArgumentSlot slot, ulong value, TraceArgumentCall call)
    {
        var isPointer = slot.Type == ThisType || ArgumentValue.IsPointer(slot.Type);

        var isAddress = value != 0 && (isPointer || ArgumentValue.IsAddressSized(slot.Type));

        var entry = isAddress ? addressMap.GetEntry(value, GetPosition(slot, call)) : null;

        var isObject = isPointer || entry is not null;

        var containing = isPointer && value != 0 && entry is null ? GetContaining(value, GetPosition(slot, call)) : null;

        if (GetStorageId(slot, value, call) is { } storageId)
        {
            return new ValueDescription(storageId.Name, isPointer ? null : storageId.TypeName) { Origin = entry };
        }

        if (!isObject)
        {
            return null;
        }

        var className = entry?.VtableClassName ?? entry?.ClassName;

        if (GetIterator(value) is { } iterator)
        {
            return new ValueDescription(TraceReferenceFinder.GetIteratorName(iterator), className) { Origin = entry };
        }

        var address = $"0x{value:X}";

        if (className is not null)
        {
            return new ValueDescription(address, TextLabel.Shorten(className)) { Origin = entry };
        }

        if (isPointer && GetContentLabel(value, GetPosition(slot, call)) is { } content)
        {
            return new ValueDescription(address, content) { Origin = entry };
        }

        if (containing is ({ } inside, var offset) && GetContainerName(inside, GetPosition(slot, call)) is { } container)
        {
            var type = getInterfaceName(inside.Address + offset, GetPosition(slot, call)) is { } interfaceName
                ? $"{TextLabel.Shorten(container)}.{interfaceName}"
                : TextLabel.Shorten(container);

            return new ValueDescription($"0x{inside.Address:X} + 0x{offset:X}", type) { Origin = inside };
        }

        if (slot.Type == ThisType || value == 0)
        {
            return entry is null ? null : new ValueDescription(address) { Origin = entry };
        }

        if (ArgumentValue.GetPointeeClass(slot.Type) is { } declared)
        {
            return new ValueDescription(address, declared) { Origin = entry };
        }

        if (GetAllocationType(value, GetPosition(slot, call)) is { } allocated)
        {
            return new ValueDescription(address, allocated) { Origin = entry };
        }

        if (GetPointerArrayLabel(value, GetPosition(slot, call)) is { } pointers)
        {
            return new ValueDescription(address, pointers) { Origin = entry };
        }

        if ((entry?.Site ?? entry?.Allocator) is { } allocation)
        {
            return new ValueDescription(address, allocation) { Origin = entry };
        }

        return DescribeStackObject(value, GetPosition(slot, call))
               ?? DescribeMemoryObject(value, GetPosition(slot, call))
               ?? (getModuleLabel(value) is { } module ? new ValueDescription(address, module) : null);
    }

    public async Task<CallSignature?> GetSignatureAsync(CallTreeNode node, int callIndex)
    {
        if (node.Frame is not { } frame || CallsOf(node) is not { } calls || callIndex < 0 || callIndex >= calls.Count)
        {
            return null;
        }

        var layout = await GetLayoutAsync(frame);

        var function = FunctionName(frame, frame.Address);

        return await Task.Run(() =>
        {
            var logged = calls[callIndex];

            return new CallSignature(ArgumentRowBuilder.GetSignature(function,
                                                                  layout,
                                                                  logged,
                                                                  Describe,
                                                                  includeReturn: false,
                                                                  includeTypes: true,
                                                                  showThisAddress: false),
                                     ArgumentRowBuilder.ThisOf(layout, logged, Describe),
                                     ArgumentRowBuilder.ReturnOf(layout, logged, Describe, includeType: true));
        });
    }

    public (TracePosition FromPosition, TracePosition ToPosition) GetPositions(CallTreeNode node, int callIndex)
        => CallsOf(node) is { } calls && callIndex >= 0 && callIndex < calls.Count
            ? (calls.GetFromPosition(callIndex), calls.GetToPosition(callIndex))
            : (TracePosition.Unknown, TracePosition.Unknown);

    public CallReference? GetOrigin(AddressMapEntry origin)
        => Store.GetNode(origin.ReplayNodeIndex) is { Frame: not null } node && CallsOf(node) is { } calls
            ? new CallReference(node, origin.CallIndex < calls.Count ? origin.CallIndex : -1)
            : null;

    public Task<ResolvedSignature?> ResolveAsync(CallTreeFrame frame)
    {
        if (!Signatures.TryGetValue(frame.Address, out var resolved))
        {
            resolved = ResolveSignatureAsync(frame);

            Signatures[frame.Address] = resolved;
        }

        return resolved;
    }

    public async Task<ArgumentLayout?> GetLayoutAsync(CallTreeFrame frame) => (await ResolveAsync(frame))?.Layout;

    public async Task<FunctionType?> GetFunctionTypeAsync(CallTreeFrame frame)
        => (await symbols.ResolveFrameSymbolAsync(frame))?.FunctionType;

    public Task<TraceValueReferenceResult> FindReferencesAsync(ulong value, CancellationToken cancellationToken)
        => References.FindAsync(value, cancellationToken);

    public async Task<ValueReferences> GetReferencesAsync(ulong value, CancellationToken cancellationToken)
    {
        var found = await FindReferencesAsync(value, cancellationToken);

        return new ValueReferences(found.Type, found.Iterator, [.. found.Groups.Select(g => ValueUseGroup.Create(g, value, GetFrame))]);
    }

    public Task<List<TraceValueCall>> FindCallsAsync(ValueUseRow row, CancellationToken cancellationToken)
        => References.GetCallsAsync(row.Use, row.Value, cancellationToken);

    public async Task<List<ValueCallRow>> CallRowsAsync(TraceValueUse use,
                                                                 IReadOnlyList<TraceValueCall> valueCalls,
                                                                 int from,
                                                                 int count,
                                                                 CancellationToken cancellationToken)
    {
        if (Store.GetCallList(use.FunctionAddress, use.InstanceAddress) is not { } calls)
        {
            return [];
        }

        var frame = GetFrame(use);

        var layout = frame is null ? null : await GetLayoutAsync(frame);

        var function = FunctionName(frame, use.FunctionAddress);

        var end = Math.Min(from + count, valueCalls.Count);

        return await Task.Run<List<ValueCallRow>>(
            () => [.. Enumerable.Range(from, Math.Max(0, end - from)).Select(i => GetCallRow(valueCalls[i], use, function, layout, calls))],
            cancellationToken);
    }

    private TraceCallList? CallsOf(CallTreeNode node)
        => node.Frame is { } frame ? Store.GetCallList(frame.Address, frame.InstanceAddress) : null;

    private static string FunctionName(CallTreeFrame? frame, ulong address)
    {
        if (frame?.Function is { MethodName: { Length: > 0 } method } resolved)
        {
            return resolved.ClassName is { Length: > 0 } className ? $"{className}::{method}" : method;
        }

        return frame is null ? $"0x{address:X}" : frame.QualifiedName;
    }

    private static TracePosition GetPosition(ArgumentSlot slot, TraceArgumentCall call)
        => slot.Index == ArgumentLayout.ReturnArgumentSlot ? call.ToPosition : call.FromPosition;

    private ValueDescription? DescribeStackObject(ulong value, TracePosition position)
    {
        if (memoryHistory.GetBlock(value, position) is not (>= 0 and var index)
            || memoryHistory.Blocks[index] is not { IsStack: true } block
            || Store.GetNode(block.ReplayNodeIndex)?.Frame is not { } frame)
        {
            return null;
        }

        var text = value == block.Address ? $"0x{value:X}" : $"0x{block.Address:X} + 0x{value - block.Address:X}";

        return new ValueDescription(text, FunctionName(frame, frame.Address)) { IsLocal = true };
    }

    private ValueDescription? DescribeMemoryObject(ulong value, TracePosition position)
        => memoryObjects.GetOwner(value, position) is { } owner
           && (owner.Name ?? addressMap.GetEntry(owner.Address, position)?.ClassName) is { } memoryObject
            ? new ValueDescription(owner.GetText(value), memoryObject)
            : null;

    private string? GetAllocationType(ulong value, TracePosition position)
        => memoryHistory.GetBlock(value, position) is >= 0 and var block
           && memoryHistory.Blocks[block] is { IsStack: false } item
           && item.Address == value
            ? getAllocationName(item.ReplayNodeIndex) ?? AllocationTypeReader.GetLabel(Store, item.ReplayNodeIndex, item.Size)
            : null;

    private string GetTargetName(MemoryHistoryPointer pointer, TracePosition position)
    {
        if (pointer.Page is { } page)
        {
            return $"Page {page.Page}";
        }

        if (IteratorText.GetDetail(GetIterator(pointer.Value)) is { } iterator)
        {
            return iterator;
        }

        var entry = addressMap.GetEntry(pointer.Value, position);

        if ((entry?.VtableClassName ?? entry?.ClassName ?? GetContentLabel(pointer.Value, position)) is { } className)
        {
            return TextLabel.Shorten(className);
        }

        if (GetContaining(pointer.Value, position) is ({ } inside, var offset) && GetContainerName(inside, position) is { } container)
        {
            return TextLabel.GetFieldText(TextLabel.Shorten(container),
                                          getInterfaceName(pointer.Value, position)
                                          ?? memoryHistory.Layout.GetFieldPath(container, (int)offset),
                                          (long)offset);
        }

        return entry?.Site ?? $"0x{pointer.Value:X}";
    }

    private string? GetPointerArrayLabel(ulong value, TracePosition position)
    {
        if (memoryHistory.GetBlock(value, position) is >= 0 and var block
            && memoryHistory.Blocks[block] is { IsStack: false } item
            && item.Address == value)
        {
            return MemoryHistoryPointerReader.ReadLastArray(memoryHistory, bufferPool, block) is { } last
                ? PointerArrayText.GetLabel([.. last.Pointers.Select(p => GetTargetName(p, last.Position))],
                                            item.Size != MemoryHistoryPointerReader.PointerSize)
                : null;
        }

        return MemoryHistoryPointerReader.ReadArray(memoryHistory, bufferPool, value, position) is { } array
            ? PointerArrayText.GetLabel([.. array.Select(p => GetTargetName(p, position))], array.Count > 1)
            : null;
    }

    private string? GetContentLabel(ulong value, TracePosition position)
        => memoryHistory.GetBlock(value, position) is >= 0 and var block
           && memoryHistory.Blocks[block] is { IsStack: false } item
           && item.Address == value
            ? getContentLabel(block)
            : null;

    private string? GetContainerName(AddressMapEntry inside, TracePosition position)
        => inside.VtableClassName
           ?? inside.ClassName
           ?? GetContentLabel(inside.Address, position)
           ?? TraceReferenceFinder.GetAllocationName(inside);

    private (AddressMapEntry Entry, ulong Offset)? GetContaining(ulong value, TracePosition position)
    {
        var containing = addressMap.GetContaining(value, position);

        if (memoryHistory.GetBlock(value, position) is not (>= 0 and var block)
            || memoryHistory.Blocks[block] is not { IsStack: false } live)
        {
            return containing;
        }

        if (containing is ({ } inside, _) && inside.Address > live.Address && inside.FromPosition >= live.FromPosition)
        {
            return containing;
        }

        if (value != live.Address && addressMap.GetEntry(live.Address, position) is { } entry)
        {
            return (entry, value - live.Address);
        }

        return containing is ({ } outer, _) && outer.Address <= live.Address ? containing : null;
    }

    private ValueCallRow GetCallRow(TraceValueCall valueCall,
                                    TraceValueUse use,
                                    string function,
                                    ArgumentLayout? layout,
                                    TraceCallList calls)
        => new(valueCall, use, ArgumentRowBuilder.GetSignature(function, layout, calls[valueCall.CallIndex], Describe, includeTypes: true));

    private async Task<ResolvedSignature?> ResolveSignatureAsync(CallTreeFrame frame)
    {
        if (await symbols.ResolveFrameSymbolAsync(frame) is not { Parsed: { } parsed } symbol)
        {
            return null;
        }

        var layout = KnownParameterLookup.Apply(ArgumentLayout.GetLayout(parsed), frame.Function?.ClassName, frame.Function?.MethodName);

        return new ResolvedSignature(parsed, symbol.Signature, layout);
    }
}
