---
name: layout-review
description: Reviews the engine object fields the layout inference tool proposes for the layout_x_x_x_x.definition.psv files, class by class, from the evidence in Full Trace exports, then writes reviewed lines and applies the ones the user approves. Use when the user asks to infer, review, check, extend or port engine layouts or offsets, to map the fields of an engine class, to bring the layout to a new SQL Server version, to write or run layout probes, or asks what a field at an offset in an engine object holds. Also use it to derive what the parameters of compiled expression instructions mean, from expression probes, as Match lines for the Compilation Tree, and to name the number fields of the operators a query is compiled into (CRelOp_*, CLogOp_*, CPhyOp_*, CScaOp_*, CAncOp_*), so their memory shows marked fields.
---

# Layout review

Engine object layouts live in `definitions/layout/layout_<version>.definition.psv`, named after the first version each
one covers (`layout_17_0_0_0`).
Finding fields by hand is slow, so they are found in two passes:

1. **Inference.** The tool in `src/Query/InternalsViewer.Query.FullTrace.LayoutInference` reads Full Trace exports and
   works out what every 8-byte slot of every engine object holds. It replays each object's writes, so it sees every
   value a slot held and the function that wrote it. It follows pointers to their objects, interior pointers to the
   interface they land on, and unclassed blocks to their own fields. It reads inheritance from the order constructors
   stamp vtables, and names fields from rules. It is deterministic and never edits the layout files.
2. **Review.** This skill. You judge what the tool proposes, using the evidence it recorded and more evidence where
   that is thin, write the reviewed lines with a reason for each, and apply them once the user approves.

The tool can also record its own exports with probes: queries that put known values in engine objects, such as
`TOP (54321)`. A slot that holds a known value is identified for certain, so probes settle what inference can only
suggest.

## Run the inference tool

Build it first.

```bash
dotnet build src/Query/InternalsViewer.Query.FullTrace.LayoutInference -p:Platform=x64
```

Run it with an output folder and the exports to read:

```bash
src/Query/InternalsViewer.Query.FullTrace.LayoutInference/bin/x64/Debug/net11.0/InternalsViewer.Query.FullTrace.LayoutInference.exe <output folder> C:\Temp\Traces\Compile C:\Temp\Traces\Path\Q1.ivtrace
```

Every run also reads the probe exports in `<output folder>\Traces`. `--capture` records them first:

```bash
InternalsViewer.Query.FullTrace.LayoutInference.exe C:\Temp\Traces\Probes --capture --server "Server=.;Integrated Security=true;TrustServerCertificate=true"
```

Probes only need capturing once. Later runs with the same output folder read the captured exports again, so capture
again only when a probe or setup script changes, or for another SQL Server version. Keep captures somewhere that lasts,
such as `C:\Temp\Traces\Probes`, rather than the scratchpad.

Capturing:

1. Creates a database named `IVLayoutProbe_<yyyyMMdd_HHmmss>` on the server.
2. Runs the scripts in `ProbeScripts/Setup` in name order. They create and fill a small version of the
   InternalsViewerDemo database.
3. Reads the catalog: object, HoBt, partition and allocation unit ids, and the first, root and first IAM pages of every
   allocation unit.
4. Records each probe with Full Trace, loads it and writes `<output folder>\Traces\<Probe>.ivtrace`, replacing an
   earlier capture of that probe. Next to each export it writes `<Probe>.known.psv`, the values that probe should
   find, with the catalog values added. Every recording starts cold: Full Trace takes the database offline and online
   and empties the buffer pool first, so objects built when a table is first used, such as its shared HoBt, are written
   inside the recording.
5. Drops the database, even when a probe fails or the run is cancelled. `--keep` leaves it for a look afterwards.

Recording needs what Full Trace needs in the app: a SQL Server on this machine, WinDbg with TTD (`--windbg <path>` when it
is not found), the TTD licence accepted, and elevation. Run the tool from an elevated prompt, or Windows asks for
elevation once per probe. Recording can restart the SQL Server service. Ask the user before capturing against their
server, and let them run it when it needs elevation.

A `.known.psv` next to any export is read, so known values work with exports recorded by hand too.

Exports must include compilation and execution setup. The saved ones in `C:\Temp\Traces\Compile` and
`C:\Temp\Traces\Path` do, and probes are recorded with Compilation on so theirs do. A run takes about 20 seconds
for six exports. Each layout version found in the exports gets three files, named after the layout file the trace's
server version uses:

| File | What it holds |
| --- | --- |
| `<Layout>.report.txt` | Every class and field, layout classes first, for a person to read |
| `<Layout>.candidates.psv` | The tool's proposed lines, unreviewed |
| `<Layout>.evidence.json` | The same evidence, structured, for this review |

## Write a probe

A probe is a `.sql` file in `ProbeScripts`, or in the folder `--probes` names. Directives in comments above the query
say what to look for:

```sql
-- # Probe: Top
-- # Find: Top Count = 54321 in CQScanTop*
SELECT TOP (54321) Id, TextField
FROM   dbo.ClusteredTable;
```

- `-- # Probe: <Name>` names the probe and its export. Names must be unique.
- `-- # Find: <Field Name> = <Value> [in <Class Pattern>]` names any field that holds the value. Several can follow
  one probe. Without `in`, every class is searched.
- A value is a number (`54321` or `0xD431`), a decimal (`54.321`), a page (`1:312`), text (`'Probe Sentinel Text'`,
  matched against UTF-16 strings a field points to) or a catalog value in braces: `{dbo.ClusteredTable HoBt Id}`,
  `{dbo.ClusteredTable.ix_ClusteredTable_TextField Root Page}` or `{Database Id}`. The catalog values are Object Id,
  Index Id, HoBt Id, Partition Id, Allocation Unit Id, First Page, Root Page and First IAM Page. A table name alone
  means its heap or clustered index.
- The query must be one statement. Separate several probes in one file with `GO`. Setup belongs in `ProbeScripts/Setup`.

Choose values that cannot occur by chance. 54321 finds two fields. 100 finds dozens. Numbers are matched as 8 bytes at
8-byte offsets and as 4 bytes at 4-byte offsets, and pages as 6 bytes (page, then file). The upper half of a slot that
holds a heap address is never matched, because a heap address such as 0x228_xxxx_xxxx reads as page 552 there.
A decimal, or a number with an exponent, is a double. It is matched as 8 bytes at 8-byte offsets to the precision it is
written with, so `1.64905` matches 1.6490509, and its candidate line is typed `{0:double}`. The same goes for a
`.known.psv`.

## Plan values

Every export's actual plan is read for known values too, with no probe. Estimates, costs, query and plan hashes and
memory figures find the fields that hold them in the compilation and execution objects. They show as
`From Plan Node 2 Clustered Index Seek`, or `From Plan` for an attribute outside the operators, and are named after the
attribute (`EstimateIO` is Estimate IO).

The definition file decides what is matched:

- `Plan Double` lines name the attributes stored as doubles, the estimates and costs. A whole number is matched when it
  is at least `Plan Minimum Double`, and a fraction when it has at least `Plan Minimum Digits` significant digits.
- Every other attribute is matched as a number when it is a whole or hex value of at least `Plan Minimum Number`.
- A value that is also a probe or catalog number is left to the probe.

Reviewing plan values:

- An estimate is copied through many optimizer objects at compile time (`COptCost`, `CShowPlanCost`,
  `CCachedCostingInfo`, statistics collections etc.). Add it where it lives on into execution, such as the estimate
  block a `CXte` points to, rather than every copy, unless the user asks for the compile objects.
- The plan repeats values. The root's Estimate Rows is also Statement Estimated Rows, and a seek's Table Cardinality
  is often its Estimated Rows Read, so `Also Matches` is common. Decide from the plan node and the writer.
- Numbered names (`Estimate Rows 2`) are several fields of one class that held the same estimate. Tell them apart by
  the writers, or by a probe that makes the two values differ.
- When an attribute matches by chance, tune the `Plan` lines rather than rejecting the same fields in every review.

## Plan flags

The plan's flags and words (ForceSeek, ScanDirection, Ordered, EstimatedExecutionMode, Storage etc.) are found by
agreement rather than by value. Objects a `Plan Node` line matches (plan objects) are tied to their plan node by Node Id,
and objects a `Plan Node Link` line matches (iterators) through the pointer to their plan object. Across every trace, a
byte or bit of a class agrees with an attribute when each attribute value always comes with the same byte value and the
other way round. They show under Known Values Found:

- `Agrees With Scan Direction In 9 Instances From 6 Traces: Backward = 0 (3), Forward = 1 (6)`: the attribute, how many
  objects and traces, and the byte value for each attribute value. The candidate line carries a names format. A bit
  shows as `Bit 3 Agrees With` and a `{0:byte:bitmap}` line for its byte.
- `Also Agrees With <Attribute>`: another attribute moves with it in these exports, so the field could follow either. A
  probe that changes one without the other settles it.
- `Passed To <Class> <Offset> By <Function>`, `Passed From`: the same attribute agrees with a field of another class,
  and the function reads one and writes the other, such as an iterator's copy of its plan object's flag. Name them alike.
  `In A Merged Read` at the end means the function's reads there were merged, so it read a span that holds the field
  rather than the field itself. When two fields of one class agree with the attribute, each gets the link.
- Read By names the functions that use the field, which says what the flag changes at run time.

Reviewing plan flags:

- A plan can write a flag as 1 or 0, and then it is only compared when a `Plan Flag` line names it. Add a line for a
  flag that is missing from the comparison.
- Anything else that differs only between the queries that hold a value agrees with it too, such as a table's id or an
  operator's size. Operator types (Logical Operator, Physical Operator) and execution mode often agree this way by
  chance. Accept a field when a writer or reader says what it is, or when more traces agree, and reject the rest.
- A flag needs two values, each in `Plan Minimum Traces` traces. Most flags take one value in ordinary queries, so they
  are only found from probes that change them, such as those in `ProbeScripts/Plan Flags.sql`. Capture those before
  concluding that a flag is not kept.

## Query the evidence

The evidence file is several megabytes. Never read it whole. Use the helper:

```bash
python .claude/skills/layout-review/scripts/layout_review.py <evidence.json> queue
python .claude/skills/layout-review/scripts/layout_review.py <evidence.json> class CQScanRangeNew
python .claude/skills/layout-review/scripts/layout_review.py <evidence.json> class CQScanRangeNew --all
python .claude/skills/layout-review/scripts/layout_review.py <evidence.json> bases --status New
python .claude/skills/layout-review/scripts/layout_review.py <evidence.json> matches --status New
python .claude/skills/layout-review/scripts/layout_review.py <evidence.json> find "SetupPrefetch"
python .claude/skills/layout-review/scripts/layout_review.py <evidence.json> unreviewed <reviewed.psv>
```

`queue` orders the classes to review. Tier 1 is layout classes with conflicts, proposed types, base problems or known
values the layout lacks, tier 2 is layout classes with new named fields, and tier 3 is classes outside the layout that
hold a known value or that layout classes point at or lead to. `class` lists a class's known values first and hides
confirmed fields unless `--all` is given. `matches` lists every field that held a known value. `find` searches
writers, readers, names and evidence.

## Reading the evidence

Each field has a status against the layout file:

| Status | Meaning |
| --- | --- |
| Confirmed | The layout has the field and the evidence agrees |
| Typed | The layout has an untyped pointer and the tool found what it points at |
| Conflict | The layout and the evidence disagree |
| New | The layout has nothing at that offset |
| Not Seen | The layout has the field but no export wrote it |

The inferred value types:

| Value Type | What the slot held |
| --- | --- |
| Object | A pointer to an object of a known class. `Into +0x70` means it points inside the object |
| Self | A pointer into its own object. A pointer to its own slot is a list link |
| Owner | A pointer back to the object that led to this one |
| List | A pointer to a block of pointers to objects |
| Text | A pointer to a wide string |
| Virtual Table | A vtable. At +0x00 it is the class's own. Further in, it names an interface of the class |
| Embedded | Another class's own vtable inside this object, so an embedded member object starts there |
| Code | A pointer into the engine's code that is not a vtable |
| Block | A pointer to an allocation with no class. It is followed and named `<Class>+0x<offset>` |
| Address | A value in the trace's heap range that no recorded block covers |
| Number | Anything else |

Other evidence terms:

- `Named From <function>`: the name came from a function that writes the slot, read as a verb and a type, such as
  `CreateBuffer`. `Type Hint` follows when that type is a known class.
- `Named From Read By <function>`: no writer or target named the slot, so the name came from a method of the class
  that read only this slot, such as `GetBuffer`.
- `Read By <functions>`: the functions that read the slot. A Not Seen field with readers is used by the query, but no
  export saw a value other than zero written to it.
- `Read As <n> Bytes At <offset>`: single reads of exactly that size at that offset, so the field's width and offset
  are certain. Writes are merged, so prefer this over a write's length.
- `Set By <class> Constructor`: the first write came from that constructor, so the field belongs to that class.
- `From <class>`: the layout declares the field in that base class.
- `(Object 12, Number 2)`: the slot held several value types. A small minority usually means stale or reused memory.
- `<Writer Class> Slot n`: the slot is written by another class's methods, so it is probably part of an embedded object
  of that class.
- The construction chain (`constructed as A > B > C`) lists the vtables stamped at +0x00, base first.
- Confidence: High needs three or more instances that agree. Medium is fewer instances or a numbered name. Low means
  the slot's values disagree.

Known values are listed apart from the inferred fields, under Known Values Found in the report and `matches` in the
evidence. Each has its size (8, 4, or 6 for a page) and its status against the layout:

- `Holds 54321 From Probe Top`: the value and the probe, catalog entry or plan node it came from.
- `Constant`: the field kept the value. `Then 54320, 54319`: it moved on after holding it, so it is derived from the
  value, such as a count of rows still to return.
- `Also Holds 65432 As Seek Value`: other probes put their own values in the same field, so it holds whatever the
  query supplies. The names are each probe's role for its value, so name the field for what they have in common.
- `Also Matches <Name>`: another known value is the same number, so the field could be either.
- `In <Field> At 0x368`: the value is inside an embedded structure. The candidate line is for that structure, at the
  offset inside it, such as `BTreeRow` +0x100. A numbered name there was numbered in the outer class, so renumber it.
- A catalog name says what the value is, not what the field is for. A `First Page` field that moves on to the next
  pages is the scan's current page.
- A known value is High confidence even with one instance. Medium means a numbered name or an `Also Matches`.

## Review a class

Work down the queue. For each class:

1. **Known values.** These are the strongest evidence. A New one is a field to add. When the probe found its value in
   two fields, the `Constant` one is the value itself and the one that moves on needs its own name: TOP's
   `Top Count` holds 54321 and `Rows Remaining` counts down from it. A Conflict means the layout reads the slot
   as something else, and the layout is usually wrong.
2. **Bases.** A New base the layout lacks is usually right. When the layout names a different base, the observed class
   may be an intermediate the layout skipped. Propose both lines, the class under the observed base and the observed
   base under the layout's. A base whose constructor never stamps a vtable (an abstract class) cannot be seen, so a
   missing layout base is not a conflict on its own. Check class names exactly: the engine's `DatasetSession` is not
   the layout's `DataSetSession`.
3. **Conflicts.** Decide who is wrong. A minority of other classes is stale or reused memory, and the layout is right.
   Small numbers mixed with pointers suggest a union, so keep the layout's field type and say so. When the evidence is
   consistent and the layout is not, the layout is wrong.
4. **Typed.** Accept the type when one class or class family holds the slot. Prefer the base class the code works
   with.
5. **New.** Name the field for its role, not its type, when the evidence says what the role is:
   - Two pointers to the same class need different names. The interface they land on, or the function that writes
     them, usually tells them apart. A numbered name is a placeholder to resolve, never a final name.
   - Use the writers. `CQScanRowsetNew::SetupPrefetch` writing a pointer says what the pointer is for. The readers
     say what the field is used for, and a read size gives a number field its length.
   - Put the field on the class that declares it (`Set By <class> Constructor`), so derived classes inherit it.
   - Leave a number unnamed when nothing says what it counts. Never invent a role.
6. **Dig deeper when the evidence is thin.** When the run is open in the app, the internals-viewer MCP tools show a
   block's writes with their writers (`query_memoryhistory`), what an address is (`query_addressmap`) and the values a
   function was called with (`query_calls`). Otherwise the `internals-viewer:ivtrace` skill reads the export. A probe
   that puts a known value in the field settles it. Say what you checked in the reason.

Names follow the user's rules: Title Case, whole words (no Hungarian prefixes, no abbreviations), no plural type
names, and "etc." rather than "...".

## Write the reviewed file

Write `<Layout>.reviewed.psv` next to the tool's output. Give every class a header and every line a reason, and list
rejected candidates too, so the next review does not repeat the work:

```
# Class: CQScanRowsetNew
# Reason: pointer into RowsetNewSS at its IRowsetFetchNextRow interface, written by QueryInterface in the constructor
CQScanRowsetNew|Fetch Next Row Rowset|0xD0|8|*RowsetNewSS||CQScanRowsetNew::CQScanRowsetNew
# Reject: 0x60 Number, packed values with no writer that says what they are
```

End with suggested rules for the tool (see below). Show the user a short summary per class (what is added, typed,
corrected or rejected), then wait for their approval.

## Apply

Only after the user approves, and only the lines they approve.

Approved lines go in the preview file, never straight into the final layout file. Each final file
`definitions/layout/layout_<version>.definition.psv` has a preview file beside it, `layout_<version>.preview.definition.psv`.
Debug builds copy the preview files to the output and merge each one over its final file when the layouts load, so the app, the
tests and the inference tool all see the lines while the final file is unchanged. Release builds leave them out.

The merge works line by line:

- A field line replaces the final file's field of the same class with the same name, so an offset can be corrected, or
  the field at the same offset, so it can be renamed. Any other field line is added after its class's lines.
- A `Base` or `Size` line replaces the final file's line for the same class. A `Value` line replaces the one with the
  same class and name.
- Comments, the `Version` line and the header line are skipped.

Writing the lines:

- Write the whole line, in the final file's format, to the preview file for the traces' version.
- Keep the preview files in step as the final files are, because they are promoted together, so add the line to the
  other versions' preview files too, at the same offset unless a trace of that version measured it. Tell the user which
  offsets are assumed.
- Prefer adding over renaming. Code reads some fields by name, such as `structure.Get("Rowset")`, so search
  `src/Query` for a field's name before renaming it, and rename it in the code in the same change.
- Keep the files' CRLF line endings. Use Edit or Python with `newline=""`, never `sed -i`.
- Run the layout and compilation tree tests:

```bash
dotnet test src/Tests/InternalsViewer.Query.FullTrace.Tests -p:Platform=x64 --filter "FullyQualifiedName~EngineLayout|FullyQualifiedName~PreviewLayout|FullyQualifiedName~Compilation"
```

## Promote

When the user has tested the preview lines and asks to promote them, move them into the final files:

- Replace or add each line in the final file the way the merge does, next to its class's other lines, with `Base` lines
  with the other `Base` lines near the top.
- Remove the promoted lines from the preview file, leaving its `Version` and header lines.
- `EngineLayoutTests.Every_Layout_File_Has_The_Same_Fields` requires the same classes and field names in every final
  file, so promote every version's lines together.
- Run the tests above again.

## Feed decisions back as rules

When a decision applies beyond one field, make it a rule in the tool's definition file,
`src/Query/InternalsViewer.Query.FullTrace.LayoutInference/Definitions/LayoutInference_All.definition.psv`, so the next
run gets it right without a review: `Name` and `List` for a type's field name, `Abbreviation`, `Noise Word`, `Verb`,
`Class Prefix` and `Function Prefix` for naming, and `Skip Writer` for copy routines. Rerun the tool to check the rule
does what was meant.

## Derive expression parameters

A compiled expression is a program of `CXCodeInst` instructions, each a handler function with three parameters. What a
parameter means depends on the handler. `CTEsCompare<Int,Int>::BlCompareXcArgArg` Parameter 1 is the comparison as a
mask (1 Less Than, 2 Equal, 4 Greater Than), and a load's Parameter 1 is an operand index. The tool works the meanings out
by recording one trace per variant of an expression and comparing the programs.

Expression probes are `.sql` files in `ProbeScripts/Expressions`, one family per batch:

```sql
-- # Expressions: Comparison
-- # Variant: Less Than = <
-- # Variant: Equal = =
-- # Values: Int = IntValue | 7
-- # Values: VarChar = VarcharValue | 'Probe Text'
SELECT IIF({1} {Variant} {2}, 1, 0)
FROM   dbo.ExpressionTable;
```

- `-- # Expressions: <Family>` names the family.
- `-- # Variant: <Label> = <Text>` is one variant, and a family needs at least two. `{Variant}` in the query is replaced by
  the text. The label is the name a parameter value gets when it follows the variants.
- `-- # Values: <Name> = <Value 1> | <Value 2>` is one type context. `{1}`, `{2}` etc. in the query and in the variant
  text are replaced by its values. Every context runs every variant. The handlers differ by type
  (`CTEsCompare<Int,Int>`, `CTEsCompare<VarChar,VarChar>`), so each context is compared on its own. A family without
  `Values` lines runs once.
- Each context and variant is one probe, named `<Family> - <Values> - <Variant>`.
- Labels are Title Case and cannot contain `| ; = [ ] { }`.
- `dbo.ExpressionTable`, from `Setup/03 Expressions.sql`, has one row and a nullable column of each type, so `IS NULL`
  is not folded away. An expression of literals, such as `SUBSTRING('Probe Text', 2, 3)`, is folded at compile time, and
  the folding program is compared like any other.
- Two variants that compile to the same expression give nothing to compare. A variant that is not valid for a context
  fails its probe, and the others carry on.
- A family can vary the query rather than an expression, such as `Join.sql` (join types, with the physical join as the
  context), `Set Operation.sql`, `Grouping.sql`, `Top.sql`, `Window.sql`, `Table Hint.sql` and `Query Hint.sql`. These
  name the fields of the relational operators.

Capture them with `--capture-expressions`, which needs `--server` like `--capture`, and can run with it:

```bash
InternalsViewer.Query.FullTrace.LayoutInference.exe C:\Temp\Traces\Probes --capture-expressions --server "Server=.;Integrated Security=true;TrustServerCertificate=true"
```

It records only the probes with no trace yet, or whose query has changed, so families can be added one at a time and a
cancelled run carries on where it stopped. Capture into a folder that lasts, and keep the machine from sleeping while it
runs.

Most of a recording's cost is fixed: the service restart, attaching TTD and loading the trace. So the probes are recorded
20 to a trace, `Batch_<yyyyMMdd_HHmmss_fff>.ivtrace`, and `--batch-size <Probes>` changes how many. Each probe is its
own batch, with the plan cache cleared between them so every probe compiles. A probe's objects are the ones made while
its call to the `Batch` function in `Definitions/LayoutInference_All.definition.psv` ran, `process_request`. A trace
that holds any other batch fails, and so does one where a probe fails, and its probes are recorded again in two halves
until each half records or is a single probe. Probes that change data cannot share a trace.

The probes go in `<Output Folder>\Expressions`. Each has `<Probe>.expression.psv`, the probe it recorded, the batch
trace and the window of positions it ran in, `<Probe>.programs.psv`, its programs, and `<Probe>.operators.psv`, the
number fields of every operator object it constructed. These are written at capture, so a run does not load the traces
again. A probe missing either file has its trace read once to write it, and probes sharing a trace share the read.
Delete a file to read its trace again. A probe file with no trace or window line was captured on its own, in
`<Probe>.ivtrace`. Capturing a probe again deletes that file, and a batch trace no probe reads any more is deleted at the
end of a capture. The operator classes come from the `Operator` lines in the same definition file, and changing them reads
every trace again. Every run derives from them and writes:

| File | What it holds |
| --- | --- |
| `<Layout>.expressions.txt` | Rules, template arguments, operator fields, conflicts, shared values, function parameters, handlers by variant, operators by variant, then each family's aligned programs |
| `<Layout>.expressions.psv` | The proposed `Match` lines, template argument lines and operator field lines, unreviewed |

How the derivation works:

1. Programs that are the same in every trace of a family and context are background, such as plan setup, and are left
   out.
2. The rest are paired by owner, the executor's holder and field, and aligned instruction by instruction on their
   handlers. An instruction a variant replaces is paired with the one it replaces.
3. A parameter that differs between variants on the same handler is a finding. Operand indexes on loads and stores,
   heap addresses, the parameter a `Jump` line in `compilation_tree_all.definition.psv` names, and values that point at
   the same instruction in every variant are left out.
4. A handler's findings merge across contexts and families. Handlers of one template whose names agree become one
   `Template<*>::Method` line. Handlers that disagree keep a line of their own, ahead of it.
5. Each line is compared with the `Match` lines in `compilation_tree_all.definition.psv`, as Confirmed, Conflict or New.
6. Where variants replace a handler with another instance of the same template that differs in one number, such as
   `CTEsArith<0,Int,Int,1,0>` for Add and `CTEsArith<1,Int,Int,1,0>` for Subtract, the number names the variant. These
   merge per template into a line for `template_arguments_all.definition.psv` that names that argument, keeping the
   roles of the template's existing line. A number two variants share is listed under Shared Values instead. Arguments
   the table already names read back as their numbers, so a line the table has is compared as Confirmed or Conflict.
7. Each operator object is read from its construction until another object is constructed at its address or its
   memory is freed. Its size is the smallest gap to the next object constructed in the same allocation, as pooled
   objects such as `CScaOp_Const` share one. Every 4-byte value written in that time is kept, or each byte where only
   some were written, and slots that hold a heap or code address are left out. For each class, a value found in every
   variant of a family and context is background. A slot where at least two variants each have one value of their own,
   and the values differ, names those values after the variants, such as `CScaOp_Comp` +0x40, 1 for Less Than and 2 for
   Equal. The names merge per class and offset across families, and become a layout line with a `names[...]` decoder.
   A slot a layout field reads as something else, such as a type, is left out. A line the layout already has is
   Confirmed when it names every value found, whatever its wording, and New otherwise, with the layout's line as
   Existing.

Review the lines like layout candidates:

- A line names what the variants have in common at that parameter, which is not always what the parameter means. A
  branch's mask labelled And and Or is a jump condition. Name the values for what the parameter means.
- Shared Values lists parameters that only partly follow the variants, such as flag bits. Read the values themselves:
  `0x42` for a varchar Equal is the int `2` with `0x40` set.
- Function Parameters lists parameters that hold a different function per variant, such as each aggregate's
  accumulate step. Handlers By Variant lists instructions whose handler changes with the variant, which names the
  function that implements it. Neither makes a `Match` line. Note them in the review. A handler that is a different
  template per variant, such as `CTEsArith` and `CTEsUnaryArith`, gives no template argument line. Add a family whose
  variants share the template, as `Unary.sql` does for Negate and Not.
- Variants listed under No Program Changed carry the variant in an operand value, not in an instruction.
- An operator field line keeps the layout field's name, or is called `Field 0x40` when the layout has none. That is a
  placeholder: name it for what the variants have in common, such as Operation. Reword the layout's names to whole
  words in Title Case where the line replaces them, such as `Lt` to `Less Than`, and keep the values the probes did
  not see. A slot whose values only partly follow the variants, such as a count of children, is under Shared Values.
- Operators By Variant lists the operator classes only some variants construct, such as `CPhyOp_HashJoin` for a hash
  join. There the variant is the class, not a field. Such a class has fields worth naming too: run the inference tool
  on `<Output Folder>\Expressions` into another output folder for its pointers, bases and writers.

Apply approved lines to `compilation_tree_all.definition.psv`, with its other `Match` lines. There is no preview file for
it. The first `Match` line whose handler pattern fits an instruction gives the instruction its match text, so a line for
one handler goes before a pattern that covers it, and only one parameter of a handler can be named. The file serves
every version, so compare the candidates of each version first, apply only the values they agree on, and tell the user
about the rest. Then run the compilation tree tests.

Apply approved operator field lines like other layout lines, in the preview files with every version in step. Check
the offset in a trace of each version first: `CScaOp_Const` Value is 0x48 in 17_0_0_0 and 0x40 in 16_0_0_0.

Apply approved template argument lines to `template_arguments_all.definition.psv`, replacing the template's line there.
A role is `Type` for a SQL type id, `-` to leave the argument as it is, or `names[0=Add;1=Subtract]` to show a number by
its name. Names are words of letters, digits and spaces. The names show wherever a symbol is shown, so search the
definition files and `src/Query` for the template's name and change any pattern that matches its numbers. Then run
`TemplateArgumentTableTests`.

## Limits

- An export only shows the code paths its query ran. Not Seen means unexercised, not wrong.
- Offsets belong to one version. A field measured on one version is only assumed on another.
- RTTI would give exact base offsets, but exports do not carry the module images it lives in.
- A followed block keeps its `<Class>+0x<offset>` name until the review names its structure.
- Known values come from user tables in the probe database. Columnstore delta store rowgroups and internal tables are
  not in the catalog the tool reads.
- Expression derivation only sees what changes between variants. A parameter that is the same in every variant of every
  family stays unnamed.
