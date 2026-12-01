namespace InternalsViewer.Query.FullTrace.Benchmarks.Symbols;

internal readonly record struct SymbolSample(string Name, string Signature, string DecoratedName, bool IsFunction = true);
