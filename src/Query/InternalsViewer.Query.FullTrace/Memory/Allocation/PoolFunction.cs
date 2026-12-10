using InternalsViewer.Query.FullTrace.Memory.Allocation.Enums;

namespace InternalsViewer.Query.FullTrace.Memory.Allocation;

internal readonly record struct PoolFunction(string Name, string BlockType, PoolAddressSource Source = PoolAddressSource.Return);
