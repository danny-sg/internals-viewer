#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>

#define DBG_ASSERT(cond) ((void)0)
#define DBG_ASSERT_MSG(cond, ...) ((void)0)

#include <TTD/IReplayEngine.h>
#include <TTD/IReplayEngineRegisters.h>

#include <algorithm>
#include <array>
#include <cstddef>
#include <cstring>
#include <memory>
#include <optional>
#include <span>
#include <string>
#include <unordered_map>
#include <unordered_set>
#include <vector>

#include "TimeTravelBridge.h"

using namespace TTD;
using namespace TTD::Replay;

namespace
{
    enum ReadResult : int32_t
    {
        Success              = 0,
        LibraryNotLoaded     = 1,
        EntryPointNotFound   = 2,
        EngineNotCreated     = 3,
        TraceNotOpened       = 4,
        CursorNotCreated     = 5,
        ReplayFailed         = 6,
        Cancelled            = 7
    };

    using CreateReplayEngineFunction = uint32_t(__cdecl*)(IReplayEngine*&, GUID const&);

    using CallReturnFunction = void(__fastcall*)(uintptr_t, GuestAddress, GuestAddress, IThreadView const*);

    using GapFunction = bool(__fastcall*)(uintptr_t, GapKind, GapEventType, IThreadView const*);

    using IndirectJumpFunction = void(__fastcall*)(uintptr_t, GuestAddress, IThreadView const*);

    constexpr size_t ValuesPerCall = 11;

    constexpr size_t FromSequenceValue = 0;

    constexpr size_t FromStepsValue = 1;

    constexpr size_t ThreadValue = 2;

    constexpr size_t IntegerValues = 3;

    constexpr size_t ReturnValue = 7;

    constexpr size_t NodeValue = 8;

    constexpr size_t ToSequenceValue = 9;

    constexpr size_t ToStepsValue = 10;

    constexpr uint64_t UnknownSequence = UINT64_MAX;

    constexpr int32_t ArgumentRegisters = 4;

    constexpr uint32_t EntryHook = 1;

    constexpr uint32_t ReturnHook = 2;

    constexpr uint32_t AbandonedHook = 3;

    constexpr uint32_t FrameEndedHook = 4;

    constexpr uint32_t EntryEventMask = 2;

    constexpr uint32_t ReturnEventMask = 4;

    constexpr uint32_t AllHookMask = UINT32_MAX;

    constexpr size_t ChunkCalls = 16384;

    constexpr size_t IdleChunkCalls = 256;

    constexpr size_t IdleFlushInterval = 262144;

    constexpr size_t ForcedChunkCalls = ChunkCalls * 4;

    constexpr uint64_t ReturnedFlag = 1ull << 32;

    constexpr size_t SpanChunk = 65536;

    constexpr uint32_t SpanReturned = 1;

    constexpr uint32_t SpanStartUnknown = 2;

    constexpr uint32_t NoCall = UINT32_MAX;

    constexpr int32_t ExcludedNode = -2;

    constexpr int32_t NotStub = 0;

    constexpr int32_t StubResolved = 1;

    constexpr size_t MaximumStubDepth = 4;

    static_assert(offsetof(AMD64_CONTEXT, R15) - offsetof(AMD64_CONTEXT, Rax) == 15 * sizeof(uint64_t));

    constexpr int InstanceRegisterShift = 60;

    constexpr uint64_t InstanceAddressMask = (1ull << InstanceRegisterShift) - 1;

    struct NodeKey
    {
        int32_t  Parent;
        uint64_t FunctionAddress;
        uint64_t InstanceAddress;

        bool operator==(NodeKey const& other) const noexcept
        {
            return Parent == other.Parent && FunctionAddress == other.FunctionAddress && InstanceAddress == other.InstanceAddress;
        }
    };

    struct NodeKeyHash
    {
        size_t operator()(NodeKey const& key) const noexcept
        {
            auto const mixed = (key.FunctionAddress * 0x9E3779B97F4A7C15ull) ^ (key.InstanceAddress * 0xC2B2AE3D27D4EB4Full);

            return std::hash<uint64_t>{}(mixed ^ static_cast<uint32_t>(key.Parent));
        }
    };

    struct FunctionKey
    {
        uint64_t FunctionAddress;
        uint64_t InstanceAddress;

        bool operator==(FunctionKey const& other) const noexcept
        {
            return FunctionAddress == other.FunctionAddress && InstanceAddress == other.InstanceAddress;
        }
    };

    struct FunctionKeyHash
    {
        size_t operator()(FunctionKey const& key) const noexcept
        {
            return std::hash<uint64_t>{}((key.FunctionAddress * 0x9E3779B97F4A7C15ull) ^ (key.InstanceAddress * 0xC2B2AE3D27D4EB4Full));
        }
    };

    struct LoggedFunction
    {
        uint64_t              FunctionAddress = 0;
        uint64_t              InstanceAddress = 0;
        std::vector<uint64_t> Values;
        int64_t               InFlight = 0;
        uint32_t              Chunk = 0;
        uint32_t              NextCallIndex = 0;
    };

    struct StackFrame
    {
        uint64_t        StackPointer;
        int32_t         Node;
        uint64_t        ReturnAddress;
        LoggedFunction* Function;
        int64_t         ChunkRowIndex;
        uint32_t        Chunk;
        Position        From;
        uint64_t        FromInstructions;
        uint32_t        CallIndex;
        uint32_t        Flags;
        uint64_t        CallId;
        uint32_t        EventMask;
        uint32_t        HookMask;
        bool            IsWatched;
        uint64_t        FunctionStart = 0;
        uint64_t        BlockStart = 0;
        uint64_t        BlockEnd = 0;
    };

    struct HookTarget
    {
        uint32_t EventMask = 0;
        uint32_t HookMask = AllHookMask;
    };

    struct ThreadClock
    {
        Position Last;
        uint64_t Instructions = 0;
    };

    struct LoggedCall
    {
        LoggedFunction* Function;
        int64_t         ChunkRowIndex;
        uint32_t        CallIndex;
    };

    struct ModuleEntry
    {
        std::wstring Name;
        uint64_t     Address;
        uint64_t     Size;
    };

    struct Trace
    {
        std::unique_ptr<IReplayEngine, Deleter<IReplayEngine>> Engine;
        std::vector<ModuleEntry>                               Modules;
    };

    size_t ReadMemory(IThreadView const& thread, uint64_t address, void* destination, size_t size)
    {
        auto* bytes = static_cast<uint8_t*>(destination);

        size_t read = 0;

        while (read < size)
        {
            auto const buffer = thread.QueryMemoryBuffer(static_cast<GuestAddress>(address + read),
                                                         BufferView{ bytes + read, size - read });

            auto const found = static_cast<size_t>(buffer.Memory.Size);

            if (found == 0)
            {
                break;
            }

            read += found;
        }

        return read;
    }

    template <typename T>
    bool ReadValue(IThreadView const& thread, uint64_t address, T& value)
    {
        return ReadMemory(thread, address, &value, sizeof(T)) == sizeof(T);
    }

    struct CallTree
    {
        std::vector<CallNode>                               Nodes;
        std::unordered_map<NodeKey, int32_t, NodeKeyHash>   Index;
        std::unordered_map<uint32_t, std::vector<StackFrame>> Stacks;
        std::unordered_set<uint32_t>                        Threads;
        std::unordered_map<uint64_t, uint8_t>               InstanceMethods;
        std::unordered_set<uint64_t>                        Excluded;
        std::unordered_map<FunctionKey, LoggedFunction, FunctionKeyHash> CallLogChunks;
        size_t                                              LoggedSinceFlush = 0;
        CallChunkCallback                                   OnChunk = nullptr;
        CallEndCallback                                     LogCallEnds = nullptr;
        std::vector<uint64_t>                               Columns;
        CallSpanCallback                                    LogSpans = nullptr;
        std::vector<CallSpan>                               Spans;
        std::unordered_map<uint32_t, ThreadClock>           Clocks;
        uint64_t                                            CallCount = 0;
        std::unordered_map<uint64_t, HookTarget>            HookFunctions;
        HookCallback                                        OnHook = nullptr;
        StubCallback                                        ResolveStub = nullptr;
        std::unordered_set<uint64_t>                        NotStubs;
        std::span<FunctionRange const>                      FunctionRanges;
        std::vector<uint64_t>                               NodeFunctions;

        uint64_t NextCall()
        {
            return ++CallCount;
        }

        static AMD64_CONTEXT const& GetRegisters(IThreadView const& thread, std::optional<AMD64_CONTEXT>& registers)
        {
            if (!registers.has_value())
            {
                CROSS_PLATFORM_CONTEXT const context = thread.GetCrossPlatformContext();

                registers = context.Amd64Context;
            }

            return *registers;
        }

        uint64_t ResolveCall(IThreadView const& thread, uint64_t target, std::optional<AMD64_CONTEXT>& registers)
        {
            for (size_t depth = 0; ResolveStub != nullptr && depth < MaximumStubDepth && !NotStubs.contains(target); depth++)
            {
                GetRegisters(thread, registers);

                uint64_t resolved = 0;

                auto const result = ResolveStub(&thread, target, &registers->Rax, &resolved);

                if (result == NotStub)
                {
                    NotStubs.insert(target);
                }

                if (result != StubResolved)
                {
                    break;
                }

                target = resolved;
            }

            return target;
        }

        HookTarget HookTargetOf(uint64_t function) const
        {
            if (OnHook == nullptr || HookFunctions.empty())
            {
                return {};
            }

            auto const found = HookFunctions.find(function);

            return found == HookFunctions.end() ? HookTarget{} : found->second;
        }

        uint32_t GetFrames(uint32_t threadId, HookFrame* frames, uint32_t capacity) const
        {
            auto const found = Stacks.find(threadId);

            if (found == Stacks.end())
            {
                return 0;
            }

            auto const& stack = found->second;

            uint32_t index = 0;

            for (auto frame = stack.rbegin(); frame != stack.rend(); ++frame, ++index)
            {
                if (index >= capacity)
                {
                    continue;
                }

                auto const instanceAddress = frame->Node >= 0 && static_cast<size_t>(frame->Node) < Nodes.size()
                                                 ? Nodes[frame->Node].InstanceAddress
                                                 : 0;

                frames[index] = HookFrame{ frame->CallId, frame->StackPointer, instanceAddress, frame->Node };
            }

            return index;
        }

        void Dispatch(HookEvent& hookEvent, IThreadView const* thread)
        {
            OnHook(&hookEvent, thread, this);
        }

        static void SetPosition(HookEvent& hookEvent, ThreadClock const& clock)
        {
            hookEvent.Sequence = static_cast<uint64_t>(clock.Last.Sequence);
            hookEvent.Steps = static_cast<uint64_t>(clock.Last.Steps);
            hookEvent.Instructions = clock.Instructions;
        }

        void HookEntry(IThreadView const&             thread,
                       AMD64_CONTEXT const&           registers,
                       LoggedFunction const&          function,
                       uint64_t                       callId,
                       uint32_t                       callIndex,
                       int32_t                        node,
                       uint64_t                       stackPointer,
                       uint64_t                       returnAddress,
                       ThreadClock const&             clock,
                       uint32_t                       threadId,
                       uint32_t                       hookMask)
        {
            HookEvent hookEvent{};

            hookEvent.FunctionAddress = function.FunctionAddress;
            hookEvent.InstanceAddress = function.InstanceAddress;
            hookEvent.CallId = callId;
            hookEvent.Arguments[0] = registers.Rcx;
            hookEvent.Arguments[1] = registers.Rdx;
            hookEvent.Arguments[2] = registers.R8;
            hookEvent.Arguments[3] = registers.R9;
            hookEvent.StackPointer = stackPointer;
            hookEvent.ReturnAddress = returnAddress;
            SetPosition(hookEvent, clock);
            hookEvent.ReplayNodeIndex = node;
            hookEvent.CallIndex = callIndex;
            hookEvent.Thread = threadId;
            hookEvent.Type = EntryHook;
            hookEvent.HookMask = hookMask;

            Dispatch(hookEvent, &thread);
        }

        void HookExit(StackFrame const&              frame,
                      IThreadView const*             thread,
                      uint32_t                       threadId,
                      uint64_t                       stackPointer,
                      ThreadClock const&             clock)
        {
            HookEvent hookEvent{};

            if (thread != nullptr)
            {
                CROSS_PLATFORM_CONTEXT const context = thread->GetCrossPlatformContext();

                hookEvent.ReturnValue = context.Amd64Context.Rax;
            }

            hookEvent.FunctionAddress = frame.Function->FunctionAddress;
            hookEvent.InstanceAddress = frame.Function->InstanceAddress;
            hookEvent.CallId = frame.CallId;
            hookEvent.StackPointer = stackPointer;
            hookEvent.ReturnAddress = frame.ReturnAddress;
            SetPosition(hookEvent, clock);
            hookEvent.ReplayNodeIndex = frame.Node;
            hookEvent.CallIndex = frame.CallIndex;
            hookEvent.Thread = threadId;
            hookEvent.Type = thread != nullptr ? ReturnHook : AbandonedHook;
            hookEvent.HookMask = frame.HookMask;

            Dispatch(hookEvent, thread);
        }

        void FrameEnded(StackFrame const& frame, IThreadView const* thread, uint32_t threadId, ThreadClock const& clock)
        {
            HookEvent hookEvent{};

            hookEvent.CallId = frame.CallId;
            hookEvent.StackPointer = frame.StackPointer;
            SetPosition(hookEvent, clock);
            hookEvent.ReplayNodeIndex = frame.Node;
            hookEvent.CallIndex = frame.CallIndex;
            hookEvent.Thread = threadId;
            hookEvent.Type = FrameEndedHook;
            hookEvent.HookMask = AllHookMask;

            Dispatch(hookEvent, thread);
        }

        bool WatchFrame(uint32_t threadId, uint64_t frameId)
        {
            auto const found = Stacks.find(threadId);

            if (found == Stacks.end())
            {
                return false;
            }

            for (auto frame = found->second.rbegin(); frame != found->second.rend(); ++frame)
            {
                if (frame->CallId == frameId)
                {
                    frame->IsWatched = true;

                    return true;
                }
            }

            return false;
        }

        FunctionRange const* FindRange(uint64_t address) const
        {
            auto const found = std::upper_bound(FunctionRanges.begin(),
                                                FunctionRanges.end(),
                                                address,
                                                [](uint64_t value, FunctionRange const& range) { return value < range.Begin; });

            if (found == FunctionRanges.begin())
            {
                return nullptr;
            }

            auto const& range = *(found - 1);

            return address < range.End ? &range : nullptr;
        }

        uint64_t GetFunctionStart(int32_t node)
        {
            if (NodeFunctions.size() <= static_cast<size_t>(node))
            {
                NodeFunctions.resize(Nodes.size(), 0);
            }

            auto& start = NodeFunctions[node];

            if (start == 0)
            {
                auto const address = Nodes[node].FunctionAddress;

                auto const* range = FindRange(address);

                start = range != nullptr && range->Function != 0 ? range->Function : address;
            }

            return start;
        }

        int32_t Child(int32_t parent, uint64_t functionAddress, uint64_t instanceAddress)
        {
            auto [entry, added] = Index.try_emplace(NodeKey{ parent, functionAddress, instanceAddress },
                                                    static_cast<int32_t>(Nodes.size()));

            if (added)
            {
                Nodes.push_back(CallNode{ parent, functionAddress, instanceAddress, 0 });
            }

            return entry->second;
        }

        ThreadClock const& Advance(uint32_t thread, Position const& position)
        {
            auto [entry, added] = Clocks.try_emplace(thread);

            auto& clock = entry->second;

            if (!added)
            {
                if (position.Sequence == clock.Last.Sequence)
                {
                    if (position.Steps > clock.Last.Steps)
                    {
                        clock.Instructions += static_cast<uint64_t>(position.Steps - clock.Last.Steps);
                    }
                }
                else if (position.Sequence > clock.Last.Sequence)
                {
                    clock.Instructions += static_cast<uint64_t>(position.Steps);
                }
            }

            clock.Last = position;

            return clock;
        }

        void RecordSpan(StackFrame const& frame, uint32_t thread, ThreadClock const& end, uint32_t flags)
        {
            if (LogSpans == nullptr)
            {
                return;
            }

            Spans.push_back(CallSpan{ static_cast<uint64_t>(frame.From.Sequence),
                                      static_cast<uint64_t>(frame.From.Steps),
                                      static_cast<uint64_t>(end.Last.Sequence),
                                      static_cast<uint64_t>(end.Last.Steps),
                                      frame.FromInstructions,
                                      end.Instructions,
                                      frame.Node,
                                      thread,
                                      frame.CallIndex,
                                      frame.Flags | flags });

            if (Spans.size() >= SpanChunk)
            {
                FlushSpans();
            }
        }

        void FlushSpans()
        {
            if (LogSpans == nullptr || Spans.empty())
            {
                return;
            }

            LogSpans(Spans.data(), static_cast<int32_t>(Spans.size()));

            Spans.clear();
        }

    };

    struct ThreadProgress
    {
        uint32_t Thread;
        uint64_t FirstSequence;
        uint64_t LastSequence;
        int32_t  LastPercent;
    };

    struct ReplayState
    {
        ICursor*                    Cursor;
        ProgressCallback            Progress;
        volatile int32_t*           Cancel;
        std::vector<ThreadProgress> Threads;
    };

    int32_t NearestNode(std::vector<StackFrame> const& stack)
    {
        for (auto frame = stack.rbegin(); frame != stack.rend(); ++frame)
        {
            if (frame->Node != ExcludedNode)
            {
                return frame->Node;
            }
        }

        return -1;
    }

    bool IsRecorded(std::unordered_set<uint32_t> const& threads, uint32_t threadId)
    {
        return threads.empty() || threads.contains(threadId);
    }

    LoggedCall LogCall(CallTree&            tree,
                       AMD64_CONTEXT const& registers,
                       Position const&      position,
                       uint32_t             threadId,
                       uint64_t             target,
                       uint64_t             instanceAddress,
                       int32_t              node)
    {
        if (tree.OnChunk == nullptr)
        {
            return { nullptr, -1, NoCall };
        }

        auto& function = tree.CallLogChunks[FunctionKey{ target, instanceAddress }];

        function.FunctionAddress = target;
        function.InstanceAddress = instanceAddress;

        auto const chunkRowIndex = function.Values.size() / ValuesPerCall;

        function.Values.resize((chunkRowIndex + 1) * ValuesPerCall);

        auto* values = function.Values.data() + chunkRowIndex * ValuesPerCall;

        values[FromSequenceValue] = static_cast<uint64_t>(position.Sequence);
        values[FromStepsValue] = static_cast<uint64_t>(position.Steps);
        values[ThreadValue] = threadId;

        values[IntegerValues + 0] = registers.Rcx;
        values[IntegerValues + 1] = registers.Rdx;
        values[IntegerValues + 2] = registers.R8;
        values[IntegerValues + 3] = registers.R9;

        values[NodeValue] = static_cast<uint64_t>(node);

        values[ToSequenceValue] = UnknownSequence;

        function.InFlight++;

        tree.LoggedSinceFlush++;

        return { &function, static_cast<int64_t>(chunkRowIndex), function.NextCallIndex++ };
    }

    void Flush(CallTree& tree, LoggedFunction& function)
    {
        auto const calls = function.Values.size() / ValuesPerCall;

        if (calls == 0)
        {
            return;
        }

        tree.Columns.resize(calls * ValuesPerCall);

        for (size_t call = 0; call < calls; call++)
        {
            for (size_t column = 0; column < ValuesPerCall; column++)
            {
                tree.Columns[column * calls + call] = function.Values[call * ValuesPerCall + column];
            }
        }

        tree.OnChunk(function.FunctionAddress, function.InstanceAddress, tree.Columns.data(), static_cast<int32_t>(calls));

        function.Values.clear();
        function.InFlight = 0;
        function.Chunk++;
    }

    void FlushIdle(CallTree& tree)
    {
        tree.LoggedSinceFlush = 0;

        for (auto& [key, function] : tree.CallLogChunks)
        {
            if (function.InFlight != 0)
            {
                continue;
            }

            if (function.Values.size() >= IdleChunkCalls * ValuesPerCall)
            {
                Flush(tree, function);
            }

            if (function.Values.empty())
            {
                std::vector<uint64_t>().swap(function.Values);
            }
        }
    }

    void Release(CallTree&          tree,
                 StackFrame const&  frame,
                 IThreadView const* thread,
                 uint64_t           returnTarget,
                 ThreadClock const& clock)
    {
        if (frame.ChunkRowIndex < 0)
        {
            return;
        }

        auto const returned = thread != nullptr && frame.ReturnAddress == returnTarget;

        uint64_t returnValue = 0;

        if (returned)
        {
            CROSS_PLATFORM_CONTEXT const context = thread->GetCrossPlatformContext();

            returnValue = context.Amd64Context.Rax;
        }

        if (frame.Chunk != frame.Function->Chunk)
        {
            if (tree.LogCallEnds != nullptr)
            {
                tree.LogCallEnds(frame.Function->FunctionAddress,
                                 frame.Function->InstanceAddress,
                                 frame.CallIndex,
                                 static_cast<uint64_t>(clock.Last.Sequence),
                                 static_cast<uint64_t>(clock.Last.Steps),
                                 returnValue,
                                 returned ? 1 : 0);
            }

            return;
        }

        auto* values = frame.Function->Values.data() + frame.ChunkRowIndex * ValuesPerCall;

        values[ToSequenceValue] = static_cast<uint64_t>(clock.Last.Sequence);

        values[ToStepsValue] = static_cast<uint64_t>(clock.Last.Steps);

        if (returned)
        {
            values[ReturnValue] = returnValue;

            values[ThreadValue] |= ReturnedFlag;
        }

        auto& function = *frame.Function;

        function.InFlight--;

        auto const size = function.Values.size();

        if (size >= ChunkCalls * ValuesPerCall && (function.InFlight == 0 || size >= ForcedChunkCalls * ValuesPerCall))
        {
            Flush(tree, function);
        }
    }

    void Unwind(CallTree&                tree,
                std::vector<StackFrame>& stack,
                uint64_t                 stackPointer,
                IThreadView const*       thread,
                uint64_t                 returnTarget,
                uint32_t                 threadId,
                ThreadClock const&       clock)
    {
        while (!stack.empty() && stack.back().StackPointer <= stackPointer)
        {
            auto const frame = stack.back();

            stack.pop_back();

            auto const returned = thread != nullptr && frame.ReturnAddress == returnTarget;

            tree.RecordSpan(frame, threadId, clock, returned ? SpanReturned : 0);

            Release(tree, frame, thread, returnTarget, clock);

            if ((frame.EventMask & ReturnEventMask) != 0)
            {
                tree.HookExit(frame, returned ? thread : nullptr, threadId, stackPointer, clock);
            }

            if (frame.IsWatched)
            {
                tree.FrameEnded(frame, thread, threadId, clock);
            }
        }
    }

    void EnterFunction(CallTree&                     tree,
                       std::vector<StackFrame>&      stack,
                       IThreadView const&            thread,
                       uint32_t                      threadId,
                       uint64_t                      callee,
                       uint64_t                      target,
                       uint64_t                      stackPointer,
                       uint64_t                      returnAddress,
                       Position const&               position,
                       ThreadClock const&            clock,
                       std::optional<AMD64_CONTEXT>& callRegisters)
    {
        if (tree.Excluded.contains(callee) || tree.Excluded.contains(target))
        {
            stack.push_back(StackFrame{ stackPointer,
                                        ExcludedNode,
                                        returnAddress,
                                        nullptr,
                                        -1,
                                        0,
                                        position,
                                        clock.Instructions,
                                        NoCall,
                                        0,
                                        tree.NextCall() });

            return;
        }

        auto const parent = NearestNode(stack);

        auto const& registers = CallTree::GetRegisters(thread, callRegisters);

        auto const method = tree.InstanceMethods.find(callee);

        uint64_t const arguments[ArgumentRegisters] = { registers.Rcx, registers.Rdx, registers.R8, registers.R9 };

        auto const instanceAddress = method == tree.InstanceMethods.end() ? 0 : arguments[method->second % ArgumentRegisters];

        auto const node = tree.Child(parent, callee, instanceAddress);

        tree.Nodes[node].CallCount++;

        auto const callId = tree.NextCall();

        auto const logged = LogCall(tree,
                                    registers,
                                    position,
                                    threadId,
                                    callee,
                                    instanceAddress,
                                    node);

        auto const hooked = tree.HookTargetOf(callee);

        auto const frameEventMask = logged.Function != nullptr ? hooked.EventMask : 0;

        if ((frameEventMask & EntryEventMask) != 0)
        {
            tree.HookEntry(thread,
                           registers,
                           *logged.Function,
                           callId,
                           logged.CallIndex,
                           node,
                           stackPointer,
                           returnAddress,
                           clock,
                           threadId,
                           hooked.HookMask);
        }

        stack.push_back(StackFrame{ stackPointer,
                                    node,
                                    returnAddress,
                                    logged.Function,
                                    logged.ChunkRowIndex,
                                    logged.Function ? logged.Function->Chunk : 0,
                                    position,
                                    clock.Instructions,
                                    logged.CallIndex,
                                    0,
                                    callId,
                                    frameEventMask,
                                    hooked.HookMask });

        if (tree.LoggedSinceFlush >= IdleFlushInterval)
        {
            FlushIdle(tree);
        }
    }

    void FollowJump(CallTree&                tree,
                    std::vector<StackFrame>& stack,
                    uint64_t                 returnAddress,
                    Position const&          position,
                    ThreadClock const&       clock)
    {
        if (tree.FunctionRanges.empty() || stack.empty() || stack.back().Node < 0)
        {
            return;
        }

        auto& frame = stack.back();

        if (returnAddress >= frame.BlockStart && returnAddress < frame.BlockEnd)
        {
            return;
        }

        auto const* range = tree.FindRange(returnAddress);

        if (range == nullptr)
        {
            return;
        }

        if (frame.FunctionStart == 0)
        {
            frame.FunctionStart = tree.GetFunctionStart(frame.Node);
        }

        if (range->Function == 0 || range->Function == frame.FunctionStart)
        {
            frame.BlockStart = range->Begin;
            frame.BlockEnd = range->End;

            return;
        }

        auto const node = tree.Child(frame.Node, range->Function, 0);

        tree.Nodes[node].CallCount++;

        stack.push_back(StackFrame{ frame.StackPointer,
                                    node,
                                    frame.ReturnAddress,
                                    nullptr,
                                    -1,
                                    0,
                                    position,
                                    clock.Instructions,
                                    NoCall,
                                    SpanStartUnknown,
                                    tree.NextCall(),
                                    0,
                                    0,
                                    false,
                                    range->Function,
                                    range->Begin,
                                    range->End });
    }

    void __fastcall OnCallReturn(uintptr_t          context,
                                 GuestAddress       instructionAddress,
                                 GuestAddress       fallThroughAddress,
                                 IThreadView const* thread)
    {
        auto& tree = *reinterpret_cast<CallTree*>(context);

        auto const threadId = static_cast<uint32_t>(thread->GetThreadInfo().Id);

        if (!IsRecorded(tree.Threads, threadId))
        {
            return;
        }

        auto& stack = tree.Stacks[threadId];

        auto const target = static_cast<uint64_t>(instructionAddress);

        auto const stackPointer = static_cast<uint64_t>(thread->GetStackPointer());

        auto const position = thread->GetPosition();

        auto const& clock = tree.Advance(threadId, position);

        if (fallThroughAddress != GuestAddress{})
        {
            Unwind(tree, stack, stackPointer, nullptr, 0, threadId, clock);

            auto const returnAddress = static_cast<uint64_t>(fallThroughAddress);

            std::optional<AMD64_CONTEXT> callRegisters;

            auto const callee = tree.ResolveCall(*thread, target, callRegisters);

            if (!stack.empty() && stack.back().Node == ExcludedNode)
            {
                return;
            }

            FollowJump(tree, stack, returnAddress, position, clock);

            EnterFunction(tree,
                          stack,
                          *thread,
                          threadId,
                          callee,
                          target,
                          stackPointer,
                          returnAddress,
                          position,
                          clock,
                          callRegisters);

            return;
        }

        Unwind(tree, stack, stackPointer + sizeof(uint64_t), thread, target, threadId, clock);

        if (stack.empty())
        {
            stack.push_back(StackFrame{ stackPointer + 2 * sizeof(uint64_t),
                                        tree.Child(-1, target, 0),
                                        0,
                                        nullptr,
                                        -1,
                                        0,
                                        position,
                                        clock.Instructions,
                                        NoCall,
                                        SpanStartUnknown,
                                        tree.NextCall() });
        }
    }

    void __fastcall OnIndirectJump(uintptr_t context, GuestAddress targetAddress, IThreadView const* thread)
    {
        auto& tree = *reinterpret_cast<CallTree*>(context);

        auto const threadId = static_cast<uint32_t>(thread->GetThreadInfo().Id);

        if (!IsRecorded(tree.Threads, threadId))
        {
            return;
        }

        auto const found = tree.Stacks.find(threadId);

        if (found == tree.Stacks.end() || found->second.empty() || found->second.back().Node < 0)
        {
            return;
        }

        auto& stack = found->second;

        auto& frame = stack.back();

        auto const target = static_cast<uint64_t>(targetAddress);

        if (target >= frame.BlockStart && target < frame.BlockEnd)
        {
            return;
        }

        auto const* range = tree.FindRange(target);

        if (range == nullptr || range->Function != target)
        {
            return;
        }

        if (frame.FunctionStart == 0)
        {
            frame.FunctionStart = tree.GetFunctionStart(frame.Node);
        }

        uint64_t returnAddress = 0;

        if (frame.FunctionStart == target
            || frame.ReturnAddress == 0
            || !ReadValue(*thread, static_cast<uint64_t>(thread->GetStackPointer()), returnAddress)
            || returnAddress != frame.ReturnAddress)
        {
            return;
        }

        auto const stackPointer = frame.StackPointer;

        auto const position = thread->GetPosition();

        auto const& clock = tree.Advance(threadId, position);

        std::optional<AMD64_CONTEXT> registers;

        EnterFunction(tree, stack, *thread, threadId, target, target, stackPointer, returnAddress, position, clock, registers);
    }

    bool __fastcall OnGap(uintptr_t context, GapKind kind, GapEventType event, IThreadView const* thread)
    {
        auto& tree = *reinterpret_cast<CallTree*>(context);

        auto const threadId = static_cast<uint32_t>(thread->GetThreadInfo().Id);

        if (!IsRecorded(tree.Threads, threadId))
        {
            return false;
        }

        auto& stack = tree.Stacks[threadId];

        if (kind == GapKind::Large || event == GapEventType::StopEmulation)
        {
            auto const& clock = tree.Advance(threadId, thread->GetPosition());

            Unwind(tree, stack, UINT64_MAX, nullptr, 0, threadId, clock);

            return false;
        }

        if (kind != GapKind::Unrecorded || stack.empty())
        {
            return false;
        }

        auto const& frame = stack.back();

        auto const programCounter = static_cast<uint64_t>(thread->GetProgramCounter());

        if (frame.ReturnAddress == 0
            || programCounter != frame.ReturnAddress
            || static_cast<uint64_t>(thread->GetStackPointer()) < frame.StackPointer)
        {
            return false;
        }

        auto const& clock = tree.Advance(threadId, thread->GetPosition());

        Unwind(tree, stack, frame.StackPointer, thread, programCounter, threadId, clock);

        return false;
    }

    void __stdcall OnProgress(uintptr_t context, Position const& position)
    {
        auto& state = *reinterpret_cast<ReplayState*>(context);

        if (state.Cancel != nullptr && *state.Cancel != 0)
        {
            state.Cursor->InterruptReplay();

            return;
        }

        if (state.Progress == nullptr)
        {
            return;
        }

        auto const sequence = static_cast<uint64_t>(position.Sequence);

        for (auto& thread : state.Threads)
        {
            auto const percent = sequence >= thread.LastSequence
                                 ? 100
                                 : sequence <= thread.FirstSequence
                                   ? 0
                                   : static_cast<int32_t>((sequence - thread.FirstSequence) * 100
                                                          / (thread.LastSequence - thread.FirstSequence));

            if (percent != thread.LastPercent)
            {
                thread.LastPercent = percent;

                state.Progress(thread.Thread, percent);
            }
        }
    }

    void ReadModules(IReplayEngine& engine, Trace& trace)
    {
        auto const count = engine.GetModuleInstanceCount();

        auto const* instances = engine.GetModuleInstanceList();

        std::unordered_set<uint64_t> seen;

        for (size_t index = 0; index < count; index++)
        {
            auto const* module = instances[index].pModule;

            if (module == nullptr || !seen.insert(static_cast<uint64_t>(module->Address)).second)
            {
                continue;
            }

            trace.Modules.push_back(ModuleEntry{ std::wstring(module->pName, module->NameLength),
                                                static_cast<uint64_t>(module->Address),
                                                module->Size });
        }
    }

    ReadResult ReplayToEnd(ICursor& cursor)
    {
        while (true)
        {
            auto const result = cursor.ReplayForward();

            switch (result.StopReason)
            {
                case EventType::Error:
                {
                    return ReplayFailed;
                }

                case EventType::Interrupted:
                {
                    return Cancelled;
                }

                case EventType::Position:
                case EventType::StepCount:
                case EventType::Process:
                {
                    return Success;
                }

                default:
                {
                    if (result.StepsExecuted == StepCount::Zero)
                    {
                        return Success;
                    }

                    break;
                }
            }
        }
    }

    ReadResult ReplayTrace(IReplayEngine&                      engine,
                           std::unordered_set<uint32_t> const& threadFilter,
                           CallReturnFunction                  onCallReturn,
                           IndirectJumpFunction                onIndirectJump,
                           GapFunction                         onGap,
                           uintptr_t                           context,
                           ProgressCallback                    progress,
                           volatile int32_t*                   cancel)
    {
        std::unique_ptr<ICursor, Deleter<ICursor>> cursor{ engine.NewCursor() };

        if (!cursor)
        {
            return CursorNotCreated;
        }

        ReplayState state{ cursor.get(), progress, cancel, {} };

        if (threadFilter.empty())
        {
            state.Threads.push_back(ThreadProgress{ 0,
                                                    static_cast<uint64_t>(engine.GetFirstPosition().Sequence),
                                                    static_cast<uint64_t>(engine.GetLastPosition().Sequence),
                                                    -1 });
        }

        auto const* threads = engine.GetThreadList();

        for (size_t index = 0; index < engine.GetThreadCount() && !threadFilter.empty(); index++)
        {
            auto const& thread = threads[index];

            if (threadFilter.contains(static_cast<uint32_t>(thread.Id)))
            {
                state.Threads.push_back(ThreadProgress{ static_cast<uint32_t>(thread.Id),
                                                        static_cast<uint64_t>(thread.ActiveTime.Min.Sequence),
                                                        static_cast<uint64_t>(thread.ActiveTime.Max.Sequence),
                                                        -1 });
            }
        }

        std::sort(state.Threads.begin(),
                  state.Threads.end(),
                  [](ThreadProgress const& left, ThreadProgress const& right) { return left.FirstSequence < right.FirstSequence; });

        cursor->SetEventMask(EventMask::Gap);
        cursor->SetGapKindMask(GapKindMask::Unrecorded | GapKindMask::Large);
        cursor->SetGapEventMask(GapEventMask::All);
        cursor->SetExceptionMask(ExceptionMask::None);
        cursor->SetCallReturnCallback(onCallReturn, context);

        if (onIndirectJump != nullptr)
        {
            cursor->SetIndirectJumpCallback(onIndirectJump, context);
        }
        cursor->SetGapEventCallback(onGap, context);
        cursor->SetReplayProgressCallback(OnProgress, reinterpret_cast<uintptr_t>(&state));
        cursor->SetReplayFlags(ReplayFlags::ReplaySegmentsSequentially | ReplayFlags::ReplayAllSegmentsWithoutFiltering);
        cursor->SetPosition(engine.GetFirstPosition());

        auto const status = ReplayToEnd(*cursor);

        if (status != Success || progress == nullptr)
        {
            return status;
        }

        for (auto const& thread : state.Threads)
        {
            if (thread.LastPercent != 100)
            {
                progress(thread.Thread, 100);
            }
        }

        return Success;
    }

    constexpr size_t WatchChunkHits = 65536;
    constexpr size_t WatchChunkBytes = 1 << 20;
    constexpr uint64_t MaximumWatchBytes = 4096;
    constexpr uint32_t MaximumMergedWatchBytes = 65536;

    struct WatchSession
    {
        WatchHitCallback      OnHits = nullptr;
        std::vector<WatchHit> Hits;
        std::vector<uint8_t>  Data;

        void Flush()
        {
            if (!Hits.empty())
            {
                OnHits(Hits.data(), static_cast<int32_t>(Hits.size()), Data.data(), static_cast<int32_t>(Data.size()));
            }

            Hits.clear();

            Data.clear();
        }
    };

    bool __fastcall OnWatchpoint(uintptr_t context, ICursorView::MemoryWatchpointResult const& result, IThreadView const* thread)
    {
        auto& session = *reinterpret_cast<WatchSession*>(context);

        auto const address = static_cast<uint64_t>(result.Address);

        auto const programCounter = static_cast<uint64_t>(thread->GetProgramCounter());

        auto const threadId = static_cast<uint32_t>(thread->GetThreadInfo().Id);

        auto const type = static_cast<uint32_t>(result.AccessType);

        auto const size = static_cast<size_t>(std::min(result.Size, MaximumWatchBytes));

        auto const offset = session.Data.size();

        session.Data.resize(offset + size);

        auto const read = ReadMemory(*thread, address, session.Data.data() + offset, size);

        session.Data.resize(offset + read);

        if (!session.Hits.empty())
        {
            auto& last = session.Hits.back();

            if (last.Thread == threadId
                && last.ProgramCounter == programCounter
                && last.Type == type
                && last.Address + last.Size == address
                && last.Offset + last.Size == offset
                && last.Size + read <= MaximumMergedWatchBytes)
            {
                last.Size += static_cast<uint32_t>(read);

                return false;
            }
        }

        auto const& position = thread->GetPosition();

        session.Hits.push_back(WatchHit{ static_cast<uint64_t>(position.Sequence),
                                         static_cast<uint64_t>(position.Steps),
                                         address,
                                         programCounter,
                                         threadId,
                                         static_cast<uint32_t>(read),
                                         static_cast<uint32_t>(offset),
                                         type });

        if (session.Hits.size() >= WatchChunkHits || session.Data.size() >= WatchChunkBytes)
        {
            session.Flush();
        }

        return false;
    }

    ReadResult ReplayWatch(IReplayEngine&    engine,
                           WatchRange const* ranges,
                           int32_t           rangeCount,
                           DataAccessMask    access,
                           Position const&   start,
                           Position const&   end,
                           WatchSession&     session,
                           ProgressCallback  progress,
                           volatile int32_t* cancel,
                           int32_t&          watched)
    {
        std::unique_ptr<ICursor, Deleter<ICursor>> cursor{ engine.NewCursor() };

        if (!cursor)
        {
            return CursorNotCreated;
        }

        ReplayState state{ cursor.get(), progress, cancel, {} };

        state.Threads.push_back(ThreadProgress{ 0,
                                                static_cast<uint64_t>(start.Sequence),
                                                static_cast<uint64_t>(end.Sequence),
                                                -1 });

        for (int32_t index = 0; index < rangeCount; index++)
        {
            if (cursor->AddMemoryWatchpoint(MemoryWatchpointData{ static_cast<GuestAddress>(ranges[index].Address),
                                                                  ranges[index].Size,
                                                                  access }))
            {
                watched++;
            }
        }

        cursor->SetEventMask(EventMask::MemoryWatchpoint);
        cursor->SetExceptionMask(ExceptionMask::None);
        cursor->SetMemoryWatchpointCallback(OnWatchpoint, reinterpret_cast<uintptr_t>(&session));
        cursor->SetReplayProgressCallback(OnProgress, reinterpret_cast<uintptr_t>(&state));
        cursor->SetReplayFlags(ReplayFlags::ReplaySegmentsSequentially | ReplayFlags::ReplayAllSegmentsWithoutFiltering);
        cursor->SetPosition(start);

        while (true)
        {
            auto const result = cursor->ReplayForward(end);

            if (result.StopReason == EventType::Error)
            {
                return ReplayFailed;
            }

            if (result.StopReason == EventType::Interrupted)
            {
                return Cancelled;
            }

            if (result.StopReason == EventType::Position
                || result.StopReason == EventType::StepCount
                || result.StopReason == EventType::Process
                || result.StepsExecuted == StepCount::Zero)
            {
                break;
            }
        }

        session.Flush();

        if (progress != nullptr && state.Threads[0].LastPercent != 100)
        {
            progress(0, 100);
        }

        return Success;
    }

    constexpr size_t InstructionChunkSteps = 65536;

    constexpr size_t MaximumInstructionBytes = 15;

    constexpr uint64_t UserAddressLimit = 0x0000800000000000ull;

    constexpr uint32_t IncludeCalleeSteps = 1;

    constexpr uint32_t ReachedEnd = 0;

    constexpr uint32_t FrameReturned = 1;

    constexpr uint32_t StepLimitReached = 2;

    constexpr uint32_t GeneralRegisterCount = 16;

    constexpr uint32_t FlagsRegister = 16;

    constexpr uint32_t FirstVectorRegister = 17;

    constexpr uint32_t VectorRegisterCount = 16;

    static_assert(offsetof(AMD64_CONTEXT, Xmm15) - offsetof(AMD64_CONTEXT, Xmm0) == 15 * sizeof(M128BIT));

    struct InstructionSession
    {
        ICursor*                     Cursor = nullptr;
        InstructionStepCallback      OnSteps = nullptr;
        uint32_t                     Thread = 0;
        uint64_t                     EntryAddress = 0;
        bool                         IsIncludingCallees = false;
        uint64_t                     MaximumSteps = 0;
        bool                         IsStarted = false;
        bool                         IsStopped = false;
        int32_t                      Depth = 0;
        Position                     CallPosition;
        Position                     ReturnPosition;
        Position                     RecordedPosition;
        uint64_t                     Recorded = 0;
        uint32_t                     Outcome = ReachedEnd;
        AMD64_CONTEXT                Previous{};
        std::unordered_set<uint64_t> Seen;
        std::vector<InstructionStep> Steps;
        std::vector<RegisterChange>  Changes;
        std::vector<InstructionCode> Code;
        std::vector<uint8_t>         Bytes;

        bool IsWatched(IThreadView const& thread) const
        {
            return !IsStopped && static_cast<uint32_t>(thread.GetThreadInfo().Id) == Thread;
        }

        int32_t GetDepth(Position const& position) const
        {
            if (position == CallPosition)
            {
                return Depth - 1;
            }

            if (position == ReturnPosition)
            {
                return Depth + 1;
            }

            return Depth;
        }

        void Stop(uint32_t outcome)
        {
            Outcome = outcome;

            IsStopped = true;

            Cursor->InterruptReplay();
        }

        void Record(IThreadView const& thread, Position const& position, uint64_t programCounter, int32_t depth)
        {
            CROSS_PLATFORM_CONTEXT const context = thread.GetCrossPlatformContext();

            auto const& registers = context.Amd64Context;

            auto const first = static_cast<uint32_t>(Changes.size());

            auto const* current = &registers.Rax;

            auto const* previous = &Previous.Rax;

            for (uint32_t index = 0; index < GeneralRegisterCount; index++)
            {
                if (current[index] != previous[index])
                {
                    Changes.push_back(RegisterChange{ index, current[index], 0 });
                }
            }

            if (registers.EFlags != Previous.EFlags)
            {
                Changes.push_back(RegisterChange{ FlagsRegister, registers.EFlags, 0 });
            }

            auto const* vectors = &registers.Xmm0;

            auto const* previousVectors = &Previous.Xmm0;

            for (uint32_t index = 0; index < VectorRegisterCount; index++)
            {
                if (vectors[index].Low != previousVectors[index].Low || vectors[index].High != previousVectors[index].High)
                {
                    Changes.push_back(RegisterChange{ FirstVectorRegister + index,
                                                      vectors[index].Low,
                                                      static_cast<uint64_t>(vectors[index].High) });
                }
            }

            Previous = registers;

            Steps.push_back(InstructionStep{ static_cast<uint64_t>(position.Sequence),
                                             static_cast<uint64_t>(position.Steps),
                                             programCounter,
                                             first,
                                             static_cast<uint32_t>(Changes.size()) - first,
                                             depth });

            if (Seen.insert(programCounter).second)
            {
                auto const offset = Bytes.size();

                Bytes.resize(offset + MaximumInstructionBytes);

                auto const read = ReadMemory(thread, programCounter, Bytes.data() + offset, MaximumInstructionBytes);

                Bytes.resize(offset + read);

                Code.push_back(InstructionCode{ programCounter, static_cast<uint32_t>(offset), static_cast<uint32_t>(read) });
            }

            Recorded++;

            RecordedPosition = position;

            if (Steps.size() >= InstructionChunkSteps)
            {
                Flush();
            }
        }

        void Flush()
        {
            if (!Steps.empty())
            {
                OnSteps(Steps.data(),
                        static_cast<int32_t>(Steps.size()),
                        Changes.data(),
                        static_cast<int32_t>(Changes.size()),
                        Code.data(),
                        static_cast<int32_t>(Code.size()),
                        Bytes.data(),
                        static_cast<int32_t>(Bytes.size()));
            }

            Steps.clear();

            Changes.clear();

            Code.clear();

            Bytes.clear();
        }
    };

    bool __fastcall OnInstruction(uintptr_t context, ICursorView::MemoryWatchpointResult const&, IThreadView const* thread)
    {
        auto& session = *reinterpret_cast<InstructionSession*>(context);

        if (!session.IsWatched(*thread))
        {
            return false;
        }

        auto const programCounter = static_cast<uint64_t>(thread->GetProgramCounter());

        if (!session.IsStarted)
        {
            if (session.EntryAddress != 0 && programCounter != session.EntryAddress)
            {
                return false;
            }

            session.IsStarted = true;
        }

        auto const& position = thread->GetPosition();

        auto const depth = session.GetDepth(position);

        if (depth < 0)
        {
            session.Stop(FrameReturned);

            return false;
        }

        if (depth == 0 || session.IsIncludingCallees)
        {
            session.Record(*thread, position, programCounter, depth);
        }

        if (session.Depth < 0)
        {
            session.Stop(FrameReturned);
        }
        else if (session.MaximumSteps != 0 && session.Recorded >= session.MaximumSteps)
        {
            session.Stop(StepLimitReached);
        }

        return false;
    }

    void __fastcall OnInstructionCallReturn(uintptr_t context, GuestAddress, GuestAddress fallThrough, IThreadView const* thread)
    {
        auto& session = *reinterpret_cast<InstructionSession*>(context);

        if (!session.IsWatched(*thread) || (!session.IsStarted && session.EntryAddress != 0))
        {
            return;
        }

        auto const& position = thread->GetPosition();

        if (static_cast<uint64_t>(fallThrough) != 0)
        {
            session.Depth++;

            session.CallPosition = position;

            return;
        }

        session.Depth--;

        session.ReturnPosition = position;

        if (session.Depth < 0 && session.IsStarted && session.RecordedPosition == position)
        {
            session.Stop(FrameReturned);
        }
    }

    ReadResult ReplayInstructions(IReplayEngine&      engine,
                                  Position const&     start,
                                  Position const&     end,
                                  InstructionSession& session,
                                  ProgressCallback    progress,
                                  volatile int32_t*   cancel)
    {
        std::unique_ptr<ICursor, Deleter<ICursor>> cursor{ engine.NewCursor() };

        if (!cursor)
        {
            return CursorNotCreated;
        }

        session.Cursor = cursor.get();

        ReplayState state{ cursor.get(), progress, cancel, {} };

        state.Threads.push_back(ThreadProgress{ session.Thread,
                                                static_cast<uint64_t>(start.Sequence),
                                                static_cast<uint64_t>(end.Sequence),
                                                -1 });

        if (!cursor->AddMemoryWatchpoint(MemoryWatchpointData{ static_cast<GuestAddress>(0), UserAddressLimit, DataAccessMask::Execute }))
        {
            return ReplayFailed;
        }

        cursor->SetEventMask(EventMask::MemoryWatchpoint);
        cursor->SetExceptionMask(ExceptionMask::None);
        cursor->SetMemoryWatchpointCallback(OnInstruction, reinterpret_cast<uintptr_t>(&session));
        cursor->SetCallReturnCallback(OnInstructionCallReturn, reinterpret_cast<uintptr_t>(&session));
        cursor->SetReplayProgressCallback(OnProgress, reinterpret_cast<uintptr_t>(&state));
        cursor->SetReplayFlags(ReplayFlags::ReplaySegmentsSequentially | ReplayFlags::ReplayAllSegmentsWithoutFiltering);
        cursor->SetPosition(start);

        while (true)
        {
            auto const result = cursor->ReplayForward(end);

            if (result.StopReason == EventType::Error)
            {
                return ReplayFailed;
            }

            if (result.StopReason == EventType::Interrupted)
            {
                if (session.IsStopped)
                {
                    break;
                }

                return Cancelled;
            }

            if (result.StopReason == EventType::Position
                || result.StopReason == EventType::StepCount
                || result.StopReason == EventType::Process
                || result.StepsExecuted == StepCount::Zero)
            {
                break;
            }
        }

        session.Flush();

        if (progress != nullptr && state.Threads[0].LastPercent != 100)
        {
            progress(session.Thread, 100);
        }

        return Success;
    }
}

extern "C"
{
    int32_t OpenTrace(const wchar_t* replayLibraryPath, const wchar_t* tracePath, void** trace)
    {
        *trace = nullptr;

        auto const library = LoadLibraryExW(replayLibraryPath,
                                            nullptr,
                                            LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_DEFAULT_DIRS);

        if (library == nullptr)
        {
            return LibraryNotLoaded;
        }

        auto const create = reinterpret_cast<CreateReplayEngineFunction>(GetProcAddress(library, "CreateReplayEngine"));

        if (create == nullptr)
        {
            return EntryPointNotFound;
        }

        IReplayEngine* rawEngine = nullptr;

        if (create(rawEngine, __uuidof(IReplayEngineView)) != 0 || rawEngine == nullptr)
        {
            return EngineNotCreated;
        }

        auto result = std::make_unique<Trace>();

        result->Engine.reset(rawEngine);

        if (!result->Engine->Initialize(tracePath))
        {
            return TraceNotOpened;
        }

        ReadModules(*result->Engine, *result);

        *trace = result.release();

        return Success;
    }

    int32_t GetModuleCount(void* trace)
    {
        return static_cast<int32_t>(static_cast<Trace*>(trace)->Modules.size());
    }

    bool GetModule(void* trace, int32_t index, wchar_t* name, int32_t nameLength, uint64_t* address, uint64_t* size)
    {
        auto const& modules = static_cast<Trace*>(trace)->Modules;

        if (index < 0 || static_cast<size_t>(index) >= modules.size() || nameLength <= 0)
        {
            return false;
        }

        auto const& module = modules[index];

        wcsncpy_s(name, nameLength, module.Name.c_str(), _TRUNCATE);

        *address = module.Address;
        *size = module.Size;

        return true;
    }

    int32_t ReadCallTree(void*                  trace,
                         const uint32_t*        threadIds,
                         int32_t                threadCount,
                         const uint64_t*        instanceMethods,
                         int32_t                instanceMethodCount,
                         const uint64_t*        excludedFunctions,
                         int32_t                excludedFunctionCount,
                         const HookFunction*    hookFunctions,
                         int32_t                hookFunctionCount,
                         const FunctionRange*   functionRanges,
                         int32_t                functionRangeCount,
                         CallChunkCallback      onChunk,
                         CallEndCallback        logCallEnds,
                         CallSpanCallback       logSpans,
                         HookCallback           onHook,
                         StubCallback           resolveStub,
                         ProgressCallback       progress,
                         volatile int32_t*      cancel,
                         void**                 tree)
    {
        *tree = nullptr;

        auto& engine = *static_cast<Trace*>(trace)->Engine;

        auto result = std::make_unique<CallTree>();

        for (int32_t index = 0; index < threadCount; index++)
        {
            result->Threads.insert(threadIds[index]);
        }

        for (int32_t index = 0; index < instanceMethodCount; index++)
        {
            result->InstanceMethods[instanceMethods[index] & InstanceAddressMask]
                = static_cast<uint8_t>(instanceMethods[index] >> InstanceRegisterShift);
        }

        for (int32_t index = 0; index < excludedFunctionCount; index++)
        {
            result->Excluded.insert(excludedFunctions[index]);
        }

        result->OnChunk = onChunk;

        result->LogCallEnds = logCallEnds;

        result->LogSpans = logSpans;

        result->OnHook = onHook;

        result->ResolveStub = resolveStub;

        result->FunctionRanges = std::span<FunctionRange const>(functionRanges, functionRangeCount);

        for (int32_t index = 0; index < hookFunctionCount && onHook != nullptr; index++)
        {
            auto& hooked = result->HookFunctions[hookFunctions[index].Address];

            hooked.EventMask |= hookFunctions[index].EventMask;

            hooked.HookMask = hookFunctions[index].HookMask;
        }

        auto const status = ReplayTrace(engine,
                                        result->Threads,
                                        OnCallReturn,
                                        result->FunctionRanges.empty() ? nullptr : OnIndirectJump,
                                        OnGap,
                                        reinterpret_cast<uintptr_t>(result.get()),
                                        progress,
                                        cancel);

        if (status != Success)
        {
            return status;
        }

        for (auto& [threadId, stack] : result->Stacks)
        {
            auto const last = result->Clocks.find(threadId);

            if (last == result->Clocks.end())
            {
                continue;
            }

            for (auto frame = stack.rbegin(); frame != stack.rend(); ++frame)
            {
                result->RecordSpan(*frame, threadId, last->second, 0);

                Release(*result, *frame, nullptr, 0, last->second);
            }
        }

        result->FlushSpans();

        result->Spans = {};
        result->Clocks.clear();

        result->Stacks.clear();
        result->Index.clear();

        result->FunctionRanges = {};
        result->NodeFunctions = {};

        if (result->OnChunk != nullptr)
        {
            for (auto& [key, function] : result->CallLogChunks)
            {
                Flush(*result, function);
            }
        }

        result->CallLogChunks.clear();
        result->Columns = {};

        *tree = result.release();

        return Success;
    }

    int32_t WatchMemory(void*             trace,
                        const WatchRange* ranges,
                        int32_t           rangeCount,
                        uint32_t          accessMask,
                        uint64_t          startSequence,
                        uint64_t          endSequence,
                        WatchHitCallback  onHits,
                        ProgressCallback  progress,
                        volatile int32_t* cancel,
                        int32_t*          watched)
    {
        *watched = 0;

        auto& engine = *static_cast<Trace*>(trace)->Engine;

        auto const first = engine.GetFirstPosition();

        auto const last = engine.GetLastPosition();

        auto const start = startSequence == 0
                           ? first
                           : Position{ static_cast<SequenceId>(startSequence), StepCount::Zero };

        auto const end = endSequence == 0 || endSequence >= static_cast<uint64_t>(last.Sequence)
                         ? last
                         : Position{ static_cast<SequenceId>(endSequence), StepCount::Zero };

        WatchSession session;

        session.OnHits = onHits;

        return ReplayWatch(engine,
                           ranges,
                           rangeCount,
                           static_cast<DataAccessMask>(accessMask),
                           start,
                           end,
                           session,
                           progress,
                           cancel,
                           *watched);
    }

    int32_t WatchInstructions(void*                   trace,
                              uint32_t                thread,
                              uint64_t                startSequence,
                              uint64_t                startSteps,
                              uint64_t                endSequence,
                              uint64_t                endSteps,
                              uint64_t                entryAddress,
                              uint32_t                flags,
                              uint64_t                maximumSteps,
                              InstructionStepCallback onSteps,
                              ProgressCallback        progress,
                              volatile int32_t*       cancel,
                              uint32_t*               outcome)
    {
        *outcome = ReachedEnd;

        auto& engine = *static_cast<Trace*>(trace)->Engine;

        auto session = std::make_unique<InstructionSession>();

        session->OnSteps = onSteps;

        session->Thread = thread;

        session->EntryAddress = entryAddress;

        session->IsIncludingCallees = (flags & IncludeCalleeSteps) != 0;

        session->MaximumSteps = maximumSteps;

        Position const start{ static_cast<SequenceId>(startSequence), static_cast<StepCount>(startSteps) };

        auto const end = endSequence == 0
                         ? engine.GetLastPosition()
                         : Position{ static_cast<SequenceId>(endSequence), static_cast<StepCount>(endSteps) };

        auto const status = ReplayInstructions(engine, start, end, *session, progress, cancel);

        *outcome = session->Outcome;

        return status;
    }

    uint64_t ReadTraceMemory(const void* view, uint64_t address, void* destination, uint64_t size)
    {
        if (view == nullptr || destination == nullptr || size == 0)
        {
            return 0;
        }

        return ReadMemory(*static_cast<IThreadView const*>(view), address, destination, static_cast<size_t>(size));
    }

    bool WatchFrame(void* session, uint32_t thread, uint64_t frame)
    {
        return session != nullptr && static_cast<CallTree*>(session)->WatchFrame(thread, frame);
    }

    uint32_t GetHookFrames(void* session, uint32_t thread, HookFrame* frames, uint32_t capacity)
    {
        return session == nullptr ? 0 : static_cast<CallTree*>(session)->GetFrames(thread, frames, capacity);
    }

    int32_t GetCallNodeCount(void* tree)
    {
        return static_cast<int32_t>(static_cast<CallTree*>(tree)->Nodes.size());
    }

    void GetCallNodes(void* tree, CallNode* nodes, int32_t count)
    {
        auto const& source = static_cast<CallTree*>(tree)->Nodes;

        auto const copied = std::min(static_cast<size_t>(count), source.size());

        std::copy_n(source.begin(), copied, nodes);
    }

    void CloseCallTree(void* tree)
    {
        delete static_cast<CallTree*>(tree);
    }

    void CloseTrace(void* trace)
    {
        delete static_cast<Trace*>(trace);
    }
}
