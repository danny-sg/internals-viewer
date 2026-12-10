# Compilation Tree

The Compilation Tree draws the objects SQL Server builds while it compiles a [Full Trace](/docs/user-guide/query/FullTrace) query, as they are at the [playhead](/docs/user-guide/query/TraceTimeline#playhead) - the query's tokens, the trees it is parsed and algebrized into, the optimizer's groups and expressions, and the plan objects and iterators built from the plan it picks. Each object is a box holding its fields and their values, drawn the same way as in the [Execution Trace](/docs/user-guide/query/ExecutionTrace).

The two trees differ in one way. The Execution Trace keeps one shape for the whole run. The Compilation Tree changes as the playhead moves, because compiling is building. Boxes appear as each object is built and change as the compiler rewrites them.

<!-- Screenshot: the Compilation Tree at the Plan Objects stage, with the change badge at the right of the command bar -->

## Opening it

**Compilation Tree** on the [Trace menu](/docs/user-guide/query#trace-menu) opens it as a tab beside the Trace Timeline. It is on the menu once a Full Trace run has loaded with its memory recorded - see **Capture** on the Trace menu.

The query compiles before it runs, so the playhead can only reach the compilation with **Compilation** on - see the [Query menu](/docs/user-guide/query#query-menu).

## Stages

The box at the left of the command bar picks the stage of compilation to show, such as **Parse**, **Algebrization**, **Optimization**, **Plan Search**, **Plan Objects**, **Execution Setup** or **Iterator Build**. The tree then holds the objects that stage builds and uses. **Tokenization** lists the query's tokens in the order they are read, and connects each object built from them to the last token read before it.

Clicking a stage's box zooms the Trace Timeline to the call that runs the stage.

A badge at the right of the command bar names the function that made the latest change to the tree before the playhead, in the colour of its category.

## What it shares with the Execution Trace

The boxes work as they do in the Execution Trace:

- the field menu on a box's right-click menu, with [Calls and Current Call](/docs/user-guide/query/ExecutionTrace#calls) and **Calls** in the tab strip
- [Summary and Detail](/docs/user-guide/query/ExecutionTrace#summary-and-detail) on a box
- **Expand**, **Collapse**, **Open in New Tab**, **Set Start**, **Embed** and **Copy** on the right-click menu
- the [Configuration panel](/docs/user-guide/query/ExecutionTrace#configuration-panel) with **Developer Options** on

It has no **Templates** menu, no Output band, no value tracing, and no stepping or breakpoints on a value. Move the playhead on the Trace Timeline to watch the tree change.
