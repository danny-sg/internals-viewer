---
name: testing
description: Running and writing tests for Internals Viewer. Use when running the test suite or a single test, adding a test project or test class, interpreting test failures, or deciding whether a failure is a real regression or an environmental one.
---

# Testing

xUnit throughout, one test project per source project, all under `src/Tests/`. `ImplicitUsings` is on and
there is a global `using Xunit`, so test files need no using block for the framework.

## Running tests

```bash
dotnet test src/Tests/InternalsViewer.Internals.Tests -p:Platform=x64
```

`InternalsViewer.UI.App.Tests` targets `net11.0-windows` and references the app project, so it needs the MSIX
opt-out as well — without it the reference build runs the app's packaging step, which fails on most machines.

Run it in Release and into separate output folders. A test run defaults to Debug, and a Debug build of the app without
MSIX tooling deletes the `.appxrecipe` Visual Studio deploys from. The app then fails at startup until it is rebuilt and
deployed in Visual Studio. Keep `OutDir` relative and keep the single quotes in Git Bash:

```bash
dotnet build src/Tests/InternalsViewer.UI.App.Tests -c Release -p:Platform=x64 -p:EnableMsixTooling=false '-p:OutDir=bin\verify\' '-p:IntermediateOutputPath=obj\verify\'
```

```bash
dotnet test src/Tests/InternalsViewer.UI.App.Tests -c Release -p:Platform=x64 -p:EnableMsixTooling=false '-p:OutDir=bin\verify\' '-p:IntermediateOutputPath=obj\verify\' --no-build
```

A single class or method:

```bash
dotnet test src/Tests/InternalsViewer.Query.Tests --filter "FullyQualifiedName~XmlEventParserTests"
```

```bash
dotnet test src/Tests/InternalsViewer.Query.Tests --filter "FullyQualifiedName~XmlEventParserTests.Parses_File_Event"
```

Do not run the whole suite after a mechanical change such as a rename or a namespace move — build to confirm
it compiles, batch the remaining work, and run the suite once at the end.

## Benchmarks

`InternalsViewer.Query.FullTrace.Benchmarks` guards the allocations on the Full Trace hot paths:

- The string functions that run once for every PDB symbol at load. Building and reading the symbol table, signature
  parsing, the name lookups in the function scan (category rules, iterator, plan node, buffer pool and allocation
  functions) and the type name helpers. The symbols come from `Symbols/SymbolSampleList`.
- The callbacks the replay makes for every event. Spans, call ends, locators, stack arguments, hook dispatch and the
  hooks themselves, watch hits and call chunk compression.

Each benchmark runs a batch and reports per symbol or per event, so the Allocated column is the figure to compare. A zero
must stay zero. A figure that grows means a new allocation on the path.

The zeros are also guarded by tests in `InternalsViewer.Query.FullTrace.Tests`, which CI runs with the unit tests. They
are the `*_Does_Not_Allocate` tests and `LocatorHookTests.Following_A_Page_Handle_Allocates_The_Same_As_A_Direct_Read`.
`AllocationHelper.GetAllocatedBytes` runs an action three times to warm it, then counts the bytes one more run allocates
on the current thread. Build what the action needs, such as argument arrays, outside it.

```bash
dotnet run -c Release --project src/Tests/InternalsViewer.Query.FullTrace.Benchmarks -- --filter "*"
```

- Filter on a class or method with `--filter "*FunctionSignature*"`. `--job Dry` runs each benchmark once, which checks
  the setups. Its figures come from one cold call, so compare a full run.
- It uses BenchmarkDotNet 0.16.0-preview.2. The 0.15 releases do not recognise .NET 11 and fail in their SDK validator.
  Move to a stable release once one supports .NET 11.
- Results go to `BenchmarkDotNet.Artifacts` in the current folder unless `--artifacts <folder>` is given.
- Compare timings only between runs on the same machine with nothing else running. On 2026-12-01 an unchanged benchmark
  moved from 42 ns to 78 ns between two runs on one machine.

Allocated per symbol or per event, from full runs on 2026-12-01:

| Benchmark | Allocated |
| --- | --- |
| `SymbolTableBenchmarks` | Build 119 B, read names 3 B, read parsed signatures 65 B |
| `FunctionSignatureBenchmarks` | 0 for parse, hash parameters and function type |
| `ReplayFunctionScanBenchmarks.Scan_Functions` | 349 B |
| `FunctionClassificationBenchmarks` | 0, except `Classify_Allocation_Function` 12 B for the allocator records it returns |
| `CategoryRuleTableBenchmarks`, `TypeNameTextBenchmarks`, `ArgumentValueBenchmarks`, `LocatorTypeBenchmarks` | 0 |
| `TraceHookDispatcherBenchmarks`, `PlanNodeHookBenchmarks` | 0 |
| `AddressMapHookBenchmarks` | Visit 0, map heap objects 429 B, map stack objects 192 B |
| `LocatorHookBenchmarks` | 20 B for entry, return and page handle reads |
| `StackArgumentHookBenchmarks.Capture_Stack_Arguments` | 40 B |
| `ReplayCallLogBenchmarks` | Call ends 65 B, locators 34 B, stack arguments 43 B |
| `ReplaySpansBenchmarks.Add_Call_Spans` | 38 B |
| `WatchHitStoreBenchmarks.Add_Watch_Hits` | 16 B |
| `TraceCallStoreBenchmarks.Compress_Call_Blocks` | 1 B |

## Test projects

| Project | Covers |
| --- | --- |
| `InternalsViewer.Internals.Tests` | Storage engine internals. Split into `UnitTests/` and `IntegrationTests/`, with shared helpers in `Helpers/` |
| `InternalsViewer.Query.Tests` | Event parsing, plan parsing, query export, log records |
| `InternalsViewer.Query.FullTrace.Tests` | Full Trace replay and hooks, call log, memory, timeline, compilation, export and symbols |
| `InternalsViewer.Query.FullTrace.InstructionHistory.Tests` | The Instruction History plugin |
| `InternalsViewer.Mcp.Tests` | The MCP server's tools, documents, prompts and hosting |
| `InternalsViewer.Connection.BackupFile.Tests` | Backup file reading. Has its own `RequiresFileFact`/`RequiresFileTheory` |
| `InternalsViewer.UI.App.Tests` | Extracted UI logic plus headless SkiaSharp pixel tests that render into an `SKBitmap` |
| `InternalsViewer.UI.Graph.Tests` | The graph layout engine: router, link layout, refiner, scene builder, the recorded scene budgets and copied layouts. Builds without the app |
| `InternalsViewer.Internals.Tests.VerificationTool` | Console tool, not a test project |
| `InternalsViewer.Query.FullTrace.Benchmarks` | BenchmarkDotNet console app, not a test project. See Benchmarks below |

## Conventions

- Method names are `Verb_Describes_Behaviour` — `Parses_File_Event`, `Can_Run_Simple_Query`.
- Test folders and namespaces mirror the source project's folders, so a test for `Events\Locks\LockGrouper` lives in
  `Events\Locks`. `InternalsViewer.Internals.Tests` and `InternalsViewer.Query.Tests`
  keep `UnitTests\` and `IntegrationTests\` roots with the mirror beneath each. A test with no single subject type, such
  as a whole-backup read or a columnstore probe, sits at the root of its project or split, or in the area folder.
- The app project grants `InternalsVisibleTo` to its test project, so internal types are testable directly.

## Tests that need external resources

Several tests are gated on resources that are not in the repo, and skip or fail rather than run:

- `RequiresConnectionStringFact` / `RequiresConnectionStringTheory` — skips unless the named connection string
  is present in **user secrets**. `ConnectionStringHelper` reads it from there, not from an appsettings file.
- `RequiresFileFact` — skips unless a data file is present. `TestDatabase.mdf` under
  `IntegrationTests/Test Data/` is checked in; larger backup fixtures are not.
- `QueryRunnerTests.Can_Run_Simple_Query` is a genuine integration test: it needs a live SQL Server and
  symbols in `C:\Symbols`. Without a server it fails after roughly a 15-second timeout. That is
  environmental, not a regression. `Invalid_Query_Gives_IsSuccess_False` passes trivially in the same case.
- `QueryPageReaderTests.Reading_A_Page_Stays_Within_Its_Allocation_Budget` in the Internals integration tests reads 32
  pages of `master` through `QueryPageReader` with the `Local` connection string, and fails above 8 KB a page. It measured
  6.0 KB a page on 2026-12-01. Reading the value with `GetString` put it at 94 KB, and reading rows with `ReadAsync` at
  80 KB. It counts every thread, because SqlClient continues on pool threads, so its collection runs on its own.

## Baselines — failures that are already on main

Check against these before treating a red test as something you broke. Counts grow as tests are added, so compare
the failing test names where they are listed.

| Project | Last count | Known failures |
| --- | --- | --- |
| `InternalsViewer.Internals.Tests` | 736 of 749 (2026-11-19) | See below |
| `InternalsViewer.Query.Tests` | 433 of 434 (2026-11-19) | `QueryRunnerTests.Can_Run_Simple_Query` without a live server |
| `InternalsViewer.Query.FullTrace.Tests` | 2270 of 2270 (2026-12-08, Release) | None |
| `InternalsViewer.Connection.BackupFile.Tests` | 53 of 59 (2026-11-19) | Not yet named |
| `InternalsViewer.UI.App.Tests` | 962 of 964 (2026-11-30) | Two `TraceMemoryPaneTests` click tests, off by 3 bytes |
| `InternalsViewer.Mcp.Tests` | 247 of 249 (2026-11-30) | `MemoryToolsTests.Memory_Map_Groups_By_The_Memory_Object_An_Allocation_Came_From` and `Memory_Map_Groups_By_Class_And_Lists_The_Matching_Entries` |
| `InternalsViewer.Query.FullTrace.InstructionHistory.Tests` | 49 (2026-11-19) | None |

`InternalsViewer.Internals.Tests` failures:

- 8 `DateTimeConverterTests` cases and the sql_variant `DataConverterTests` case (locale formatting).
- `AllocationUnitProviderTests.Can_Get_AllocationUnit`.
- Three tests pinned to values that have since changed: `TableStructureProviderTests.Can_Get_TableStructure_With_Uniqueifier`,
  `QueryPageReaderTests.Can_Read_Database_Page` and `RecordReaderTests.Can_Read_Objects_Table`.
- Without the lab server, the live-server integration tests also fail on timeouts.

A "Test host process crashed" abort after every test has reported is common in `InternalsViewer.Query.Tests`. The
counts printed before it are valid.

Run `InternalsViewer.Query.FullTrace.Tests` in Debug. The preview layouts are only copied to the output in Debug builds, so a
Release run fails the tests that depend on preview lines, mostly in `EngineLayoutTests` and `TraceTreeTests`. On
2026-12-08 the previews were promoted and none did. While Visual Studio is open, build
into separate folders (`'-p:OutDir=bin\verify-debug\' '-p:IntermediateOutputPath=obj\verify-debug\'`) so the two
builds do not write the same `obj` files.
