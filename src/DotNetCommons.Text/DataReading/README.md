# MarkDownDataReader

`MarkDownDataReader` loads human-editable Markdown data into CLR objects. Use it for small datasets where descriptions, shared defaults, and rows belong in the same file.

## Write a data file

Save this as `data.md`.

~~~~markdown
# General

```
RecordType = 0
```

# Accounts

These accounts are used for testing authentication.

```
@InheritsFrom = General
SecurityClassId = 0
LastLogin = @null
Created = @utcnow
```

| AccountId | Username | FirstName | LastName |
|-----------|----------|-----------|----------|
| 1         | admin    | John      | Smith    |
| 2         | jdoe     | Jane      | Doe      |

# Organizations

```
@InheritsFrom = General
Active = true
```

| OrganizationId | Name      |
|----------------|-----------|
| 1              | Contoso   |
| 2              | Northwind |
~~~~

- A heading names a section. Descriptive paragraphs between headings, fences, and tables are ignored.
- A backtick fence contains defaults, one `Name = value` assignment per line. Put the fence under the same heading as the table. Use
  fenced assignments in place of the old `:default` headings.
- A table has a header, a dash separator, and one record per row. Column names must be unique within the table, ignoring case. Cells 
  are trimmed. Keep each row on one line and reserve `|` for separating cells.
- A section can name one parent with `@InheritsFrom = ParentName`. Parents can appear anywhere in the document and can inherit from 
  other sections. Inheritance copies defaults. In the example, `General` defines defaults and produces zero rows.

For each property, the reader uses a nonblank row cell first, then a local default, then the nearest inherited default. Blank cells 
and omitted trailing cells fall back to defaults. When no value is supplied, the property keeps its initializer or CLR default.

## Read the rows

~~~csharp
using DotNetCommons.Text.DataReading;

var reader = new MarkDownDataReader();
reader.Load("data.md");

var accounts = reader.Fetch<Account>("Accounts");
var organizations = reader.Fetch<Organization>("Organizations");

public class Account
{
    public int AccountId { get; set; }
    public string? Username { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public int RecordType { get; set; }
    public int SecurityClassId { get; set; }
    public DateTime? LastLogin { get; set; }
    public DateTime Created { get; set; }
}

public class Organization
{
    public int OrganizationId { get; set; }
    public string? Name { get; set; }
    public int RecordType { get; set; }
    public bool Active { get; set; }
}
~~~

The example returns two accounts and two organizations. Both inherit `RecordType = 0`. Accounts have a null `LastLogin` and a 
UTC `Created` value.

- `Fetch<T>()` uses the CLR type name as the section name. Use `Fetch<T>("Accounts")` when the heading differs from the type name. 
  Missing sections return an empty list.
- `T` must be a class with a public parameterless constructor. Section and property names match case-insensitively. Values use invariant 
  culture when converted, and keys without a matching writable property are ignored. Check header spelling if a property keeps its default unexpectedly.
- `Load(Stream)` reads from the current stream position and leaves the stream open. A successful load replaces the previous document. Invalid
  input such as an unterminated fence, an unknown parent, or an inheritance cycle produces an `InvalidDataException` with the source line. 
  Property conversion errors are reported during `Fetch`.

## Special values

These values can appear in a cell or a default assignment. They match case-insensitively.

| Value | Meaning |
| --- | --- |
| `@null` | Explicit null for a reference type or nullable value type. It overrides any default. |
| `@empty` | Explicit empty string. |
| `@today` | The local date. |
| `@now` | The current local time. |
| `@utcnow` | The current UTC time. |
| `@uuid` | A new GUID for each effective assignment. |

Time macros use one clock reading per `Fetch`. Pass a `TimeProvider` to `new MarkDownDataReader(timeProvider)` to control time in tests.
