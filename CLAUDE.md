# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

Internals Viewer is a visualisation tool for the SQL Server storage engine: it reads pages, records,
allocation structures and metadata directly, replays query execution against them, and draws the result
in a WinUI 3 desktop app.

## Build

The solution is `src/InternalsViewer.slnx` (.NET 11). Most projects are `x64`-only — `InternalsViewer.UI.App`
and the native `InternalsViewer.Query.DiaBridge` never build under `Any CPU`.

```bash
dotnet build src/InternalsViewer.slnx -p:Platform=x64
```

Visual Studio deploys the app from `src/InternalsViewer.UI.App/bin` and `obj`, and a command-line build of the app
into those folders breaks the deployed layout. Check the app through its test project instead, in Release and into
separate output folders (this also works when the full solution build trips over MSIX tooling):

```bash
dotnet build src/Tests/InternalsViewer.UI.App.Tests -c Release -p:Platform=x64 -p:EnableMsixTooling=false '-p:OutDir=bin\verify\' '-p:IntermediateOutputPath=obj\verify\'
```

- Never build the app in Debug with `EnableMsixTooling=false`. It deletes the `.appxrecipe` Visual Studio deploys from,
  and the app then fails at startup until it is rebuilt and deployed in Visual Studio.
- Keep `OutDir` relative so each project gets its own folder. In Git Bash keep the single quotes, or the backslashes
  are lost and the build lands in the default folders.

Docs site (VitePress, in `docs/internalsviewer.com`) — `npm run docs:build` also acts as the link check:

```bash
npm run docs:build --prefix docs/internalsviewer.com
```

For running tests, see the `testing` skill.

## Architecture

Layered, with dependencies pointing inwards. `InternalsViewer.Internals` is the core and depends on nothing
else in the solution.

- **`InternalsViewer.Internals`** — storage engine internals. Pages, records, allocation chains, compression,
  columnstore segment decoding, metadata. Everything reachable through DI via `RegisterServices()`.
- **`InternalsViewer.Query`** — Extended Events capture, execution plan parsing, callstack resolution.
  Plan types live under `Plans/` (`Model/`, `Operators/`, `Joins/`, `Parsers/`, and the predicate model in `Predicates/`,
  `Search/`, `Text/`, `Values/`); event types under `Events/`.
- **`InternalsViewer.Query.FullTrace`** — Full Trace: records SQL Server with Time Travel Debugging (TTD is found in the
  WinDbg installation), replays the trace through the native bridge and builds the call tree, timeline and call log.
  Query owns the recorder interfaces and the run export, and FullTrace plugs into both through
  `RegisterFullTraceServices()`.
- **`InternalsViewer.Connection.BackupFile`** — reads pages straight out of `.bak` files (MTF container,
  compressed and striped backups included).
- **`InternalsViewer.Connection.Sandbox`**, **`InternalsViewer.TransactionLog`** — supporting connection and
  log-reading layers.
- **`InternalsViewer.Query.DiaBridge`** — native C++ (`.vcxproj`) shim over the DIA SDK for PDB symbol
  resolution. The shipped binary is the checked-in copy under `src/runtimes/win-x64/native`.
- **`InternalsViewer.Query.TimeTravelBridge`**, **`InternalsViewer.Query.TimeTravelHost`** — native C++ over the TTD
  replay API, and the elevated helper (`Time Travel Trace.exe`) that records SQL Server. Shipped the same way.
- **`InternalsViewer.Internals.Metadata.SourceGenerators`** — source generator for metadata types.
- **`InternalsViewer.UI.Graph`** — the graph layout engine behind the Query Tree (placement, routing, line refinement),
  on its own model and plain `net11.0`. It knows nothing of the app. The app sizes the boxes and maps them in and out.
- **`InternalsViewer.UI.App`** — WinUI 3 app. MVVM: `Views/` (XAML) → `ViewModels/` → `Models/`, with
  SkiaSharp-based custom drawing in `Controls/`. Tabs are dockable documents.

Notes that apply to only one project live in a `CLAUDE.md` inside that project — see
[src/InternalsViewer.UI.App/CLAUDE.md](src/InternalsViewer.UI.App/CLAUDE.md). Those load automatically when
files in that folder are read, so keep project-specific detail there rather than here.

### Where code goes

- **The app is display only.** Code that traces, records, parses or drives a debugger goes in `InternalsViewer.Query` or
  `InternalsViewer.Query.FullTrace`, even when only the app calls it.
- **Engine names and offsets are data, not code.** Class and function names, offsets, field formats and stage markers go
  in the `.definition.psv` files under `definitions/` at the repository root. Code keeps only the mechanics.
- **Version detail lives with the data.** A reader gets offsets from the store's `Layout`. Never add a version, shift or
  offset parameter to a reader, and never compute an offset in the app.
- **Storage engine sizes come from `InternalsViewer.Internals`** (`PageData.Size`, `PageAddress.Size`, etc.), not from
  local constants. Make one public there if it is missing.
- **The native bridges stay generic.** Reading a SQL Server structure is a C# `ITraceHook` over `ITraceMemory`, not
  native code.
- **Plugins are pure.** The app never names a plugin. A plugin builds its controls in C#, registers through the contracts
  in `InternalsViewer.UI.Plugins`, and reads the replay through its own hooks. Full Trace only takes generic additions
  to the hook and replay mechanism for a plugin.
- **Export only what cannot be recreated.** Anything that can be computed from other exported data is resolved on load.
- **Use what the engine reports over what can be derived.** A heuristic is only a fallback for data that is missing.

## Code style

Project code style rules are in [.github/copilot-instructions.md](.github/copilot-instructions.md), shared with
GitHub Copilot so there is one source of truth:

@.github/copilot-instructions.md

Additional conventions for this repository:

- **Comments belong to the author of the code.** Do not add explanatory comments to code you write, and never
  edit or "finish" a comment someone else wrote — only point out one that has become inaccurate.
- XML doc `<summary>` is a single sentence with **no** full stop; put detail in `<remarks>`.
- Leave a blank line between non-trivial statements, including consecutive `var` declarations and
  multi-statement `switch` case bodies.
- UI display strings are Title Case ("Bit Pack Entries", not "Bit pack entries").
- Never use "..." in documentation or prose — write "etc." instead. This does not apply to code.
- Prefer short sentences over semicolons in prose.

## Making changes

- Keep a change to its task. No renames, reformatting or sweeps outside it unless asked, even to bring older code in
  line with a rule here.
- Look for an existing helper, constant or definition file before adding one.
- Never weaken, skip or delete a test to make it pass. A new test should fail without the change it covers.
- Do not swallow exceptions or fall back to a default silently.
- Ask before adding a NuGet package.

## Security

- **The MCP server (`InternalsViewer.Mcp`) is read-only.** A tool may read the loaded run, read pages over the
  document's existing connection and navigate the app. No tool takes a connection string, server or database name,
  runs a query, records a trace or changes settings.
- **Secrets are encrypted at rest.** A secret saved through `SettingsService` goes through `PasswordProtection.Protect`
  and `Unprotect` (DPAPI, current user). Never store one in clear.

## Docs and published material

- The user guide (`docs/user-guide`, `docs/tutorial`) describes what the user sees, never how it is built. No pixels,
  sizes, caps, timers or class names. Implementation belongs in the deep dives, and even there a design decision is
  explained without benchmark timings.
- Do not call the batch and columnstore filter routines "kernels". Say routine, function or path.
- Published material (docs, skills, MCP instructions) has no personal details such as user names or machine paths, and
  never mentions decompiling, disassembly or reverse engineering. Engine knowledge comes from Microsoft's public symbols,
  the names themselves and observed behaviour.
- The Contributors section of the README names the people who contributed, on purpose. It is the exception to the rule
  above, so keep the names and add each new contributor when their first pull request is merged.

## Line endings and encoding

Source files use **CRLF** line endings. Nothing in the repository enforces this (there is no `.editorconfig` or
`.gitattributes`), so every edit has to keep it:

- **Keep each file's existing line endings and BOM.** Most files are CRLF. A few are LF, and those stay LF. The UTF-8
  BOM is mixed across the repository, so a file keeps whatever it already has.
- **New files are CRLF.** The `Write` tool writes LF, so convert a file to CRLF after writing it, or create it from a
  script that writes `\r\n`.
- **`Edit` keeps line endings.** Prefer it for changes to existing files.
- **Never use `sed -i` or `perl` with `\n` in Git Bash on a CRLF file.** They leave mixed or LF endings behind.
- **For scripted edits use Python** with `open(path, encoding="utf-8", newline="")`. Normalise to `\n` to match text,
  then write back with the file's original ending and BOM.
- **Check before finishing.** `file <path>` reports `with CRLF line terminators` for a CRLF file. A file it reports
  without that, and that was CRLF before, has been broken.

## Known environmental build failures

These are tooling problems on some machines, not code regressions — do not chase them:

- `MSB6011` / `mspdbcmf.exe could not be found` (WinAppSdkCheckFastlinkPdb) during the UI.App x64 post-build.
- `WinAppSdkCreateAppStoreContainer` failing with `FileNotFound System.Security.Permissions 8.0.0.0`.
- `WMC9999 Object reference not set` / `WMC1509 No LocalAssembly parameter` in the XAML markup compiler,
  cascading into bogus `WMC0001 Unknown type` errors for App.xaml converters.

Passing `-p:EnableMsixTooling=false` avoids the packaging steps behind most of these.
