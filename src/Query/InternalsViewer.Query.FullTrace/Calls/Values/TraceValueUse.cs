using InternalsViewer.Query.FullTrace.Arguments;
using InternalsViewer.Query.FullTrace.Calls.Values.Enums;
using InternalsViewer.Query.FullTrace.Symbols.Signatures.Enums;

namespace InternalsViewer.Query.FullTrace.Calls.Values;

public sealed record TraceValueUse(ulong FunctionAddress,
                                   ulong InstanceAddress,
                                   string Location,
                                   int CallCount,
                                   TraceValueCall First,
                                   TraceValueCall Last)
{
    internal TraceValueRole GetRole(FunctionType? type) => Location switch
    {
        ArgumentLayout.ThisRegisterName when type == FunctionType.Member 
            => TraceValueRole.CalledOn,
        ArgumentLayout.ReturnRegisterName
            => TraceValueRole.Returned,
        _ => TraceValueRole.Passed
    };
}
