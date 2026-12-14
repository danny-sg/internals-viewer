---
name: tree-definitions
description: Working with the tree definition file that lays out the Compilation Tree and the Execution Trace (definitions/tree/compilation_tree_all.definition.psv) and the local definition file the Configuration menu writes over it. Use when the user asks to import, apply, merge or promote settings or lines from the local definition file, says "import settings from local", asks what the Configuration menu changed, or wants a tree layout change (field options such as Own, Embed or Position, class rules such as Shared, Detach or Container) moved into the shipped definition file.
---

# Tree definitions

The Compilation Tree and the Execution Trace are laid out from `definitions/tree/compilation_tree_all.definition.psv`.
Its header documents every line type and every rule. Read the header before changing the file.

## The local definition file

With Developer Options on in Settings, both trees have a Configuration toggle in their tab commands. While it is on, a
right click on a box, a row or a container selects it and opens the Configuration menu in place of the usual one. The
menu shows the field options and class rules that place the selection, and saves each change as a line in the local
definition file, `compilation_tree_all.local.definition.psv`, in the app's Layouts folder. The tree redraws with it.

When definitions load, the local file is merged over the shipped file line by line:

- A line replaces the shipped line with the same key, in place. The key is the first three columns of a Field, Role,
  Local, Call or Parameter line, the first column of a Stages, Link Depth or Binding line, and the whole line for the line types a class can have
  several of (Show, Root, Used, Hide, Value, Reference, Jump, Match, No Result, Fill, Fill Writer, Fill Inside, No Fill,
  Name, Arguments, Section and Path). Every other line type is keyed on its first two columns.
- A line with no match is added after the last line of its type for the same class, else after the last line of its
  type.
- `Remove|<key>` takes out the lines with that key. A Remove line whose key is not in the shipped file stops the whole
  local file from applying, and the panel and the MCP tool give the reason.
- The first line is `Version|All`, as in the shipped file. Lines that start with `#` are comments.

The user tree file in the same folder (the Embed lines the field menu writes) still applies over both.

## Reading the local file

With the app running, call the MCP tool `query_tree_local_definition`. It prints the path of the file the app reads,
whether the file applies, and its lines. For the packaged app the path is inside the package's own copy of the Layouts
folder, which is where the app writes. Without the app, ask the user for the path. The panel shows it too.

## Import settings from local

Moves the lines of the local file into the shipped definition file, then empties the local file.

1. Read the local lines with `query_tree_local_definition`. If the file does not apply, stop and give the user the
   reason. A line the shipped file no longer has is usually the cause.
2. List the lines for the user with what each one changes, in the words of the header, and wait for their approval.
   Apply only the lines they approve.
3. Apply each approved line to `definitions/tree/compilation_tree_all.definition.psv`:
   - `Remove|<key>`: delete the line with that key.
   - A line whose key matches a line in the file: replace that line where it is.
   - A new `Field` line: put it after the last Field line of its class. Field lines are grouped by class in roughly
     alphabetical order, so a class with no Field lines goes where its name falls.
   - A new class rule, such as `Shared|<Class>`, `Detach|<Class>` or `Embed|<Class>`: put it in the block of lines with
     the same rule, beside the lines for related classes.
   Keep the file's CRLF line endings and its BOM: use the Edit tool, or Python with `newline=""`.
4. Keep the header accurate. When a line you removed or changed is the example a header entry gives ("such as" etc.),
   change the example to one that is still true or drop it. The panel only writes rules the header already documents,
   so a rule written by hand that the header does not describe needs its own entry.
5. Build FullTrace and run the tree tests:

   ```bash
   dotnet build src/Tests/InternalsViewer.Query.FullTrace.Tests -c Debug -p:Platform=x64 '-p:OutDir=binerify-debug' '-p:IntermediateOutputPath=objerify-debug'
   dotnet test src/Tests/InternalsViewer.Query.FullTrace.Tests/bin/verify-debug/InternalsViewer.Query.FullTrace.Tests.dll --filter "FullyQualifiedName~TraceTreeTests|FullyQualifiedName~TraceTreeDefinitionTests|FullyQualifiedName~LocalTreeFileTests"
   ```

   The tree tests build their own scenarios, so a failure here means the file no longer reads. Fix the line, never the
   test.
6. Empty the local file. Ask the user to choose Local Definition File, then Clear, on the Configuration menu. It writes
   a file holding only `Version|All` and redraws the trees. Without the app, write `Version|All` and a line break to the path from step 1.
   Never put a local file under `definitions/`, because everything there ships with the app.
7. Tell the user which lines moved and where they went. A running app reads the copy of the definition file made when
   it was built, so until the app is rebuilt its trees lose the imported lines once the local file is empty. Say so.
