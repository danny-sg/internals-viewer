#pragma once

#include <cstdint>

extern "C"
{
    struct CallNode
    {
        int32_t  ParentIndex;
        uint64_t FunctionAddress;
        uint64_t InstanceAddress;
        uint64_t CallCount;
    };

    struct CallSpan
    {
        uint64_t FromSequence;
        uint64_t FromSteps;
        uint64_t ToSequence;
        uint64_t ToSteps;
        uint64_t FromInstructions;
        uint64_t ToInstructions;
        int32_t  ReplayNodeIndex;
        uint32_t Thread;
        uint32_t CallIndex;
        uint32_t Flags;
    };

    typedef void(__stdcall* ProgressCallback)(uint32_t thread, int32_t percent);

    typedef void(__stdcall* CallChunkCallback)(uint64_t functionAddress, uint64_t instanceAddress, const uint64_t* columns, int32_t calls);

    typedef void(__stdcall* CallEndCallback)(uint64_t functionAddress,
                                             uint64_t instanceAddress,
                                             uint32_t callIndex,
                                             uint64_t endSequence,
                                             uint64_t endSteps,
                                             uint64_t returnValue,
                                             uint32_t returned);

    typedef void(__stdcall* CallSpanCallback)(const CallSpan* spans, int32_t count);

    struct HookFunction
    {
        uint64_t Address;
        uint32_t EventMask;
        uint32_t HookMask;
    };

    struct FunctionRange
    {
        uint64_t Begin;
        uint64_t End;
        uint64_t Function;
    };

    struct HookFrame
    {
        uint64_t CallId;
        uint64_t StackPointer;
        uint64_t InstanceAddress;
        int32_t  ReplayNodeIndex;
    };

    struct HookEvent
    {
        uint64_t         FunctionAddress;
        uint64_t         InstanceAddress;
        uint64_t         CallId;
        uint64_t         Arguments[4];
        uint64_t         ReturnValue;
        uint64_t         StackPointer;
        uint64_t         ReturnAddress;
        uint64_t         Sequence;
        uint64_t         Steps;
        uint64_t         Instructions;
        int32_t          ReplayNodeIndex;
        uint32_t         CallIndex;
        uint32_t         Thread;
        uint32_t         Type;
        uint32_t         HookMask;
    };

    typedef void(__stdcall* HookCallback)(const HookEvent* hookEvent, const void* view, void* session);

    typedef int32_t(__stdcall* StubCallback)(const void* view, uint64_t address, uint64_t* registers, uint64_t* target);

    struct WatchRange
    {
        uint64_t Address;
        uint64_t Size;
    };

    struct WatchHit
    {
        uint64_t Sequence;
        uint64_t Steps;
        uint64_t Address;
        uint64_t ProgramCounter;
        uint32_t Thread;
        uint32_t Size;
        uint32_t Offset;
        uint32_t Type;
    };

    typedef void(__stdcall* WatchHitCallback)(const WatchHit* hits, int32_t count, const uint8_t* data, int32_t length);

    struct InstructionStep
    {
        uint64_t Sequence;
        uint64_t Steps;
        uint64_t ProgramCounter;
        uint32_t FirstChange;
        uint32_t ChangeCount;
        int32_t  Depth;
    };

    struct RegisterChange
    {
        uint32_t Register;
        uint64_t Low;
        uint64_t High;
    };

    struct InstructionCode
    {
        uint64_t Address;
        uint32_t Offset;
        uint32_t Length;
    };

    typedef void(__stdcall* InstructionStepCallback)(const InstructionStep* steps,
                                                     int32_t                stepCount,
                                                     const RegisterChange*  changes,
                                                     int32_t                changeCount,
                                                     const InstructionCode* code,
                                                     int32_t                codeCount,
                                                     const uint8_t*         bytes,
                                                     int32_t                byteCount);

    __declspec(dllexport) int32_t OpenTrace(const wchar_t* replayLibraryPath, const wchar_t* tracePath, void** trace);

    __declspec(dllexport) int32_t GetModuleCount(void* trace);

    __declspec(dllexport) bool GetModule(void*     trace,
                                         int32_t   index,
                                         wchar_t*  name,
                                         int32_t   nameLength,
                                         uint64_t* address,
                                         uint64_t* size);

    __declspec(dllexport) int32_t ReadCallTree(void*                  trace,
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
                                               void**                 tree);

    __declspec(dllexport) uint64_t ReadTraceMemory(const void* view, uint64_t address, void* destination, uint64_t size);

    __declspec(dllexport) int32_t WatchMemory(void*             trace,
                                              const WatchRange* ranges,
                                              int32_t           rangeCount,
                                              uint32_t          accessMask,
                                              uint64_t          startSequence,
                                              uint64_t          endSequence,
                                              WatchHitCallback  onHits,
                                              ProgressCallback  progress,
                                              volatile int32_t* cancel,
                                              int32_t*          watched);

    __declspec(dllexport) int32_t WatchInstructions(void*                   trace,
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
                                                    uint32_t*               outcome);

    __declspec(dllexport) bool WatchFrame(void* session, uint32_t thread, uint64_t frame);

    __declspec(dllexport) uint32_t GetHookFrames(void* session, uint32_t thread, HookFrame* frames, uint32_t capacity);

    __declspec(dllexport) int32_t GetCallNodeCount(void* tree);

    __declspec(dllexport) void GetCallNodes(void* tree, CallNode* nodes, int32_t count);

    __declspec(dllexport) void CloseCallTree(void* tree);

    __declspec(dllexport) void CloseTrace(void* trace);
}
