# Reading and pointing at the Query Trees

A Full Trace run has two Query Trees. Each draws the engine objects behind the query as nodes joined by lines, read from the
query's memory at the playhead.

- The **Execution Trace** shows how the data flows while the query runs. It follows the values of one result row from the
  rows read on pages, through the operators and their expressions, to the row sent to the client. Its Previous and Next
  buttons move the playhead to the previous or next change of a value on screen, or to the previous or next breakpoint
  when the user has set any.
- The **Compilation Tree** shows the plan being built, stage by stage, up to the start of the run. It shows the structure,
  not values.

## Reading a tree

`query_tree` prints the tree the user sees at the playhead and opens it when it is not open. The heading says where the
playhead is: the result row for the Execution Trace, the stage for the Compilation Tree.

- Each node is an engine object: `#` and its id, its name and, in brackets, the plan operator it belongs to. The
  categories of its class, such as Iterator, follow in braces.
- Its rows `r0`, `r1`, etc. are its fields, `name = value`, indented by depth. A table row lists its columns with `|`.
  `Current Call = GetRow` is the method running on the object at the playhead, and `(idle)` means none is.
- What hangs under a row with `├─` and `└─` is the object that field points to. `→ #id` is a line to a node drawn
  elsewhere in the tree, with the row it ends on and its label in brackets. `[fills]` marks a dotted line, one object
  filling another's memory, such as a scan asking its rowset for the next row.
- `[current]` marks the row being read now, `[changed]` what changed since the previous playhead, `[output]` the output
  row, and `[breakpoint]` a node or row the user has set a breakpoint on.
- `[not present]` marks an object that does not exist yet at the playhead or has been released. The user sees it dotted
  with its values blank.
- `[summary]` marks a box showing its header and Current Call bar only. `[collapsed]` marks a node or row the user has
  folded, and `[container collapsed]` a plan operator's container folded with everything in it.
- `find` prints only the nodes whose name, operator or value has those words. `rows` false prints the nodes alone.
- Move the playhead with `set_playhead`, then read again to see the next moment.

Node ids are for the tools. Never show them to the user. Name a node by what the user sees: its name and operator.

## Changing the view

These change only what the user sees, never the run. Tell the user what you changed and why.

- `query_tree_expand` expands or collapses part of a tree. `part` row opens or folds what a row leads to, or the elements
  of a list row. box does the same for what hangs from a box, container for a plan operator's whole container, and detail
  switches a box between its Summary and its Detail. all is Expand All or Collapse All under a box, or over the whole tree
  when no node is given. A part already in the state asked for is left alone.
- `query_tree_fields` lists a box's field menu, `[x]` for a field shown, and shows or hides fields by the names it lists.
  Showing a field adds its row and the boxes it leads to. The menu also has the Current Call bar and Calls, the methods
  the object ran, each with its Arguments and Return, named like `Calls › GetRow › Return`. Changes made here last while
  the tree is open and are not saved. `reset` undoes them for the box, and the user's own choices stay as they were.

## Stepping

`query_tree_step` moves the Execution Trace's playhead as its buttons do, then says where it is and which rows changed.

- `change` moves to the next change of a value on screen, or to the next breakpoint when the user has set any. Collapse
  or hide what should not count first.
- `row` moves to the next result row and `breakpoint` to the next breakpoint.
- `value` with a node and a row moves to the next change of that one value, as its Step Next button does.
- `forward` false steps back.

Read the tree again with `query_tree` to see the whole of the new moment.

## Indicators

`query_tree_indicate` points arrows at nodes or rows of one tree with a comment, for example "the probe row's value is read
here". Each target is a node, its id from `query_tree` or words from its name or operator, and optionally a row, its number
such as `r3` or words from its name. An arrow to a row points at that row, otherwise at the whole node. Give a short label
when there is more than one arrow. The arrows and the comment are one group. The user can drag the comment out of the way
and its close button closes the whole group. A new indicator replaces the open one, and `query_tree_indicate_clear` removes
it when the conversation moves on.

The comment is Markdown. Put class and field names in backticks so they show in a monospaced font, and keep it to a sentence
or two.

## Walking the user through

A step leaves the playhead where it is unless it says otherwise. Give `playhead` as `row N` to show the Execution Trace at
its Nth result row, `stage Name` to show the Compilation Tree at the end of a stage (`query_tree` lists the stages), or a
position. The tree scrolls to the nodes each step points at.

Plan the steps as the trace-timeline guide describes, then call `query_tree_walkthrough` once with all of them. It waits
about 30 seconds and says how far the user got. While it is still open, call `query_tree_indicate_wait` with the id. When the
user went through every step, or closed it part way, stop and ask what they would like to look at next.
