# Copilot Instructions

## General
- Target `.NET 11` and use the language version configured by the project.
- Always use braces for control blocks (`if`, `for`, `foreach`, `while`, `switch` cases with blocks).
- Keep lines at 140 characters or less.
- Prefer properties over fields.
- Prefer private properties over private fields.
- Prefer primary constructors for classes/records when they improve clarity.
- Break long parameter lists onto multiple lines using consistent indentation.
- When implementing changes, do not add explanatory comments in code.

## Naming
- Do not use abbreviations; keep names concise and clear.
- Use short lambda parameter names based on the source type (`f`, `fr`, etc.).
- Use `i` or `index` for loop indexes.
- Type names are singular. A type that holds a collection, a name table or static helpers takes a role suffix
  (`Map`, `Store`, `Lookup`, `Resolver`, `Reader`, `Builder`, `Index`, `Table`, `Cache`, `List`, `Helper`, etc.).
- A plural member name means a collection. A number that counts things is `XCount` and a bitmask is `XMask`.
- A lookup method is `GetX`, never `XOf` (`GetHoBtId`, not `HoBtIdOf`). BCL-shaped names such as `IndexOf` stay.
- Never use `Kind` in a name. Use `Type`, `Mode`, etc. (`FunctionType`, not `FunctionKind`).
- Never use `Type` on its own as a name. Always prefix it (`LayoutType`, `FieldType`, `GetFunctionType`), so it never
  clashes with the `Type` class or `object.GetType`.
- An item the user picks is `Selected`, never `Chosen`.
- Visibility is `Visible`, never `Shown`, and a boolean takes an `Is` prefix (`IsStackVisible`,
  `SetStackVisible(bool isVisible)`).

## Comments and Documentation
- Do not add inline comments inside methods unless explicitly requested.
- Use XML comments for classes/records and public methods.
- Do not add XML parameter descriptions unless requested.

## Structure
Order members as (SA1201):
1. Fields - constants, then `static readonly`, then instance
2. Constructors
3. Events
4. Properties (use private properties in place of private fields)
5. Methods
6. Nested types

Two exceptions to the field-first rule:
- A `DependencyProperty` field is followed immediately by its CLR property, the two kept as a pair. For an
  attached property the pair is the field and its `Get`/`Set` accessors.
- `[ObservableProperty]` fields are grouped together.

A `DependencyProperty` changed-callback goes at the bottom of the class rather than beside the property it
serves.

Static members are not a separate group. A static member belongs to the group its accessibility puts it in,
alongside the instance members of the same visibility - a `private static` helper sits with the other private
methods, not above the constructor. SA1204 is disabled for this reason.

Where a group mixes accessibility, order it most accessible first (`public`, `internal`, `private`).

## Files
- Enums (flags included) go in an `Enums` subfolder of their feature folder, in the matching `.Enums` namespace. A
  private enum nested in a class stays where it is.
- Enum display text is a `[Description("Display Name")]` on each member, read with `GetDescription()` from
  `InternalsViewer.Internals.Extensions`. Do not write classes, dictionaries or `switch` expressions whose only job is
  to name enum values.
- Run export serialisation (`Write(BinaryWriter)` and `Read(BinaryReader)`) goes in its own partial file,
  `<Type>.ImportExport.cs`. The main file keeps only the model.

## Types and Performance
- Performance and memory efficiency are critical.
- Avoid boxing/unboxing.
- Avoid `object` where practical; prefer specific and generic types to preserve compile-time type information.
- Use `List<T>` or arrays, not `IReadOnlyList<T>`, for internal arguments, properties and return types. An interface
  indexer is not inlined, and `foreach` over the interface boxes the enumerator.

## Additional
- Do not add README/Markdown files unless explicitly requested.