using InternalsViewer.Query.FullTrace.LayoutInference.Enums;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Evidence;

internal readonly record struct ValueObservation(ObservedValueType ValueType,
                                                 string? ClassName = null,
                                                 int Offset = 0,
                                                 IReadOnlyList<string>? Elements = null,
                                                 string? Text = null,
                                                 ulong Number = 0,
                                                 string? Site = null,
                                                 int Block = -1,
                                                 string? Interface = null);
