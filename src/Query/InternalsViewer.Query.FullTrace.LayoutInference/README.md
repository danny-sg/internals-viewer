# Layout Inference

A console tool that works out the fields of SQL Server engine objects from Full Trace exports. Its results feed the
per-version layout files in `InternalsViewer.Query.FullTrace/Definitions` (`Layout_<version>.definition.psv`), which the
app uses to mark the fields of an object in memory.

The tool proposes lines and never edits a layout or definition file. A person reviews what it proposes and applies the
lines they approve. The `layout-review` skill in `.claude/skills/layout-review` covers that half.

It does three jobs:

1. **Layout inference.** Reads any Full Trace export and works out what every slot of every engine object held, what it
   pointed at and which function wrote it. It names the fields, finds the base classes and compares the result with the
   layout file.
2. **Probe capture.** Records queries that put known values in engine objects, such as `TOP (54321)`, against a database
   it creates and drops. A slot that holds a known value is identified for certain.
3. **Expression derivation.** Records families of queries that differ in one detail, such as `<` against `>`. It then
   names what changes with that detail: the parameters of compiled expression instructions, template arguments and the
   number fields of the operators a query is compiled into.

## Build and Run

```bash
dotnet build src/Query/InternalsViewer.Query.FullTrace.LayoutInference -p:Platform=x64
```

Build in Debug, the default. A Debug build of Full Trace includes the preview layout files, so the comparison sees the
lines that are still under review.

```
Usage: LayoutInference <Output Folder> [<Trace File Or Folder> etc.] [--symbols <Symbols Folder>]
                       [--capture] [--capture-expressions [--batch-size <Probes>]]
                       [--server <Connection String> [--probes <Probe Folder>] [--windbg <WinDbg Path>] [--keep]]
```

| Argument | What it does |
| --- | --- |
| `<Output Folder>` | Where captures and reports go. Every run reads its `Traces` and `Expressions` folders |
| `<Trace File Or Folder>` | More exports to read, as a file or a folder of `.ivtrace` files |
| `--symbols` | The symbol folder used to load the exports. `C:\Symbols` by default |
| `--capture` | Records the layout probes into `<Output Folder>\Traces` before reading |
| `--capture-expressions` | Records the expression probes that are not captured yet, or whose query changed |
| `--batch-size` | How many expression probes go in one recording. 20 by default |
| `--server` | The connection string of the SQL Server to capture against. Needed by both capture options |
| `--probes` | The folder of probe scripts. The `ProbeScripts` folder next to the tool by default |
| `--windbg` | The WinDbg installation, when the tool cannot find it |
| `--keep` | Leaves the probe database on the server after capturing, for a look afterwards |

A run that reads saved exports:

```bash
InternalsViewer.Query.FullTrace.LayoutInference.exe <Output Folder> <Folder Of Exports> <Another Export>.ivtrace
```

A run that captures the probes first:

```bash
InternalsViewer.Query.FullTrace.LayoutInference.exe <Output Folder> --capture --capture-expressions \
    --server "Server=.;Integrated Security=true;TrustServerCertificate=true"
```

## Layout Inference

Exports must include compilation and execution setup, so record them with Crop To Query off. Probes are always recorded
that way.

For each export the tool:

1. Loads the run with its memory history and address map.
2. Replays the writes to every 8-byte slot of every engine object. It sees each value a slot held and the function that
   wrote it.
3. Classifies each value. The value kinds are listed below.
4. Follows pointers to the object they lead to. A pointer into an object names the interface it lands on. A pointer to
   an allocation with no class is followed too, and its fields are named `<Class>+0x<Offset>` until a review names the
   structure.
5. Reads inheritance from the order constructors stamp virtual tables at +0x00, base first.
6. Names each field with the rules in the definition file. A pointer is named after the class it leads to. A field with
   no such name is named after the function that writes it, read as a verb and a type, such as `CreateBuffer`.
7. Compares every field with the layout the export's server version uses.

| Value Kind | What the slot held |
| --- | --- |
| Object | A pointer to an object of a known class |
| Self | A pointer into its own object. A pointer to its own slot is a list link |
| Owner | A pointer back to the object that led to this one |
| List | A pointer to a block of pointers to objects |
| Text | A pointer to a wide string |
| Virtual Table | A virtual table. At +0x00 it is the class's own. Further in, it names an interface of the class |
| Embedded | Another class's own virtual table, so an embedded member object starts there |
| Code | A pointer into the engine's code that is not a virtual table |
| Block | A pointer to an allocation with no class |
| Address | A value in the trace's heap range that no recorded allocation covers |
| Number | Anything else |

| Status | Meaning |
| --- | --- |
| Confirmed | The layout has the field and the evidence agrees |
| Typed | The layout has an untyped pointer and the tool found what it points at |
| Conflict | The layout and the evidence disagree |
| New | The layout has nothing at that offset |
| Not Seen | The layout has the field but no export wrote it |

Confidence is High when three or more instances agree, Medium for fewer instances or a numbered name, and Low when the
slot's values disagree. A known value from a probe is High with a single instance.

Each layout version found in the exports gets three files in the output folder, named after its layout file:

| File | What it holds |
| --- | --- |
| `<Layout>.report.txt` | Every class and field, layout classes first, for a person to read |
| `<Layout>.candidates.psv` | The proposed lines, unreviewed. Conflicts are left commented out |
| `<Layout>.evidence.json` | The same evidence, structured, for the review |

The evidence file is several megabytes. `.claude/skills/layout-review/scripts/layout_review.py` queries it by class,
status, function name or known value.

## Layout Probes

A layout probe is a `.sql` file in `ProbeScripts`. Directives in comments above the query say what to look for:

```sql
-- # Probe: Top
-- # Find: Top Count = 54321 in CQScanTop*
SELECT TOP (54321) Id, TextField
FROM   dbo.ClusteredTable;
```

- `-- # Probe: <Name>` names the probe and its export. Names must be unique.
- `-- # Find: <Field Name> = <Value> [in <Class Pattern>]` names any field that holds the value. Several can follow one
  probe. Without `in`, every class is searched.
- A value is a number (`54321` or `0xD431`), a page (`1:312`), text (`'Probe Sentinel Text'`, matched against the wide
  strings a field points to) or a catalog value in braces, such as `{dbo.ClusteredTable HoBt Id}` or `{Database Id}`.
  The catalog values are Object Id, Index Id, HoBt Id, Partition Id, Allocation Unit Id, First Page, Root Page and
  First IAM Page. A table name alone means its heap or clustered index.
- A query is one statement. Several probes in one file are separated with `GO`.

Choose values that cannot occur by chance. 54321 finds two fields. 100 finds dozens. Numbers are matched as 8 bytes at
8-byte offsets and as 4 bytes at 4-byte offsets, and pages as 6 bytes.

### Capturing

`--capture`:

1. Creates a database named `IVLayoutProbe_<yyyyMMdd_HHmmss>` on the server.
2. Runs the scripts in `ProbeScripts/Setup` in name order. They create and fill a small version of the demo database,
   with rowstore, columnstore and expression tables.
3. Reads the catalog: object, HoBt, partition and allocation unit ids, and the first, root and first IAM pages of every
   allocation unit.
4. Records each probe with Full Trace and writes `<Output Folder>\Traces\<Probe>.ivtrace`, replacing an earlier capture
   of that probe. Next to it goes `<Probe>.known.psv`, the values the probe should find with the catalog values filled in.
5. Drops the database, even when a probe fails or the run is cancelled with Ctrl+C. `--keep` leaves it.

A `.known.psv` next to any export is read, so known values work with exports recorded by hand too.

Probes only need capturing once for each SQL Server version. Later runs read the captured exports again, so capture
again only when a probe or setup script changes.

### Requirements

Capturing needs what Full Trace needs in the app:

- A SQL Server on this machine.
- WinDbg with Time Travel Debugging. `--windbg` gives its path when it is not found.
- The Time Travel Debugging licence accepted.
- Elevation. Run the tool from an elevated prompt, or Windows asks once per recording.

Recording can restart the SQL Server service, so capture against a server where that is safe. When a recording fails
and the server stops answering, the tool starts the service if it is stopped, waits up to 10 minutes for it and records
once more. When the server does not come back the run stops. Capture again to carry on.

## Expression Probes

Expression probes are `.sql` files in `ProbeScripts/Expressions`. Each batch in a file is a family of queries that
differ in one detail:

```sql
-- # Expressions: Comparison
-- # Variant: Less Than = <
-- # Variant: Equal = =
-- # Variant: Greater Than = >
-- # Values: Int = IntValue | 7
-- # Values: VarChar = VarcharValue | 'Probe Text'
SELECT IIF({1} {Variant} {2}, 1, 0)
FROM   dbo.ExpressionTable;
```

- `-- # Expressions: <Family>` names the family.
- `-- # Variant: <Label> = <Text>` is one variant, put in the query at `{Variant}`. A family needs at least two.
- `-- # Values: <Context> = <Value 1> | <Value 2> etc.` is an optional context, filling `{1}`, `{2}`, etc. in the query.
  Contexts keep the comparison like for like, such as each data type on its own.
- Every context runs with every variant. Each pair is one probe, named `<Family> - <Context> - <Variant>`, or
  `<Family> - <Variant>` in a family with no contexts.

The setup table `dbo.ExpressionTable` has one row and every column allows NULL, so tests such as `IS NULL` are not
folded away at compile time.

### Batched Capture

A recording has a large fixed cost: the service restart, attaching, and loading the trace. `--capture-expressions`
spreads it by recording several probes in one trace, 20 by default or as many as `--batch-size` gives.

- Each probe runs as its own batch, and the plan cache is cleared between them so every probe compiles.
- The `Batch` line in the definition file names the function that runs one batch (`process_request`). Each probe's
  window in the trace is the span of one call to it.
- A trace of N probes must hold 2N - 1 such spans: probe, plan cache clear, probe, etc. When it does not, or when any
  probe in it fails, the batch is recorded again in two halves.
- The traces are `<Output Folder>\Expressions\Batch_<Time>.ivtrace`. Each probe gets its own files next to them:

| File | What it holds |
| --- | --- |
| `<Probe>.expression.psv` | The probe's family, context, variant and query, the trace that holds it and its window |
| `<Probe>.programs.psv` | The compiled expression programs read from the probe's window |
| `<Probe>.operators.psv` | The operator objects read from the probe's window |

A probe is skipped on the next capture while its query is unchanged and its trace exists. A batch trace no probe reads
any more is deleted at the end of a capture.

The programs and operator files are read in place of the trace, so a derivation does not load hundreds of traces again.
Delete one to read its trace again. Both are read again when they are older than the trace, and the operator file is
also read again when the `Operator` lines change.

### Derivation

Every run derives from the probes in `<Output Folder>\Expressions`. Within each family and context, whatever is the same
in every variant is background. What is left changes with the variant, and is named after it:

- **Expression parameters.** The programs are paired by the object that holds them and aligned by instruction handler.
  A parameter of the same handler that differs between variants is named, such as a comparison mask. Rules merge per
  handler, and handlers of one template that agree become one template pattern. They are proposed as `Match` lines for
  `CompilationTree_All.definition.psv`.
- **Template arguments.** Handlers of one template that differ in one numeric template argument name that argument, such
  as the operation of `CTEsArith<Op, etc.>`. They are proposed as lines for `TemplateArguments_All.definition.psv`.
- **Operator fields.** Objects whose class matches an `Operator` line, such as `CScaOp_Comp` or `RowsetNewSS`, have their
  number fields compared. A field whose value changes with the variant is proposed as a layout line, such as the
  operation of a comparison.

Each proposal is Confirmed, Conflict or New against the existing lines. The results go to two files in the output folder:

| File | What it holds |
| --- | --- |
| `<Layout>.expressions.txt` | Rules, template arguments and operator fields, then every family's evidence, for a person to read |
| `<Layout>.expressions.psv` | The proposed lines, unreviewed, with the probes each came from |

## Definition File

`Definitions/LayoutInference_All.definition.psv` holds the rules the tool names and finds things with. Its header
describes every line in full.

| Line | What it does |
| --- | --- |
| `Name\|<Class Pattern>\|<Field Name>` | Names a pointer to an object of a matching class. The first matching line wins |
| `List\|<Class Pattern>\|<Field Name>` | Names a pointer to a list of matching objects |
| `Skip Writer\|<Function Pattern>` | Credits a write to the caller, for copy routines such as `memcpy` |
| `Class Prefix\|<Prefix>` | A prefix dropped when a class name becomes a field name, so `CTableMetadata` gives Table Metadata |
| `Function Prefix\|<Prefix>` | A prefix dropped from a function name before its verb is looked for |
| `Verb\|<Verb>` | A verb that starts a function name, so `CreateBuffer` writes a Buffer field |
| `Noise Word\|<Word>` | A word dropped from the end of the type a function acts on |
| `Abbreviation\|<Short>\|<Full>` | A word written out in full in every name the tool makes |
| `Operator\|<Class Pattern>` | A class whose number fields the expression derivation compares |
| `Batch\|<Function>` | The function that runs one batch, which splits a batched trace into probes |

When a review decision applies beyond one field, it belongs here as a rule, so the next run gets it right without a
review.

## Applying Results

Reviewed layout lines go in the preview layout files (`Layout_<version>.preview.definition.psv`) first. Every version
file is kept in step with the same classes and field names. A field measured on one version is only assumed on another,
and the review says which offsets are assumed. The `layout-review` skill describes the review, the reviewed file and
the tests to run after applying.

## Limits

- An export only shows the code paths its query ran. Not Seen means the path was not exercised, not that the field is
  wrong.
- Offsets belong to one SQL Server version.
- Known values come from user tables in the probe database. Columnstore delta store rowgroups and internal tables are not
  in the catalog the tool reads.
- Writes are coalesced in the memory history, so the length of a write does not give the width of a field.
