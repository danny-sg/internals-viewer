namespace InternalsViewer.Internals.Interfaces.Engine;

public interface IAllocationChain
{
    bool IsExtentAllocated(int extent, short fileId, bool isInverted);

    bool AnyExtentsAllocated(int fromExtent, int toExtent, short fileId, bool isInverted);
}