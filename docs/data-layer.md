# Data layer

The data layer reads the trimmed datapack in `data/` into the records the game half uses. M4 builds it in two steps (PLAN.md, *Work breakdown*):
M4a is the XML dialect, M4b the registries. This page covers the first part of M4a, which is in code. The rest of M4a is listed at the end.

## Reading an XML file

`L2.Commons.Xml.DatapackXml.Load(path)` is the port of the parse step of the reference's `IXmlReader.parseFile`. A file whose root element names an
XSD in its `xsi:noNamespaceSchemaLocation` is checked against that schema. The name is resolved next to the file, so the `../../xsd/items.xsd`
that the item files name resolves from `data/stats/items/`. A file that names no schema is loaded unchecked, as in the reference.

- Each schema is compiled once per process and shared by every file that names it.
- The reference logs a validation error and goes on with the file. The port refuses the file with `InvalidDataException`, which lists up to ten
  errors with their line and column. A default would hide a broken datapack, and the datapack's schemas are the authority for its values.
- A file that is not well-formed XML raises `XmlException`, as the loaders always did.

Every loader of the datapack reads its files through `DatapackXml.Load`: the item files, the player templates and their level-up rows, the
experience table, the base stat bonus, the initial equipment, and the login half's `servername.xml`.

## Reading attributes

`L2.Commons.Xml.XmlElementExtensions` provides `StringAttribute`, `IntAttribute`, `LongAttribute`, `DoubleAttribute`, `BoolAttribute` and
`EnumAttribute<T>`. Each one comes in two forms: the required form throws when the attribute is absent, and the form with a default returns the
default when it is absent.

A present attribute that does not read as its type always throws, including when a default is given. The differences from the reference's
`parse*` helpers are these:

- An enum name must match a member exactly. The reference returns the default for an unknown name and logs a warning.
- A boolean is `true`, `false`, `1` or `0`, which is what the datapack writes and what its schemas type it as. The reference's `Boolean.valueOf` reads
  any text other than `true` as false.
- An error names the file, the line and the element, for example
  `data/stats/items/00100-00199.xml, line 12, element <item>: the attribute id has the value 'abc', which is not an integer.`

## What the trimmed datapack contains

These counts are occurrences in `data/stats`, taken with `grep` when this page was written. They size the next parts of M4a and M4b.

- 731 files name a schema. All 731 validate; the test `DatapackSchemaTests` checks them on every run.
- 162 distinct effect names (`<effect name="...">`) in 93 skill files. The reference has 165 effect handlers (PLAN.md, M6d), so the data uses
  nearly all of them.
- 119 distinct `stat="..."` values on the func elements: 2,312 `<add>`, 3,901 `<mul>` and 398 `<sub>` occurrences. The reference's `Stat` enum has
  127 members, and it is built in M5.

`servername.xsd` is the one schema that is not in `data/xsd/`. The reference keeps it in `dist/login/data` beside `servername.xml`, so the port
copies it there too (see [datapack-trim.md](datapack-trim.md)).

## Still to do in M4a

1. `DocumentBase`: the func and condition trees, the port of `ref:java/.../util/DocumentBase.java` (1,807 lines). The names it reads are the 162
   effects and the 119 stats above; a name the port does not handle yet is a stub that fails when used, as M4b describes. Until M5 the `Stat` enum
   does not exist, so the parser keeps the XML's stat name and resolves it when the enum lands.
2. `DocumentSkill` (1,918 lines), built on the func and condition parser.
3. `DocumentItem`, built on the same parser. It replaces the minimal reader of `ItemTemplates`, which reads only the id, name, type and body part.

The registries of M4b and the exit criterion of M4 (the counts, the roster ids, and every effect and condition name resolving) come after these.
