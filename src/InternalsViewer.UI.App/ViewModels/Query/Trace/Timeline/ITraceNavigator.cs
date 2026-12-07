using InternalsViewer.Internals.Engine.Address;
using InternalsViewer.Query.FullTrace.Calls.Tree;
using InternalsViewer.Query.FullTrace;
using InternalsViewer.Query.FullTrace.Memory.BufferPool;
using InternalsViewer.Query.FullTrace.Memory.Structures.Hash;
using InternalsViewer.Query.FullTrace.Memory.Structures.Sorts;
using InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline;

public interface ITraceNavigator
{
    void MovePlayhead(TracePoint point);

    void SelectMemoryWrite(int write);

    void SetPlaying(bool isPlaying);

    void ZoomToCall(CallTreeNode node, int callIndex);

    void ShowCallStackBelow(SnapshotTreeViewModel tree);

    void ShowCallStack(TracePoint point);

    void FindInCallTree(CallTreeNode node, int callIndex);

    void FindReferences(ulong value);

    void Search(string text);

    void OpenBufferPage(TraceBufferReference reference);

    void OpenPage(PageAddress pageAddress);

    void OpenMemory(int block, ulong address, TracePosition position, int length = 1);

    void OpenHashTable(ulong group, TraceHashPart? part);

    void OpenSortTable(ulong iterator, TraceSortPart? part);

    void HighlightMemory(int? block);
}
