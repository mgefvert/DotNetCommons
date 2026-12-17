# DotNetCommons.Text

Text parsing, matching, and data formats for .NET 10.

~~~sh
dotnet add package DotNetCommons.Text
~~~

| Guide | When to use it |
| --- | --- |
| [MarkDownDataReader](DataReading/README.md) | Load hand-maintained Markdown tables into CLR objects, with shared defaults and explicit nulls. |
| [ShuntingYardEvaluator](ShuntingYard/README.md) | Evaluate expressions with arithmetic, comparisons, logical operators, constants, and functions. |
| [StringTokenizer](Tokenizer/README.md) | Tokenize a small language or text format using caller-defined rules. |

## CSV

[`CsvConverter<T>`](Csv/CsvConverter.cs) maps columns to properties marked with `[CsvField("Header")]`. For direct calls, 
use `ParseHeader(header)` before `Parse(record)`. For streams, `Read(reader)` reads the header and yields records 
asynchronously, including fields with quoted line breaks. `Write(writer, items)` writes the header and records.

The default delimiter is a comma, the quote character is `"`, and the default culture is invariant. Set `Culture` 
consistently when reading and writing localized values. Empty fields and missing trailing fields leave the corresponding 
properties at their initial values.

## Fixed-width records

[`FixedWidthConverter`](FixedWidth/FixedWidthConverter.cs) uses attributes such as `[FixedString(1, 20)]` and 
`[FixedNumber(21, 5)]`. The first argument is a one-based character position. Widths count UTF-16 code units, so 
encoded byte lengths can differ. Short input records are right-padded with spaces, and a formatted value that exceeds 
its field width throws.

For built-in zero-padded numeric fields, the converter writes a missing nullable number as spaces and reads an 
all-zero field as numeric zero. Older records that encoded both values with zeros carry no distinction between them.

## Configuration strings and matching

- [`ConfigStringParser`](Parsers/ConfigStringParser.cs) reads `key=value; key=value` into a dictionary of strings. 
  Double quotes keep separators and equals signs inside a value. Enable `allowSpacesInKeywords` for keys such as 
  `Data Source` and `allowSingleKeywords` to read a standalone key as the string `"true"`.
- [`AhoCorasickTrie`](AhoCorasick.cs) searches for many terms in one pass. Call `Add` to register terms, then 
  `Build` before enumerating `Find`. Rebuild after adding new branches.
- [`NaturalSortComparer`](NaturalSortComparer.cs) sorts embedded digit runs by numeric value, so `file2` sorts 
  before `file10`. [`Wildcards`](Wildcards.cs) matches whole strings using `*` for zero or more characters and `?` 
  for one character.
