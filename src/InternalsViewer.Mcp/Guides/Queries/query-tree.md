# Reading and pointing at the Query Trees

A Full Trace run has two Query Trees. Each draws the engine objects behind the query as nodes joined by lines, read from the
query's memory at the playhead.

- The **Execution Trace** shows how the data flows while the query runs. It follows the values of one result row from the
  rows read on pages, through the operators and their expressions, to the row sent to the client. Its Previous and Next
  buttons move the playhead from one result row to the next.
- The **Compilation Tree** shows the plan being built, stage by stage, up to the start of the run. It shows the structure,
  not values.

## Reading a tree

`query_tree` prints the tree the user sees at the playhead and opens it when it is not open. The heading says where the
playhead is: the result row for the Execution Trace, the stage for the Compilation Tree.

- Each node is an engine object: `#` and its id, its name and, in brackets, the plan operator it belongs to.
- Its rows `r0`, `r1`, etc. are its fields, `name = value`, indented by depth. A table row lists its columns with `|`.
- What hangs under a row with `├─` and `└─` is the object that field points to. `→ #id` is a line to a node drawn
  elsewhere in the tree, with its label in brackets.
- `[current]` marks the row being read now, `[changed]` what changed since the previous playhead, `[output]` the output
  row, and `[collapsed]` a node or row the user has folded.
- `find` prints only the nodes whose name, operator or value has those words. `rows` false prints the nodes alone.
- Move the playhead with `set_playhead`, then read again to see the next moment.

Node ids are for the tools. Never show them to the user. Name a node by what the user sees: its name and operator.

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
