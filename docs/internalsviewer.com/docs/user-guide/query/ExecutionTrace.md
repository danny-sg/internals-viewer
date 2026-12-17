# Execution Trace

The Execution Trace draws the engine objects that run a [Full Trace](/docs/user-guide/query/FullTrace) query as they are at the [playhead](/docs/user-guide/query/TraceTimeline#playhead) - the statement, the iterator behind each plan operator, the expressions they evaluate, and the rowsets, b-tree managers, buffers and locks of the storage engine beneath them. Each object is a box holding its fields and their values, and lines join each box to the objects it points to. Move the playhead and every value moves with it, so stepping through the query shows a row being read from a page, passed up through the operators and sent to the client.

The [Call Tree](/docs/user-guide/query/CallStack) and the [Trace Timeline](/docs/user-guide/query/TraceTimeline) show which functions ran. The Execution Trace shows what they were working on. The [Compilation Tree](/docs/user-guide/query/CompilationTree) does the same for the objects built while the query compiles.

<!-- Screenshot: the Execution Trace for a seek, with each operator's boxes in its container and the Output band across the top -->

## Opening it

**Execution Trace** on the [Trace menu](/docs/user-guide/query#trace-menu) opens it as a tab beside the Trace Timeline. It is on the menu once a Full Trace run has loaded with its memory recorded - see **Capture** on the Trace menu.

The tree covers the query's run, from the moment it starts to its last row. Its shape never changes as the playhead moves. Every box and row an object needs at any point of the run is there from the start, so nothing jumps about while stepping. An object that does not exist yet at the playhead, or has already been released, is drawn dotted with its values blank.

## Reading the tree

- **Containers** - the objects of one plan operator sit together in a shaded container, headed with the operator's icon and name and marked **Operator**. The rowset an operator reads through takes the right half of the operator's container, under a header of its own marked **Storage Engine**, and holds the storage engine objects it uses. The chevron on that header folds the half to a narrow strip with its name running down it. The chevron on the operator's header collapses the whole operator, its rowset included.
- **Boxes** - one for each engine object, headed with its class or what it is. Each row is a field and its value. A page reads as its file and page, such as `1:400`, and a record as its page and slot.
- **Embedded objects** - an object that reads as a property of its owner, such as a buffer and its page, or the key a search is looking for, is drawn inside its owner's box rather than as a box of its own.
- **Shared objects** - an object that two operators both use, such as the buffer for a page two seeks read, is drawn once outside their containers, and each links to it.
- **Lines** - a line runs from a field to the box it points to. A dotted line shows one object filling another's memory, such as a scan asking its rowset for the next row. A purple line, with an arrow at the far end, shows a value handed over and copied.
- **Roles** - a list the query fills as it runs, such as the rows the statement's row context holds, names the part each entry plays beside it in teal, such as **Group Row** for the row a stream aggregate keeps its current group in, or **Sort Output** for the row a sort returns.
- **Output** - the row sent to the client sits in the Output band across the top, linked from the object that sent it. **Output** in the tab strip, or **View > Output**, hides it.

Click a value that holds data, such as a column of a row, to trace where it came from. Its path lights up through the boxes. Red lines lead straight to where the value is held, and orange lines show the paths that fed it. **Focus Value** in the tab strip then shows only the boxes on that path. Click an empty part of the tree to clear it.

Click the header of a box to open the object's memory as a tab at the playhead, the same tab **Show Memory** opens from the Trace Timeline's [Call Stack](/docs/user-guide/query/TraceTimeline#call-stack).

## Choosing the fields

The tree shows the fields that matter for following the query, not everything the engine keeps. Most fields start off. A field that would normally start on also starts off when nothing in the run ever gives it a value, such as a lock owner that never holds a lock.

Right-click a box to open its field menu. It lists every field of the object's class, ticked when the field is shown. Ticking one adds its row and the boxes it leads to, and unticking it takes them away. **Default**, at the bottom of the field list, puts the box back as it started. A choice belongs to that object's place in the tree, so it applies at every playhead position, and it is remembered for the next run. To apply a choice to every box of a class, save it as a [template](#templates).

The field menu also has **Current Call** and **Calls** - see [Calls](#calls).

The rest of the right-click menu:

- **Expand** and **Collapse** - show or hide what a row leads to, the same as the chevron at the right of the row. On a box, **Expand All** and **Collapse All** do the same for everything under it
- **Open in New Tab** - opens the box, with everything that hangs from it, as a tab of its own. The tab reads **Not Present at the Playhead** while the object does not exist
- **Set Start** and **Clear Start** - start the tree at the box, leaving out everything that is not under it, and go back to the whole tree
- **Embed** and **Clear Embed** - draw the object a row leads to inside the box rather than as a box of its own, and draw it as a box again
- **Copy** - copies the box, the row or the value as text

Drag the side of a box to change its width, and **Reset Width** on its right-click menu puts it back. On an empty part of the tree the menu has **Expand All**, **Collapse All**, **Zoom to 100%**, **Zoom to Fit**, **Activity Bar**, **Offsets** and **Reset All** - see [View menu](#view-menu). **Reset All Widths** joins them once a box has been resized, and **Clear All Breakpoints** once a breakpoint is set.

## Calls

**Calls** in the tab strip, or **View > Calls**, adds a Current Call bar under the header of the boxes for the objects that run code, such as the statement, the iterators, the rowsets, the data set sessions, the row scanners and the range operands of a seek's program. The bar names the method running on the object at the playhead, such as **GetRow**. When one method calls another on the same object it shows the chain, such as **Seek › HandleRoot**. It takes the colour of the call's category on the Trace Timeline and turns grey while nothing is running on the object. A method still shows at the point it returns. **Current Call** on a box's field menu turns the bar on or off for that box alone. **Current Call + Return** splits the bar in two, the method in its colour on the left and the value it returns on the right, which fills in once the method returns. A box for an object that never runs a method of its own has no bar.

**Calls** on the field menu lists every method of the object's class that ran in the query. Each has **Arguments**, with an item for each argument, and **Return**. Ticking one adds a call box at the top of the object's box, under its Current Call bar, named after the method in a pale version of its category's colour. The call box holds only the rows that are ticked, and every row starts off.

The arguments fill in when the call starts, and the return value when it returns. Once the call has returned its values clear, so they show only while stepping through the call or stopped at a breakpoint inside it. The next call of the same method on the object takes its place. An argument that points to an object links to that object's box.

## Call Stack

**Call Stack** in the tab strip, or **View > Call Stack**, adds a bar under the command bar with the call stack at the playhead, from the query's outermost call on the left to the call running now on the right, such as **CQueryScan::GetRow › CQScanRangeNew::GetRow › RowsetNewSS::FetchNextRow**. Each call takes the colour of its category on the Trace Timeline. When the stack is wider than the bar, the bar shows the call running now, with arrows at either end. Drag the bar, or click the arrows, to see the outer calls. It goes back to the call running now when the stack changes. A call still shows at the point it returns. In a parallel query each thread running the query has a line of its own. For the arguments of each call, **Debug > Call Stack** opens the Trace Timeline's [Call Stack](/docs/user-guide/query/TraceTimeline#call-stack) at the playhead.

## Summary and Detail

A box can be a summary - its header and Current Call bar only - or show its detail. The query scan and each operator's profiling iterator start as a summary, because they wrap the objects that do the work. What hangs from the rows of a summary hangs from its header instead.

The chevron at the right of a box's header switches between the two, and its tooltip reads **Show Detail** or **Show Summary**. This is separate from collapsing a row, which hides what the row leads to but leaves the box as it is.

## Stepping and breakpoints

Hover over a value to show two buttons beside it, a green **Step Next** button and a breakpoint circle.

- **Step Next** moves the playhead to the next time the value changes. Hold **Shift** and the button turns round, reads **Step Previous**, and moves the playhead back to the change before.
- The circle sets a breakpoint on the value - **Set Breakpoint**, then **Clear Breakpoint** to remove it. A breakpoint stops wherever the value changes. It belongs to the value's place in the tree rather than to one address in memory. So it keeps stopping when the object behind it is replaced, as a stack object is each time its call runs. A breakpoint on one operator's box never stops on another operator's.
- A call box's header takes a breakpoint too, which stops each time that call starts and each time it returns.
- The return value on a Current Call bar steps, flashes and takes a breakpoint like any other value. It changes each time a method on the object returns a value.
- On a record row the value is the record the row shows, so **Step Next** and a breakpoint stop where the row moves on to another record.

The command bar at the top of the tree drives the playhead:

- **Run** plays the query along the Trace Timeline and stops at the next breakpoint. While it plays, the lines that values move along light up as they would for a clicked value. **Pause** stops it.
- **Previous** and **Next** move to the previous or next change of a value on screen, or with breakpoints set, to the previous or next breakpoint. Their drop-downs add **Previous Row** and **Next Row**, which move between the query's result rows, and **Previous Instruction** and **Next Instruction**, which step an expression's program one instruction at a time.
- **Debug** has **Run**, **Next Breakpoint**, **Previous Breakpoint**, **Clear All Breakpoints** and **Call Stack**, which opens the Trace Timeline's [Call Stack](/docs/user-guide/query/TraceTimeline#call-stack) at the playhead.

The Trace Timeline's ruler marks every place a breakpoint stops.

| Key | Action |
|---|---|
| F5 | Run |
| Ctrl+Alt+Break | Pause |
| F8 | Next Breakpoint |
| Shift+F8 | Previous Breakpoint |
| Ctrl+Shift+F9 | Clear All Breakpoints |
| Alt+6 | Call Stack |

## Search rows

A b-tree seek compares the key it wants with records on each page on its way down to the row. Each page is searched through a page reference. The b-tree manager searches the pages above the leaf through its own **Page Reference**. The leaf page is searched through the page reference that the page manager's page handle points to, the handle's **Page Reference**. While a search runs, its page reference has a **Search** row. It gives the record the search last read, as its page and slot. Step it with **Step Next** to watch the search work its way through the slots of a page. The row clears once the search returns.

The entry the b-tree manager follows down to the leaf is its **Non-Leaf Record** row. It clears once the leaf page is reached.

When the index data set session fetches a row by its key, it sets up the leaf page before it hands the page to the row. The page comes back from the descent in a page handle, the session's **Page Handle** row. It fills in as the session starts setting up the page, and holds the page's buffer until the leaf page has been searched. Its values then clear. Meanwhile the session's **Page Context** row shows the page context it sets up, and the buffer once the page handle has cleared. While the page handle holds the buffer, the page context's **Buffer Descriptor** is off. Turn it on to connect it to the buffer.

The fetch then copies the row's columns into the scan's prefetch buffer. While it does, the session's **Fetched Row** row shows the row it was handed, with the **Record** it copies from. It clears when the fetch returns.

A search row steps and takes breakpoints like any other value. It stays empty unless the run captured page reads - see **Capture** on the Trace menu.

## Stack fields

Some objects live on a function's stack for the length of one call, such as the page reference a b-tree manager searches a page through. They show as a field of the object that uses them, embedded in its box, such as a b-tree manager's **Page Reference**.

Their values are there only while the call they belong to runs. When it returns the field clears, so these short lived values show only while stepping through that call or stopped at a breakpoint. They step and take breakpoints like any other value, and a breakpoint on one stops in every call that fills it. They need **Stack Memory** on under **Capture** on the Trace menu when the query is recorded.

## Templates

**Templates**, at the right of the command bar, sets the fields and calls for a topic in one go.

- **Default** clears the templates applied, the fields and calls turned on or off on boxes, the **Calls** toggle, and the summaries and rows opened or closed, so the tree is back as it first appeared. It leaves embeds alone.
- **Expressions**, **Locks**, **Iterator Get Row**, **Latching**, **Seeks** and **Hash Join** come with the app. Each turns on what one topic needs, such as the lock owners and the lock calls with their resource, mode and result for **Locks**, or the Current Call bar on every iterator and the value each **GetRow** returns for **Iterator Get Row**.
- Your own templates are listed after the ones that come with the app.
- **Save Template** saves what is applied now - the templates, and the fields and calls changed on boxes - as a template of your own. A field changed on one box is saved for every box of the same class. The dialog asks for a name and shows where the template is saved.

A template applies on top of what is already applied, so two can be combined. Where two set the same field, the one applied last wins. Applying a template also puts back the fields and calls you changed on the boxes it covers. The templates applied are remembered for the next run.

## View menu

- **Output** - the Output band, the same as **Output** in the tab strip
- **Calls** - the Current Call bars, the same as **Calls** in the tab strip
- **Call Stack** - the call stack bar, the same as **Call Stack** in the tab strip
- **Value Changes** - marks the values that changed since the playhead last moved, and each record row that moved on to another record
- **Data Changes** - lights the lines that data moved along as the playhead moved
- **Activity Bar** - a strip across each box marking when its object changed over the run, each change in the colour of its function's category
- **Offsets** - each field's offset in its object, in a column beside its name
- **Reset All** - clears the field choices, the embeds you added and the templates applied

## Configuration menu

With **Developer Options** turned on in [Settings](/docs/user-guide/settings), a **Configuration** toggle joins the tab strip of the Execution Trace and the Compilation Tree. While it is on, right-clicking a box, a row or a container selects it and opens the Configuration menu in place of the usual one, for changing how the tree is laid out. Clicking works as usual, so values can still be stepped.

- **Field Rules** - for a row, the field's name, the **Class** its rules belong to, then how the field is drawn:
  - **Display** - **Reference** as a box of its own, **Embed** inside the box with its own rows, **Table** for a list drawn as a table, or **Value** as a row with its value
  - **Direction** - the end of the row its line leaves, **Left** or **Right**, for a field drawn as a box of its own
  - **Position** - beside or below its owner
  - **Ordinal** - its place above the other rows of the box

  **Default** leaves each to the layout, and a choice the field cannot take is greyed out. Then come its options to turn on and off, such as **Own**, **Container** and **Collapse**. **Edit Rules** shows them as text to edit, with **Apply**.
- **Class Rules** - for a box, the **Class** and the rules that class takes, such as **Container**, **Shared** and **Embed**.
- **Local Definition File** - every change is saved as a line in a local file, read over the layout the app comes with. It lists the file's lines, each with **Remove the Line**. **Copy Path** copies where the file is, **Reload** reads it again after it has been edited outside the app, and **Clear** removes every line.

Each option shows **Local** beside it when it comes from the local file.
