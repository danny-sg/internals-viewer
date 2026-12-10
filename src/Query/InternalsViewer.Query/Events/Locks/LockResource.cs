using InternalsViewer.Internals.Engine.Address;

namespace InternalsViewer.Query.Events.Locks;

/// <summary>
/// Defines the resource that a lock is being held on
/// </summary>
public sealed record LockResource
{
    private const ulong ResourceMultiplier1 = 0x9E3779B97F4A7C15UL;

    private const ulong ResourceMultiplier2 = 0xC2B2AE3D27D4EB4FUL;

    private const int ResourceTypeShift = 5;

    private const int SlotShift = 16;

    public LockResourceType ResourceType { get; init; }

    /// <summary>
    /// Internally generated key/hash to uniquely identify the lock
    /// </summary>
    public ulong Key { get; init; }

    public PageAddress? PageAddress { get; init; }

    public int ObjectId { get; init; }

    /// <summary>
    /// HoBT Id reference associated with KEY and HOBT resource types
    /// </summary>
    /// <remarks>
    /// HoBT Id is partition_id in allocation units
    /// </remarks>
    public long? HobtId { get; init; }

    /// <summary>
    /// Row Identifier (RID) for RID locks
    /// </summary>
    public RowIdentifier? RowIdentifier { get; set; }

    /// <summary>
    /// Key Hash referenced in KEY locks
    /// </summary>
    /// <remarks>
    /// The Key Hash is calculated internally in SQL Server but can be referenced using the <c>%%lockres%%</c> virtual column in a query
    /// </remarks>
    public string? KeyHash { get; init; }

    /// <summary>
    /// Lock partition the lock was taken on
    /// </summary>
    /// <remarks>
    /// SQL Server partitions OBJECT locks across schedulers on a machine with 16+ CPUs, one partition per CPU. Intent modes take a single
    /// partition (the current scheduler's) - <see cref="Consolidation.LockPartitionCollapser"/>.
    /// </remarks>
    public int? LockPartition { get; init; }

    public static LockResource Create(LockResourceType resourceType, ulong resource0, ulong resource1, ulong resource2)
    {
        var resource = new LockResource
        {
            ResourceType = resourceType,
            Key = resource0
                  ^ (resource1 * ResourceMultiplier1)
                  ^ (resource2 * ResourceMultiplier2)
                  ^ ((ulong)(int)resourceType << ResourceTypeShift)
        };

        return resourceType switch
        {
            LockResourceType.Object => resource with { ObjectId = (int)resource0, LockPartition = (int)resource2 },
            LockResourceType.Page => resource with { PageAddress = new PageAddress((short)resource1, (int)resource0) },
            LockResourceType.Rid => resource with
            {
                RowIdentifier = new RowIdentifier((short)resource1, (int)resource0, (ushort)(resource1 >> SlotShift))
            },
            LockResourceType.Key => resource with { KeyHash = LockEventParser.BuildKeyHash(resource1, resource2) },
            _ => resource
        };
    }
}