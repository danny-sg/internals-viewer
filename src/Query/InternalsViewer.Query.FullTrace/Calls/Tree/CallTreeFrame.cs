namespace InternalsViewer.Query.FullTrace.Calls.Tree;

/// <summary>
/// Raw call tree stack frame
/// </summary>
/// <remarks>
/// Function/instance for call information excluding arguments including:
///
/// - Absolute address in virtual memory
/// - Relative virtual address in the module
/// - Instance address
/// - Function information
/// - Offset within the function
///
/// Note, this isn't a complete call frame. It doesn't include arguments, return values, or other call information. This is uses to
/// consolidate multiple call frames into a single node for reference.
/// </remarks>
public sealed record CallTreeFrame
{
    public FrameModule Module { get; set; } = FrameModule.Empty;

    /// <summary>
    /// Absolute Address
    /// </summary>
    public ulong Address { get; set; }

    /// <summary>
    /// Relative Virtual Address
    /// </summary>
    public uint Rva { get; set; }

    public ulong InstanceAddress { get; set; }

    public FrameFunction? Function { get; set; }

    public uint? Offset { get; set; }

    public string QualifiedName
        => Function is { Name.Length: > 0 } function && !function.Name.StartsWith("0x", StringComparison.Ordinal)
            ? $"{Module.Name}!{function.Name}"
            : $"{Module.Name}+0x{Rva:X}";
}