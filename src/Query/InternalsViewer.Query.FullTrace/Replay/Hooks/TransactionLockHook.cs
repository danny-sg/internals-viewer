using InternalsViewer.Query.FullTrace.Helpers;
using InternalsViewer.Query.FullTrace.Memory;
using InternalsViewer.Query.FullTrace.Memory.Allocation;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Replay.Hooks.Enums;
using InternalsViewer.Query.FullTrace.Replay.Hooks.Interfaces;

namespace InternalsViewer.Query.FullTrace.Replay.Hooks;

/// <summary>
/// Hook to capture locks
/// </summary>
/// <remarks>
///
/// </remarks>
internal sealed class TransactionLockHook(AddressTable<PoolFunction> functions, Func<string, int> getSize) : ITraceHook
{
    private const int RequestArgument = 0;

    private const int OwnerArgument = 0;

    public IEnumerable<TraceHookFunction> Functions
        => functions.Where(f => f.Value.Source is PoolAddressSource.TransactionLock or PoolAddressSource.LockRelease)
                    .Select(f => new TraceHookFunction(f.Key, TraceHookEvents.Entry | TraceHookEvents.Return));

    private Dictionary<(uint Thread, ulong Id), CallStart> Starts { get; } = [];

    private Dictionary<(uint Thread, ulong Id), ReleaseStart> Releases { get; } = [];

    private List<MemoryBlock> Owners { get; } = [];

    private List<MemoryBlock> Locks { get; } = [];

    private Dictionary<ulong, int> OpenOwners { get; } = [];

    private Dictionary<ulong, int> OpenLocks { get; } = [];

    public MemoryBlock[] GetOwners() => [.. Owners];

    public MemoryBlock[] GetLocks() => [.. Locks];

    public void OnEntry(in TraceHookCall call, ITraceReplay replay)
    {
        if (replay.Layout.TransactionLock is not { } layout || !functions.TryGetValue(call.FunctionAddress, out var function))
        {
            return;
        }

        if (function.Source == PoolAddressSource.LockRelease)
        {
            StartRelease(call, layout, replay);

            return;
        }

        if (call.Arguments.Length <= RequestArgument
            || !replay.TryRead(call.Arguments[RequestArgument], layout.TransactionField, out ulong transaction)
            || transaction < TraceAddress.MinimumAddress)
        {
            return;
        }

        ulong? last = replay.TryRead(transaction, layout.LastLockOwnerField, out ulong value) ? value : null;

        Starts[(call.Thread, call.CallId)] = new CallStart(call.Position, transaction, last);
    }

    public void OnAbandoned(in TraceHookCall call)
    {
        Starts.Remove((call.Thread, call.CallId));

        Releases.Remove((call.Thread, call.CallId));
    }

    public void OnReturn(in TraceHookCall call, ITraceReplay replay)
    {
        if (replay.Layout.TransactionLock is not { } layout)
        {
            return;
        }

        if (Releases.Remove((call.Thread, call.CallId), out var release))
        {
            EndRelease(release, call.Position, layout, replay);

            return;
        }

        if (!Starts.Remove((call.Thread, call.CallId), out var start)
            || !replay.TryRead(start.Transaction, layout.LastLockOwnerField, out ulong last)
            || last == start.LastLockOwner
            || last < TraceAddress.MinimumAddress
            || !functions.TryGetValue(call.FunctionAddress, out var function))
        {
            return;
        }

        var size = getSize(function.BlockType);

        if (size > 0)
        {
            var owner = last - (ulong)layout.NextTransactionLockField.Offset;

            OpenOwners[owner] = Owners.Count;

            Owners.Add(new MemoryBlock(owner, (ulong)size, call.Thread, start.Position, TracePosition.Unknown));

            AddCreatedLock(owner, call.Thread, start.Position, layout, replay);
        }
    }

    private void AddCreatedLock(ulong owner,
                                uint thread,
                                TracePosition position,
                                EngineLayout.TransactionLockLayout layout,
                                ITraceReplay replay)
    {
        if (!replay.TryRead(owner, layout.LockField, out ulong address)
            || address < TraceAddress.MinimumAddress
            || !replay.TryRead(address, layout.GrantedOwnerField, out ulong grantedOwner)
            || grantedOwner != owner)
        {
            return;
        }

        var size = getSize(layout.LockClassName);

        if (size > 0)
        {
            OpenLocks[address] = Locks.Count;

            Locks.Add(new MemoryBlock(address, (ulong)size, thread, position, TracePosition.Unknown));
        }
    }

    private void StartRelease(in TraceHookCall call, EngineLayout.TransactionLockLayout layout, ITraceReplay replay)
    {
        if (call.Arguments.Length <= OwnerArgument)
        {
            return;
        }

        var owner = call.Arguments[OwnerArgument];

        ulong? lockAddress = replay.TryRead(owner, layout.LockField, out ulong value) ? value : null;

        Releases[(call.Thread, call.CallId)] = new ReleaseStart(owner, lockAddress);
    }

    private void EndRelease(ReleaseStart release, TracePosition position, EngineLayout.TransactionLockLayout layout, ITraceReplay replay)
    {
        End(Owners, OpenOwners, release.Owner, position);

        if (release.Lock is { } lockAddress
            && replay.TryRead(lockAddress, layout.GrantedOwnerField, out ulong grantedOwner)
            && grantedOwner == 0)
        {
            End(Locks, OpenLocks, lockAddress, position);
        }
    }

    private static void End(List<MemoryBlock> blocks, Dictionary<ulong, int> open, ulong address, TracePosition position)
    {
        if (open.Remove(address, out var index))
        {
            blocks[index] = blocks[index] with { ToPosition = position };
        }
    }

    private readonly record struct CallStart(TracePosition Position, ulong Transaction, ulong? LastLockOwner);

    private readonly record struct ReleaseStart(ulong Owner, ulong? Lock);
}
