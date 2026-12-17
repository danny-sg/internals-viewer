# Query Tree layout

The Query Tree draws the Execution Trace and the Compilation Tree. This note sets out the rules its layout follows: how big a box is,
where it goes, how lines run between boxes, and what keeps a layout still while a run plays.

The layout engine is in `src/InternalsViewer.UI.Graph/`, with its own model (`Models/`) and no knowledge of the app. The app sizes the
boxes, applies the tree rules that move boxes (output columns and Bottom Right boxes), and maps the result back in
`src/InternalsViewer.UI.App/ViewModels/Query/Trace/QueryTree/QueryTreeLayout.cs`. The engine's own tests, the recorded scenes and
copied layouts are in `InternalsViewer.UI.Graph.Tests`, and the tests that go through the app are in the matching folder of
`InternalsViewer.UI.App.Tests`. Where a test holds a rule, the rule names it. The tests are the rules and this note is the map to them.
Values and constant names are as of December 2026.

## Principles

- **Position carries meaning.** Where a box sits says what it is to its parent: a child, an owned object, an input, a member of a
  container. Placement is rule based and deterministic. Annealing, force-directed and other search-based placement are ruled out, because
  they move boxes for reasons the reader cannot see.
- **A layout stays still.** Boxes keep their place and width while values change during a run. Only a change of shape lays the tree out
  again.
- **Our own code.** No graph layout library (MSAGL, dagre etc.). These rules do not fit a general layered layout.
- **The Query Tree only draws.** It knows nothing of Full Trace types. The Execution Trace and the Compilation Tree build its nodes, rows
  and links.
- **Place, then route.** Boxes are placed first and lines are routed around them. Nothing moves after routing. Only the container
  outlines grow, to take in the lines between their members.
- **No fixed side for a line.** Each line picks the side it leaves and enters by. The rules below say when a side is forced.
- **Measure over the recorded scenes.** A routing change is judged by its totals over every recorded scene, not by how one tree looks.
  See [Measuring a change](#measuring-a-change).

## Terms

| Term | Meaning |
|---|---|
| Node, box | One object or stage. An optional operator header, a title, then rows. |
| Row | One property, value or table row of a box. A line can start or end at a row. |
| Title row | Row -1. A line from the title rather than from a row. |
| Child | A node hung from its parent, or from one of its parent's rows. |
| Owned child | A child its parent owns. It hangs below the owner. |
| Side child | A child in a column to the right of its parent, level with its row. |
| Container | An operator's outline around its iterator and the nodes that belong to it, headed by the operator. |
| Panel | A light green outline with no operator, headed by its name. |
| Tree line | A line from a parent to a child, placed with the boxes. |
| Link | Any other line between two boxes. It may start and end at rows. |
| Data link | A link a value flows along. It ends in an arrowhead where the data arrives. |
| Lane | 12 px. The spacing between lines that do not share a route. |
| Output band | A strip along the top that holds the pinned output boxes. |
| End lead | The straight run into a box: 12 when the tree has data (arrow 7 + lead-in 5), otherwise 6. |

## Directions

**Top Down** hangs children below their parent. **Left Right** hangs them to the right. Most rules apply to both. Output columns,
Bottom Right boxes, shared children, Near sets, fitting and raising, and aligned columns only exist in Left Right.

## Spacing values

| Value | Px | Constant |
|---|---|---|
| Scene margin | 16 | `GraphLayout.Margin` |
| Gap between columns and between roots | 20 | `ColumnGap` |
| Gap between stacked boxes | 12 | `RowGap` |
| Lane | 12 | `LinkGap` |
| Gap from a parent to the row of children below it (Top Down) | 40 | `GraphLayoutNode.LevelGap` |
| Extra room for lines beside a container | 48 | `ContainerSideGap` (4 lanes) |
| Owned child indent | 24 | `OwnedIndent` |
| Gap between owned set lanes | 12 | `OwnedLaneGap` |
| Container and panel padding | 6 | `PanelPadding` |
| Clearance around a container | 8 | `ContainerMargin` |
| Raised container below its parent container's top | 30 | `GraphPlacer.ContainerStagger` |
| Clearance around an outside block | 24 | `GraphMeasurer.OutsideClearance` |
| Output band lane from the left edge | 28 | `OutputLane` |
| Tree shift when lines run into the output band | 36 | `OutputGutter` |
| Arrowhead length and half width | 7, 3.5 | `GraphConnection` |
| Arrow lead-in | 5 | `GraphLayoutTree.ArrowLeadIn` |
| Hop radius | 4 | `GraphHop.Radius` |

## Stability

### Shape

A tree's shape is its boxes and its links. A box counts by its id, parent, row, row count, and whether it is owned, on a right row,
collapsed or a stage. Values are not part of the shape.

When the shape is unchanged the scene is placed with the new values, and every box keeps its position and size. The lines, container
outlines and output band are kept as they were.

- `A_Tree_With_The_Same_Boxes_Rows_And_Links_Has_The_Same_Shape_Whatever_Its_Values`
- `A_Box_That_Appears_Moves_Or_Changes_Its_Rows_Or_A_New_Link_Changes_The_Shape`
- `Placing_New_Values_Keeps_The_Laid_Out_Positions`, `Placing_New_Values_Keeps_The_Output_Band`

A link counts by its ends, rows included, so the row a link ends on must not depend on values. A link into a buffer ends on the slot
its pointer names, whether or not a value is read through it at that step. An output program that sits idle while the scan sends the
row itself keeps the lines it has when it runs. Only a link with no slot of its own takes its end row from the value it reads.

- `A_Link_Ends_On_The_Row_It_Points_At_Before_That_Row_Holds_A_Value` (`SnapshotTreeViewModelTests`)
- `A_Variant_Load_Names_The_Slot_It_Points_At_While_Its_Program_Sits_Idle` (`InternalsViewer.Query.FullTrace.Tests`)

### Fixed layouts (Execution Trace)

- The Execution Trace keeps up to 8 laid-out scenes. One is reused when the tree, root, fields version, activity and offset visibility,
  dragged widths and shape all match.
- The first width a box is laid out with is kept, for each box and collapsed state. A wider value that arrives later does not widen it
  (`A_Node_Keeps_The_Width_It_Was_First_Laid_Out_With_When_A_Wider_Value_Arrives`).
- A dragged width and a collapsed width are not kept (`A_Width_The_User_Dragged_Is_Not_Kept_Once_The_Drag_Is_Cleared`,
  `A_Container_Opens_At_Its_Own_Width_After_Being_Laid_Out_Collapsed`).
- The kept widths are dropped when the key or the toggled lists change.

### Run survey (Execution Trace)

The Execution Trace surveys the whole run before it draws a step. For each node it records:

- Every property and cell the node has at any step, in order, as a template. A step without one still shows the row, empty, so rows
  never come and go. A property is left out when its field is switched off as unused.
- The longest value each row takes, and the longest title and detail.
- Whether its detail is ever a value. A node whose detail only ever names its field has no detail, so it is drawn as its title only.

Lengths are counted with trailing spaces trimmed. The Compilation Tree has no run survey, so its longest value is the current one. These
tests are in `InternalsViewer.Query.FullTrace.Tests` (`TraceTreeRunMapTests`):

- `A_Cell_Missing_At_A_Position_Is_Kept_Empty_With_The_Longest_Value_The_Run_Gave_It`
- `Trailing_Spaces_Do_Not_Count_Towards_The_Longest_Value`
- `Without_A_Run_The_Longest_Value_Is_The_Current_One`
- `A_Node_Whose_Detail_Only_Ever_Names_Its_Field_Has_No_Detail`

## Box sizing

### Heights

| Part | Px |
|---|---|
| Activity bar, above everything else when activity is visible | 5 |
| Operator header of a profiled operator | 28 |
| Title | 22 |
| Row | 20 |
| Title and value cell of a node with no rows | 44 |

- A node with an operator header and no rows is its headers only.
- A node with no rows that is a stage, or has a detail, has a value cell under its title (44 in all).
- Any other node with no rows is its title only (`Only_A_Node_With_A_Value_Has_A_Value_Row`).
- A collapsed container is its operator header only: a 16 px box in a 28 px outline (`A_Collapsed_Container_Is_Only_Its_Operator_Header`).
- The activity bar makes the node taller rather than covering the title
  (`The_Activity_Bar_Sits_Above_The_Title_And_Makes_The_Node_Taller`).
- A table heading is written upright when its row has headings, the heading has a name, it spans more than one row, and the name fits
  the span at 6.7 px a character against 20 px a row (`A_Table_Heading_With_Room_Is_Written_Upright_In_A_Narrow_Column`,
  `A_Table_Heading_With_No_Name_Is_Never_Written_Upright`).
- A table spans its own rows only. It ends at a row labelled in its column or further left, such as the first row of an embedded box
  (`A_Table_Heading_Spans_Only_Its_Own_Rows_When_An_Embedded_Box_Follows_It`).

### Widths

- **Size to Fit.** A box is as wide as Size to Fit makes it, from one measure (`A_Node_Is_As_Wide_As_Size_To_Fit_Makes_It`). The
  measure is the widest of the title line (name, badges, summary chevron), the operator header, each row and the detail, plus 6 px padding
  each side and 2 px slack.
- **Limits.** At least 190. A node with no rows is at most 360. A node with rows is at most 360, or 520 for a table. Cells and value
  names may take it past its limit (`A_Node_With_A_Data_Value_Grows_Past_The_Usual_Width_To_Fit_It`,
  `A_Table_Is_Wider_Than_A_Plain_Node_And_Keeps_Its_Width_When_Its_Operands_Change`).
- **A dragged box** is the dragged width, but never under 190. The box beside it keeps its gap
  (`A_Dragged_Width_Sets_The_Width_Of_Its_Box_And_The_Box_Beside_It_Keeps_Its_Gap`,
  `A_Box_Dragged_Narrower_Than_Its_Text_Stops_At_The_Smallest_Box_Width`).
- **A collapsed container** is its operator header's width (`A_Collapsed_Container_Is_Only_As_Wide_As_Its_Title`).
- **A summary chevron** takes 12 px at the right of the title of a box with more than its header and Current Call bar
  (`A_Box_With_A_Summary_Chevron_Makes_Room_For_It_In_Its_Header`).

### Values and cells

- A value is measured with trailing spaces trimmed (`Trailing_Spaces_In_A_Value_Do_Not_Widen_A_Node`).
- When the run survey gives a row a longest value, the row makes room for it at 7.3 px a character, or 6.7 for a name. A short value
  takes only the room its own longest value needs.
  - `A_Data_Value_Takes_The_Room_Of_The_Longest_Value_It_Takes_In_The_Run`
  - `A_Node_Is_Wide_Enough_For_The_Longest_Value_A_Row_Takes`
  - `A_Short_Value_Takes_Only_The_Room_Its_Longest_Value_Needs`
  - `A_Node_Keeps_Its_Width_When_Its_Values_Change`
- Without a longest value, a data row reserves 220 px and a plain row 150 px. With one, the reserve is a single cell (56 px).
- A cell is at least 56 px, or its text plus a 10 px column gap.
  - `Each_Added_Column_Makes_Room_For_Its_Heading_And_Cells`
  - `A_Column_Is_Wide_Enough_For_The_Longest_Value_Its_Cells_Take`
  - `A_Third_Column_Widens_For_Its_Longest_Text`, `A_Table_With_A_Third_Heading_Makes_Room_For_Its_Column`
  - `A_Table_With_Its_Detail_Column_Turned_Off_Is_Narrower`, `A_Table_Leaves_Its_Values_The_Same_Room_As_A_Plain_Row`
- A linked row adds 12 px for its chevron, a breakpoint watch 12 px and an expression icon 14 px.
- A row that repeats its name needs no value column (`A_Row_That_Repeats_Its_Name_Needs_No_Value_Column`). A value shown with its name
  makes room for the name (`A_Value_Shown_With_Its_Name_Makes_Room_For_The_Name`). A list name widens the column before its items
  like a field name (`A_List_Name_Widens_The_Column_Before_Its_Items_Like_A_Field_Name`).
- Labels and plain row names in the same column are sized apart, so a short label does not take the width of a long name beside it
  (`A_Label_Column_Is_Sized_Apart_From_The_Names_Of_Plain_Rows_Beside_It`). When a table or boxed row heads deeper rows in that column,
  its labels and names share one width (`A_Label_Column_Shares_Its_Width_With_The_Names_Beside_It_When_A_Table_Is_In_The_Column`).
- Offsets add their own column (`Offsets_Widen_A_Node_By_Their_Column`).

## Placement

### Order of work

1. Size every node.
2. In Left Right, move output inputs and Bottom Right boxes under their container root. Each move adds a link from the old parent
   row, so the original line is still drawn.
3. Give each child its placement.
4. Arrange. Route the links once with spacing not enforced, only to see where they go, and grow the gaps they crowd. Arrange again if
   any gap grew.
5. Line up the aligned columns, and arrange again if anything moved.
6. Order the owned sets, then arrange a final time.
7. Route the links with spacing enforced, refine the routes, then route the lines into the output band.
8. Grow the container outlines to take in the routed lines. A final container or panel border stays at least 4 px from each bend, fork or
   merge. Only the outline grows. A straight line may cross the border, and an ordinary crossing is not a junction.

### Placement types

Each child gets one placement, checked in this order:

1. **Output** (Left Right). An input a child operator reads, moved into that operator's output column.
2. **Bottom Right** (Left Right). A box placed at the bottom right of its container.
3. **Below**. An owned child, a shared child, or in Top Down a child of the title row. A shared child (Left
   Right) is not owned and is in the same container as its parent.
4. **Side**. Everything else.

A Below set of owned inputs can then become **Near** (see [Owned sets](#owned-sets-left-right)).

A child is on the right when it is an owned input, the child of a row marked right, or a shared child of a row. A node's layout
container is its operator container, or its panel when it has none.

### Roots and the output band

- Top Down places separate roots side by side, 20 px apart (`Separate_Roots_Are_Placed_Side_By_Side`). Left Right stacks them, 20 px
  apart (`Separate_Roots_Are_Stacked_In_Left_Right`).
- Pinned boxes sit in the output band, left to right from the top left margin, 20 px apart. The band is the tallest pinned box plus a
  margin above and below, and the tree starts a margin below it (`An_Output_Box_Sits_At_The_Top_Left_On_A_Band_Above_The_Tree`).
- An unlabelled link from the tree to a pinned box runs left to a lane 28 px from the left edge, then straight up to the box. When there
  is any such link, the tree moves 36 px right to leave the left edge to these lines.
  - `A_Line_Into_The_Output_Band_Runs_To_The_Left_Edge_And_Then_Up`
  - `The_Tree_Moves_Right_To_Leave_The_Left_Edge_To_Lines_Into_The_Output_Band`
- A labelled link to a pinned box is routed like any other link (`A_Labelled_Line_Into_The_Output_Band_Takes_Its_Own_Route`).
- A line that crosses into the band jogs halfway between the lowest pinned box and the bottom of the band.
- A line that comes up into the band and then runs left along it into its box turns where it comes up, with no step to the right. The
  run into the box keeps at least 12 px, so a line scrolled under its box steps out only that far. The label on the run stays centred on
  what is left of it, and is left out when the run is too short for it.
  - `A_Line_That_Turns_Along_The_Band_Into_Its_Box_Turns_Where_It_Comes_Up_With_No_Step`
  - `A_Line_Scrolled_Under_Its_Box_Steps_Out_Only_Far_Enough_To_Turn_Into_It`
  - `A_Labelled_Line_Into_The_Output_Band_Has_No_Step_To_The_Right_When_The_Tree_Scrolls_Across`
  - `A_Label_On_A_Line_Along_The_Band_Stays_Centred_On_What_Is_Left_Of_It`
  - `A_Label_Is_Left_Out_When_Its_Line_Along_The_Band_Is_Too_Short_For_It`
- The scene reaches a margin past the furthest box or line.

### Top Down

- Below children sit in one row in their input order, 20 px apart, with the parent centred over them. A single child sits directly
  below its parent.
  - `Children_Sit_Side_By_Side_Under_A_Parent_Centred_Over_Them`
  - `Children_Keep_Their_Order_Left_To_Right_On_One_Row`, `A_Parent_With_One_Child_Sits_Directly_Above_It`
  - `Children_With_Children_Sit_Side_By_Side`
- The row starts 40 px below the parent, plus the most room any child in it needs above it. The line bus runs halfway down the gap.
- A child of a row (not the title row) goes to the side column
  (`A_Child_Of_A_Nested_Row_Sits_To_The_Right_And_Connects_From_That_Row`).
- Stages get no special place (`Stages_Without_Children_Stay_In_The_Row`).

### Side columns

- All the side children of one parent share one left-aligned column to its right.
- The column is 20 px past the parent, plus the lanes of the lines into it, plus 48 px when any side child is in a different container
  from the parent. The lanes are 12 px for the first row with children and 12 px for each further one
  (`A_Container_Beside_Its_Parent_Leaves_Four_Lanes_Of_Room_For_Lines_Between_Them`).
- A side child's title is level with the middle of its row, or with the parent's title for the title row. It never sits above the
  parent's top. It is only ever pushed down: when it would overlap the child above, it goes 12 px below it, plus 2 px across one
  container edge or 8 px across two (`Left_Right_Puts_Children_In_A_Column_To_The_Right_Level_With_Their_Row`).
- Each row's line takes its own lane, 12 px left of the column for the first row and 12 px further left for each further row. The
  children of one row share that one line (`Children_Of_One_Row_Share_One_Line_Out_Of_It`). A single child level with its row gets a
  straight line.
- **Raised container** (Left Right). A first side child that starts its own container, beside a parent in another container, rises to
  30 px below the top of the parent's container. When its column is within 20 px of the parent container's root box, it goes no higher
  than 12 px below that box. Later children keep their place level with their rows
  (`The_First_Child_Operator_Sits_Just_Below_The_Top_Of_Its_Parent_Operator_And_The_Next_Keeps_Its_Place`).

### Owned sets (Left Right)

An owned set is the owned children named by one row. A set hangs below its owner, indented 24 px, and is reached by one lane from its
row.

- `An_Owned_Object_Sits_Below_Its_Owner_And_A_Reference_Beside_It`
- `An_Owned_Object_Is_Reached_From_The_Row_That_Names_It`
- `Owned_Objects_Named_By_One_Row_Share_One_Lane_Beside_The_Owner`

**Order.** By default the sets go in reverse row order. Sets inside the owner's container come first, then sets outside it, then
panels. The [owned set order](#owned-set-order) may then change it.

**Lanes.** Each set on the same side takes a lane 12 px further out. A lane on the right also passes 12 px outside the widest owned box
above it (`A_Lane_To_A_Lower_Owned_Object_Passes_Outside_A_Wider_One_Above_It`). A set outside the owner's container adds 6 px. The
owner moves right by the room its left lanes take.

**Right side.** An owned input hangs on the right. Its right edge is 24 px in from the owner's right edge, but it never starts left of
the 24 px indent.

- `An_Owned_Input_Leaves_The_Right_End_Of_Its_Row_And_Hangs_On_The_Right`
- `An_Owned_Object_On_A_Right_Row_Leaves_The_Right_End_Of_Its_Row_And_Stays_Below_Its_Owner`

**From the bottom.** A left set from the title row takes a lane 12 px in from the owner's left edge and
starts from the owner's bottom. A single child centred under the owner gets a straight drop.

- `A_Wrapped_Iterator_Hangs_From_The_Bottom_Of_Its_Profile_Below_Its_Plan_Object_Without_Crossing_It`

**Stacking.**

- Sets inside the owner's container stack straight under the owner, 12 px apart (18 with data), whatever stands beside it
  (`A_Node_In_A_Container_Sits_Under_Its_Iterator_Even_With_A_Tall_Branch_Beside_It`).
- Sets outside it stack below both the owner and its side column
  (`A_Child_Starts_Beside_Its_Parent_And_What_The_Parent_Owns_Goes_Below_The_Child`). Each gap is 12 px, plus 6 with data when the
  child does not enter a container, plus 8 px for each container edge between it and the box above.

**Turns and entry.**

- A drop turns into a plain child one end lead above it.
- A drop into a child that enters a container or panel turns 8 px above the outline
  (`A_Line_Dropping_Into_A_Panel_Turns_Eight_Pixels_Above_It`).
- With data, the drop is long enough for an arrow and its lead-in
  (`With_Data_An_Owned_Child_Is_Entered_By_A_Drop_Long_Enough_For_An_Arrow_And_A_Lead_In`).
- A child with an operator header is entered from the side at its title
  (`A_Line_Into_An_Owned_Node_With_A_Header_Enters_From_The_Side_At_Its_Title`).
- A lane that falls more than 24 px inside both edges of the child drops straight into it
  (`A_Lane_Over_An_Owned_Box_Drops_Straight_Into_It`).

**Near sets.** A set of owned inputs is moved beside the owner when it is on a row after the last row with side children, all its
members are leaves, and it links into the side column. It goes in a column past the owner's right lanes, level with its rows
(`An_Owned_Input_Linking_Into_A_Child_Beside_Its_Owner_Sits_Right_Of_The_Owner_Level_With_Its_Row`).

### Containers and panels

- An outline covers its members and the lines between them, with 6 px padding. Nothing else is inside it
  (`A_Panel_Covers_Its_Nodes_With_Six_Pixels_Around_And_Leaves_The_Rest_Out`).
- A container takes its header and icon from the first member with an operator, and its colour and tab from the node that starts it.
  It expands and collapses through that node.
  - `A_Container_Takes_Its_Header_From_The_Profiled_Operator_And_Surrounds_Its_Nodes`
  - `A_Container_Takes_The_Title_Icon_And_Colour_Of_The_Object_That_Starts_It`, `A_Container_Takes_Its_Tab_From_The_Object_That_Starts_It`
  - `A_Container_Expands_And_Collapses_Through_The_Node_It_Is_Named_For`
- A panel has no colour, is headed by its name and can be collapsed (`A_Panel_Is_A_Container_Headed_By_Its_Name_That_Can_Be_Collapsed`,
  `A_Panel_Around_An_Executor_And_Its_Program_Is_Drawn`).
- A profiled operator's header is part of its node, and its rows start below it (`A_Profiled_Operator_Adds_A_Header_Above_The_Title`,
  `An_Operator_Node_Keeps_Its_Operator_Header_Above_Its_Rows`).
- A container root is inset so its outline sits 2 px inside the room left for it.
- A side column that leaves the container starts past the container's right edge.
  - `A_Container_Keeps_The_Inputs_Of_What_It_Wraps_Out_Of_Its_Space_When_Its_Plan_Object_Is_Shown`
  - `A_Container_Raised_Beside_Its_Parent_Container_Sits_Right_Of_The_Nodes_Hanging_Out_Of_It`
  - `A_Plan_Object_Sits_Under_Its_Profile_And_Keeps_What_The_Iterator_Leads_To_Out_Of_The_Container`
- The exception is a side column that a lane to a lower box passes outside. The lane takes the container's edge out past the column
  wherever the column sits, so the column stays beside its box at the usual gap
  (`A_Child_Outside_The_Container_Stays_Beside_Its_Row_When_A_Lane_To_A_Lower_Box_Passes_Outside_It`).
- A node below a container keeps clear of it. The line into it turns 8 px below the outline
  (`A_Node_Below_A_Container_Keeps_Eight_Pixels_From_It`).
- A container beside its parent keeps 8 px from the line into it (`A_Container_Beside_Its_Parent_Keeps_Eight_Pixels_From_The_Line_Into_It`).

**Plan objects** are shared children. They hang below on the right. Because sets go in reverse row order, a plan object sits above a
wrapped iterator hung from the bottom (`A_Plan_Object_Hangs_Below_Its_Iterator_And_Keeps_Its_Container_Clear_Of_The_Inputs`).

**Output columns.** An owned input with no children, whose links all go to one other container hanging below its owner, moves into that
container. It sits in a column at the left, below the root's header, 12 px apart, and the root moves right by the column's width plus
20 px (`An_Input_Read_From_A_Child_Operator_Sits_In_That_Operators_Output_Column`).

**Bottom Right boxes** go below the lowest box inside the container (or in a Near set), not below a column beside it. Each lines up with
the rightmost inside edge, but never starts left of the root.

- `A_Bottom_Right_Box_Sits_Below_Every_Other_Box_In_Its_Container_And_Lines_Up_With_The_Rightmost`
- `A_Bottom_Right_Box_Wider_Than_Its_Container_Starts_At_Its_Left_And_Keeps_The_Boxes_Beside_It_Outside`
- `A_Bottom_Right_Box_Sits_Below_Its_Container_Not_Below_A_Column_Beside_It`

### Fitting and raising (Left Right)

- **Fitting.** When a node has both side children and owned sets outside its container, the owned block may move up and the side column
  right, to fill the space below the owner. A candidate puts the block 24 px below a side box or under the main column. The side column
  then clears the block by 24 px plus any grown gap. The smallest bounding area wins, then the smaller shift, then the smaller move
  (`A_Panel_Its_Owner_Owns_Rises_Into_The_Space_Below_The_Owner_Left_Of_A_Tall_Child`).
- **Raising panels.** A left panel that follows an outside owned box with a side column rises into the space under that box's main
  column. The box's side column moves right to clear it (`A_Panel_Rises_Under_The_Owned_Box_Above_It_Clear_Of_That_Box_Side_Column`).

### Growing crowded gaps

The first, unenforced routing shows where the links go. Each run of a line at least 12 px long lies in a channel between the nearest
boxes or container walls on either side.

- A channel with n lines needs (n + 1) lanes plus 6 px each side. It grows when it is more than 1 px short.
- A crowded horizontal channel moves the box below it down. A crowded vertical channel moves the box to its right along. Between a side
  column and a fitted block, the side column moves right.
- It runs once.
- After the final routing, a second pass looks for links that pass a box they do not connect inside the side clearance, or cross a line
  at a box side inside that clearance. A gap holding such a link grows to the side clearance each side plus a lane for every other line
  beside it. Lines with their low wall at the same edge count together, tree lines included. Each box moves once, by the most any of its
  gaps needs. The links are then routed again with the side rules on (see Routing).
- `Crowded_Gaps_Grow_So_Links_Keep_Clear_Of_Nodes_And_Each_Other`
- `Links_Through_The_Gap_Beside_A_Raised_Panel_Get_A_Lane_Each`
- `Links_Between_A_Risen_Panel_And_The_Container_Beside_It_Keep_A_Lane_Apart`

### Aligned columns (Left Right)

Nodes aligned by one name start in one column. The column is at the group's furthest current position, and right of every node that is
not aligned, plus 20 px.

- `Nodes_Aligned_By_One_Name_Start_In_One_Column`
- `An_Aligned_Column_Starts_Right_Of_Every_Other_Node`
- `An_Aligned_Column_Stays_Close_To_A_Container_Holding_A_Plan_Object`

### Owned set order

For an owner with two or more sets, each set's target is the highest node outside the set that its subtree links to.

- With 7 sets or fewer, every order that keeps the inside, outside and panel groups is tried. The cost of an order is the distance from
  each set to its target, plus 400 for each pair on one side in ascending row order, 400 for each right set below a linked set, and 600
  for each pair of linked sets whose targets are in the opposite order. Only a strictly cheaper order replaces the default.
- With more, linked sets go first, in the order of their targets.
- `Owned_Inputs_Sit_In_The_Order_Of_What_They_Link_To`

### Collapse and expand

- A collapsed node stays visible and everything below it is hidden. Only a node with children can be collapsed.
  - `Everything_Is_Visible_By_Default`, `A_Collapsed_Object_Hides_Everything_Below_It`
  - `An_Object_Without_Children_Is_Never_Collapsed`, `A_Collapsed_Object_Knows_Something_New_Is_Inside`
  - `A_Subtree_Holds_An_Object_And_Everything_Below_It_Even_When_Collapsed`
- A collapsed container hides its own nodes. An inner operator reached through them hangs from the collapsed root instead, as a side
  child level with its title. Links move to the nearest visible box, at its title when it is a collapsed container
  (`A_Collapsed_Container_Hides_Its_Own_Nodes_And_Hangs_Inner_Operators_From_Its_Root`).
- Every line from a row of a collapsed container meets its header (`Lines_From_The_Rows_Of_A_Collapsed_Container_Meet_Its_Header`).
- Expand All opens an object and everything below it. Collapse All closes them and leaves the parent. On a variable, both act on what it
  holds and not on the other variables. Only an object with something to collapse offers Expand All (`QueryTreeExpanderTests`).

## Lines

### Tree lines and links

- Tree lines are placed with the boxes and are never rerouted. Links go round them
  (`A_Link_Goes_Round_A_Branch_Rather_Than_Cross_Its_Line`).
- Links are routed data links first, then labelled links, then shortest first. A second link with the same ends and rows is skipped.
- Each child and link has a connection that holds its whole path, from box edge to box edge, shared trunk included. The scene draws each
  stretch once, so no two drawn lines overlap.
  - `Each_Child_And_Link_Has_A_Connection_From_Its_Node_To_The_Node_It_Reaches`
  - `Each_Link_Keeps_Its_Whole_Path_From_Its_Node_To_The_Node_It_Reaches`
- A link between two rows of one box loops out of its right side, at least a lane clear of it
  (`A_Link_Between_Two_Rows_Of_One_Node_Loops_Out_Of_Its_Right_Side_From_One_Row_Into_The_Other`).
- A dotted link is a fill, so it reads as output leaving below a box and input arriving at another. Input comes in from the right, as
  it does across the tree. It leaves the bottom of its box and enters the right of the header of the box it fills. It is dotted all
  the way and only joins lines of its own style.
  - A source shown as a row of another box leaves from the right of that row.
  - A box in the Output band can also be entered from below, since the band is at the top of the scene.
  - When no route uses those sides, the link is routed again leaving from the right and entering any side, so it is never left
    without a line.
  - `A_Dotted_Link_Leaves_The_Bottom_Of_Its_Node_And_Is_Dotted_All_The_Way`
  - `A_Fill_Into_A_Box_Enters_The_Right_Of_Its_Header`
- A line from an output row is drawn in the output colour and routed like any other (`The_Line_From_An_Output_Row_Is_An_Output`).

### Labels

A label goes on the longest stretch it fits beside, centred above or below a horizontal stretch, or right or left of a vertical one. It
sits 2 px off the line and 4 px clear of everything else. Once placed, it is an obstacle with 6 px around it. Labelled links are not
bundled, shifted or straightened (`A_Labelled_Link_Puts_Its_Label_Beside_Its_Line_Clear_Of_The_Nodes`).

### Ports

- A line leaves or enters a box beside its row: at the row's middle, then 5 px and 10 px either side while the row has room. A row has 3
  ports, a title 5. Two lines never use ports closer than 4.5 px (`A_Link_To_A_Row_Enters_The_Target_Beside_That_Row`,
  `A_Link_To_A_Row_Ends_Beside_That_Row`).
- A link to the box directly below leaves from the bottom and enters at the top
  (`A_Link_To_The_Node_Below_Leaves_From_The_Bottom_And_Enters_At_The_Top`). Other title links may use the top or bottom at a cost.
- In Left Right some sides are forced:
  - A link from an owned box, or from a right row, leaves the right side (`A_Link_From_An_Owned_Node_Leaves_Its_Right_Side`).
  - A link into a right row enters its right end (`A_Link_Into_A_Right_Row_Enters_The_Right_End_Of_That_Row`), going round if it has
    to (`A_Link_To_A_Row_Entered_Only_From_The_Right_Goes_Round_To_Its_Right_End`).
  - A link that leaves the right of a row enters the right of a box in the same container
    (`Links_Leaving_The_Right_Of_A_Row_Enter_The_Right_Of_A_Box_In_The_Same_Container`).
- When the ports run out, a forced right exit falls back to the left, then to the row middle whether it is taken or not
  (`A_Row_With_Every_Right_Port_Taken_Still_Gets_A_Route`). A line always gets a route.
- A port's first stretch may not cross another box or an arrowhead's area. Through a container it also keeps 8 px from the other
  boxes of that container (`A_Link_Into_A_Container_Keeps_Eight_Pixels_From_The_Boxes_It_Passes_On_Its_Way_In`).
- A profiled operator is met at its title and its bottom, below the container header
  (`Lines_Meet_A_Profiled_Operator_At_Its_Title_And_Bottom_Below_The_Container_Header`).

### Sharing, merging and branching

Two lines share a route only when they go into the same box **and** the same row. "The same box" is not enough.

A link may join an existing tree line into that row even when it comes from another box. When both data arrows point back toward
the same source row, it is their destination in data flow: the shared arrival is not limited to a short outgoing stalk.

- Lines into one row join before they reach it, just outside the box (`Links_Into_One_Node_Join_Before_They_Reach_It`,
  `A_Link_From_Another_Row_Into_The_Same_Row_Joins_The_First_Just_Outside_The_Node`,
  `A_Link_Into_A_Child_From_Another_Row_Of_Its_Parent_Joins_The_Line_To_The_Child`).
- Lines into different rows of one box never share a line or run along each other
  (`Links_Into_Different_Rows_Of_One_Node_Never_Share_A_Line`, `Connections_Into_One_Node_From_Different_Rows_Never_Run_Along_Each_Other`,
  `A_Line_Is_Only_Clear_Along_Another_Link_When_Both_Go_Into_The_Same_Row`).
- Lines from one row leave as one trunk and branch off it near each target, one hop out for each row.
  - `Links_From_One_Row_To_Different_Nodes_Leave_By_One_Line`
  - `Links_From_One_Row_Into_Several_Rows_Of_A_Node_Leave_It_As_One_Line_And_Branch_Off_It`
  - `Links_From_One_Row_Into_Different_Nodes_Leave_It_As_One_Line_And_Branch_Off_It`
  - `A_Link_From_The_Same_Row_Into_Another_Row_Branches_Off_The_First_Just_Outside_The_Node`
  - `A_Link_From_The_Same_Row_Into_Another_Node_Branches_Off_The_First_Just_Outside_It`
- A branch is never within 12 px of the end of the line it leaves, on another route, or within 8 px of a crossing. A join is never within
  12 px of the start of the line it joins, on another route, or close to where another source's line leaves its box.
- Links between rows of two boxes take their lanes in row order and never cross each other, even when they started on different sides
  (`Links_Between_Rows_Of_Two_Nodes_Take_Their_Lanes_In_Row_Order_And_Never_Cross_Each_Other`,
  `Links_Between_Rows_Of_Two_Nodes_That_Took_Different_Sides_Are_Routed_Together_Without_Crossing`).

### Spacing and clearance

- **A lane apart.** Lines that do not share a route stay at least a lane (12 px) apart side by side.
  - `A_Line_Is_Not_Clear_Closer_Than_A_Lane_Beside_Another_Route`
  - `Different_Routes_Rarely_Run_Closer_Together_Than_A_Lane`
- **Crossing over crowding.** A link crosses another route rather than run closer than a lane beside it, but a link hemmed in on every
  side still gets a route (`A_Link_Crosses_Another_Route_Rather_Than_Run_Closer_Than_A_Lane_Beside_It`,
  `A_Link_Hemmed_In_Closer_Than_A_Lane_On_Every_Side_Still_Gets_A_Route`).
- **No stopping short.** A line never ends within a lane of another line on the same line, before or after it. Routing refuses it when
  spacing is enforced.
  - `A_Line_Is_Not_Clear_When_Another_Route_Ends_Just_Before_It_On_The_Same_Line`
  - `A_Line_Is_Not_Clear_When_It_Stops_Short_Of_Another_Route_Closer_Than_A_Lane`
  - `A_Link_That_Stops_Short_Of_Another_Link_Closer_Than_A_Lane_Costs_More_Than_One_A_Lane_Away`
  - `A_Link_Never_Stops_Short_Of_Another_Link_Closer_Than_A_Lane`
- **Beside a data link.** A plain link prefers two lanes from a data link (`A_Link_Keeps_Two_Lanes_Clear_Of_A_Data_Link_Beside_It`,
  `A_Line_Too_Close_To_A_Data_Link_Costs_As_Much_As_One_Too_Close_To_Any_Link`).
- **Never through a box.** A line never passes through a box it does not connect, and goes round the boxes in its way
  (`Lines_Never_Pass_Through_A_Node_They_Do_Not_Connect`, `A_Link_Goes_Around_The_Nodes_In_Its_Way`).
- **Box clearance.** A line keeps 6 px from a free box and 8 px from a box in a container or panel. It may pass a box 9 px away
  (`A_Line_In_A_Container_Passes_Straight_Over_A_Node_Nine_Pixels_Below_It`).
- **Side clearance.** With the side rules on, a link keeps the end lead plus a step's rise from the left and right sides of a box it does
  not connect: 14 px, or 20 px in a tree with data. The lines that leave that side then run straight before they hop. The fallback
  attempts without enforced spacing keep only the box clearance.
  - `A_Line_Is_Only_Clear_Beside_A_Node_It_Does_Not_Connect_Outside_The_Side_Clearance`
  - `Links_Rarely_Pass_A_Node_They_Do_Not_Connect_Within_The_Side_Clearance`
- **Container clearance.** A line from outside a container or panel keeps 8 px from it, and so does a line once it has left one.
  - `A_Link_From_Outside_A_Container_Keeps_Clear_Of_It`, `A_Link_From_Outside_A_Panel_Keeps_Clear_Of_It`
  - `A_Link_Leaving_A_Container_Keeps_Eight_Pixels_Clear_Of_It_Once_Outside`
- **Inside or outside.** A line between two boxes of one container stays inside it. A line that leaves it runs outside. A link may go
  round the outside instead when that is much simpler, and then keeps clear of the edge. A box sitting in a container without belonging
  to it can still be reached.
  - `A_Line_Between_Two_Nodes_In_A_Container_Stays_Inside_It`
  - `A_Line_Inside_A_Container_Stays_Inside_It_And_A_Line_Leaving_It_Runs_Outside`
  - `A_Line_Inside_A_Panel_Stays_Inside_It_And_A_Line_Leaving_It_Runs_Outside`
  - `A_Link_Between_Nodes_In_A_Container_Goes_Round_Outside_It_When_That_Is_Much_Simpler`
  - `A_Link_That_Goes_Round_Outside_Its_Container_Keeps_Clear_Of_The_Edge`
  - `A_Link_Reaches_A_Node_That_Sits_In_A_Container_Without_Belonging_To_It`

### Hops

- A crossing gets a hop: an arc of radius 4 on the horizontal line, where the vertical line passes. One hop per crossing, unless
  two or more crossings in a row are a lane or less apart. The line then steps over them together. It rises like the first half of a
  hop, runs flat over the run and falls like the second half, level a radius before the first crossing and after the last
  (`Each_Crossing_Has_A_Hop_Of_Its_Own_Unless_It_Is_In_A_Run`). A step stops at a junction or the end of its line.
- A crossing whose hop would start within a radius of the end of a step joins the step
  (`A_Crossing_Whose_Hop_Would_Come_Within_A_Radius_Of_A_Step_Joins_The_Step`).
- Lines that share a route do not hop each other.
- A hop never marks a junction. Routing keeps crossings 8 px from line ends, junctions and bends
  (`Hops_Mark_Crossings_But_Never_A_Junction`).
- A line at the side of a box runs its end lead straight before any hop or step. With the side rules on, routing refuses a crossing
  closer to that end than the side clearance, so a step's rise starts no nearer than the end lead
  (`A_Hop_Never_Starts_Within_The_End_Lead_Of_A_Line_At_The_Side_Of_A_Node`).
- Hops on one line rarely come closer than a radius (`Hops_On_One_Line_Rarely_Come_Closer_Than_A_Radius`).
- A hop rises, so a line just above it gets in its way. Routing charges for a crossing whose hop would rise within a radius of a line
  above it, and for a line laid just above another line's hop. The charge applies in every attempt, fallbacks included, so of two
  lines leaving one row side by side, the one that hops takes the upper port where it can.
  - `A_Line_Whose_Hop_Would_Rise_Into_The_Line_Above_It_Costs_More_Than_One_Above_That_Line`
  - `A_Line_Just_Above_The_Hop_Of_Another_Line_Costs_More_Than_One_Clear_Of_It`

### Arrowheads

- A data link has an arrowhead where the data arrives. That is the target end when data flows from source to target, and the source end
  when it flows the other way.
- The arrowhead end has a straight lead of at least 12 px (arrow 7 + lead-in 5). Nothing else may cross the area in front of it, 12 px
  deep and 6 px either side.
  - `A_Data_Link_Has_A_Straight_Lead_Long_Enough_For_An_Arrowhead_Where_The_Data_Arrives`
  - `A_Line_Is_Not_Clear_In_Front_Of_The_Arrowhead_On_A_Data_Link`
  - `With_Data_A_Side_Child_Is_Entered_By_A_Branch_Long_Enough_For_An_Arrow_And_A_Lead_In`
- In a tree with data, every link keeps that lead and area at both ends, whether data flows along it yet or not. The Execution Trace
  is laid out once and kept while the playhead moves, and data reaches different links at different positions, so any end may carry
  an arrowhead later. The Execution Trace is therefore laid out as a tree with data but without the data flowing at the playhead,
  and the flow is added for drawing. The layout is the same at every position, so Reset All gives the same lines wherever the
  playhead is.
  - `In_A_Tree_With_Data_Both_Ends_Of_A_Link_Have_A_Lead_Long_Enough_For_An_Arrowhead_Before_Any_Data_Flows`
  - Tree lines keep their arrowhead area only where data is known to arrive, because an area at every end of every tree line takes
    the ports the links need. Measured over the recorded scenes laid out with data, that left up to three links per scene with no
    line at all.
  - A link with no route that keeps the lead at both ends is routed again with the plain lead, so it is never left without a line.
    Over the recorded scenes laid out with data, at most 8 of up to 332 line ends take that route. They are exits from the top or
    bottom of a box with another box 12 px away, which widening the gaps beside boxes does not reach.
- An arrowhead is drawn only where its line meets its box. Where the Output band cuts a line into a part in the band and a part in the
  tree, the cut end has no arrowhead (`A_Line_Into_The_Band_Has_Its_Arrowhead_At_Its_Box_And_None_Where_The_Band_Cuts_It`).
- A data connection is drawn in the data colour along its whole path, shared trunk included.

### Routing

Operator headers are obstacles, including a link's own container header. A link can attach to its collapsed operator from the side.
If the final container fit moves a header across a vertical link, the links are routed again against those final outlines.

Each link is searched for on a grid made from the obstacle edges, each offset by up to 5 lanes. The search tries, in order:

| Attempt | Search area | Crossing cost | Spacing |
|---|---|---|---|
| 1 | 120 px round both ends | 400 | Enforced |
| 2 | 120 px | 16 | Enforced |
| 3 | 240 px | 16 | Enforced |
| 4 | 240 px | 16 | Charged only |
| 5 | Whole scene | 16 | Charged only |

Each attempt counts only current search states against its expansion limit. A proposal does not reserve ports until the connection is
added. An occupied row entry can be reused when no free entry remains, but the path must still pass the obstacle search. If no path is
found for an ordinary link, its endpoints are reported in the diagnostic trace and no line or label is drawn for it.

The search keeps its states, queue and grid lists in a `GraphSearchBuffer`, which every router in a layout shares. A caller can pass
one to `GraphLayout.Build` to keep it between layouts. Each tree view model keeps one and replaces it when the tree closes. A layout
that finds the buffer in use by another layout searches with a buffer of its own.

1. **Straighten jogs** under 24 px by sliding a bend. Remove bends only if the moved segments are clear and the complete path, including
   shared runs, has no more crossings than before. Siblings may share the same track but otherwise need a lane between them when spacing is enforced.
2. **Reroute** groups of routes that share a target or a source row, those with most crossings first. A group's new routes are kept
   only if every route in it was rerouted, the result is better (fewer crossings, or as many at lower cost), and no crossing is near a
   junction. Links are routed one at a time and each sees only the lines already drawn, so the first in a group can take a route that
   leaves the rest no way in but across it, such as rows rising to the same rows of a box on the left, where the top one turns up
   beside the target and boxes in the rows below. Routing the group again in the same order makes the same choice. A group that still
   has crossings is routed again in reverse order, and that result is kept only when it has fewer crossings. As many at lower cost is
   not enough, because it moves lines the Order step would otherwise have put right
   (`Links_From_Each_Row_Of_A_Node_Up_To_The_Same_Row_Of_A_Node_On_The_Left_Nest_Under_A_Container_Above`).
3. **Order** routes between rows of the same two boxes into row order.
4. **Shift** inner stretches 6 px at a time, keeping arms of at least 12 px. Only a strictly better result is kept.
5. **Straighten** steps, keeping arms of at least 12 px, or an end lead at the ends of the route. Routes in one window move together.
6. **Uncross ends.** Two routes that end on the same edge of a box and cross each other swap their ends on that edge, so the one
   heading left takes the left end. The swap is kept only if the moved ends are clear and the result is better. A route that was
   already outside the inner area of its container may stay outside it, and a crossing near a junction that a route already had may
   stay.
7. **Extend leads** (data only). A short arrowhead lead is pushed out, if no new crossing comes of it.
8. **Assign lanes.** Use the same channels between boxes that were used to reserve space. Tracks start one lane beyond the low wall's
   clearance and repeat every 12 px. Place movable stretches next to earlier parallel stretches, preferring a common source or target
   value, then an endpoint node, then an enclosing container. When value IDs are absent, matching property rows stand in for them.
   A move must preserve clearance, not add crossings, and not increase the existing route cost. Labelled stretches and shared junctions stay put.

During path search, a previously routed link with a matching `From` or `To` value also supplies tracks one lane either side of each run.
Following such a track avoids a surcharge of half a unit per pixel of common run. An unrelated value does not supply these tracks.
Attraction alone never creates a junction or permits two distinct routes to overlap.

When several producers feed different rows on the same side of one node, the final pass tries routing those inputs as a group. The
producers turn onto adjacent horizontal lanes near their end, travel together, then fan out in destination-row order. The group is kept
only if every path is clear, the common run grows and crossings do not increase. The destination follows data flow, even for a link
stored in the opposite direction.

The lines into the output band are routed last. Each is routed to a turn on the output lane level with its source row, then up the
lane. A line that heads for the lane earlier, such as a fill that leaves the bottom of its box and runs left below the tree, joins the
lane there instead and goes straight up, if its new stretches are clear and the route is better (fewer crossings, or as many at lower
cost, bends included).

The links are routed and refined once without the side rules. If any link then passes a box it does not connect inside the side
clearance, or crosses a line at a box side inside it, the crowded gaps grow (see Growing crowded gaps) and the links are routed and
refined again with the side rules on. The side rules apply to the enforced attempts and the reroute: the boxes a link does not connect
take the side clearance as well as the box clearance, and a crossing inside the side clearance of a line end at a box side is refused.

### Costs

| Item | Cost |
|---|---|
| Each pixel of length | 1 |
| Each bend | 90 |
| Leaving or entering by the top or bottom, or turning at the end | 90 |
| Crossing | 16 (400 in the first attempt, the reroute and the refiner's measure) |
| Crossing within 8 px of a line end, junction or bend | 400 more |
| Crossing on a line with another line less than 8 px above it, or a line less than 8 px above a hop | 400 more |
| Overlapping another route, per pixel | 100 |
| Within a lane of another route, per pixel | 30 |
| Within two lanes of a link of the other type (data or plain), per pixel, data trees only | 20 |
| Stopping within a lane of another line | 400, refused when spacing is enforced |
| Crossing a line inside the side clearance of its end at a box side | Refused with the side rules on |
| Leaving a container | 180 |

A line costs nothing alongside a line into the same row when it has merged with it or is a lane away. Routes are compared on crossings
first, then on cost.

## Measuring a change

`GraphLayoutSceneTests` lays out every recorded scene in `Layout/Test Data` of `InternalsViewer.UI.Graph.Tests` both ways and checks
the totals. A scene is the graph model the app hands the engine, with each box already sized, so these tests build without the app.
Copy Layout writes the same format, and a pasted copy saved in `Layout/Test Data/Layouts` is laid out by `GraphCopiedLayoutTests`.

These must be zero in every scene:

- `Lines_Never_Pass_Through_A_Node_They_Do_Not_Connect`
- `Hops_Mark_Crossings_But_Never_A_Junction`
- `Each_Crossing_Has_A_Hop_Of_Its_Own_Unless_It_Is_In_A_Run`
- `A_Link_Never_Stops_Short_Of_Another_Link_Closer_Than_A_Lane`
- `A_Hop_Never_Starts_Within_The_End_Lead_Of_A_Line_At_The_Side_Of_A_Node`

These are budgets, summed over all the scenes:

| Test | Top Down | Left Right |
|---|---|---|
| `Crossings_Across_The_Recorded_Scenes_Stay_Within_Their_Budget` | 365 | 445 |
| `Steps_In_Links_Across_The_Recorded_Scenes_Stay_Within_Their_Budget` | 373 | 205 |
| `Different_Routes_Rarely_Run_Closer_Together_Than_A_Lane` | 1 | 0 |
| `Hops_On_One_Line_Rarely_Come_Closer_Than_A_Radius` | 2 | 3 |
| `Links_Rarely_Pass_A_Node_They_Do_Not_Connect_Within_The_Side_Clearance` | 2 | 3 |

To judge a change, run this class before and after and compare the totals. Lower a budget when a change improves on it. Never raise one
to make a change pass.

The recorded scenes carry no data flow, target rows, labels or dotted styles. Arrowhead leads, data link spacing, row to row bundling and
labels are only covered by the named tests above.

## Open points

Places where the code and the tests do not quite agree, found while writing this note:

- `A_Link_Keeps_Two_Lanes_Clear_Of_A_Data_Link_Beside_It` reads as a hard rule. The router only charges for it, and only in data trees.
- The container tests assert 5 to 7.5 px where the router keeps 8 px.
- `A_Node_Below_A_Container_Keeps_Eight_Pixels_From_It` measures to the turn. The node itself is 14 px below.
- Links to a box title rather than a property row still need a matching source to join an existing tree line into that title.
- The gaps are grown before the owned sets are ordered, and are not checked again after.
- Left Right stacks separate roots with the column gap.
