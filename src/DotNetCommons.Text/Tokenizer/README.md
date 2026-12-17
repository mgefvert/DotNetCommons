# StringTokenizer

`StringTokenizer<T>` turns source text into tokens identified by your enum. Use it to recognize lexical pieces such as 
identifiers, symbols, and quoted values. The caller interprets the token sequence according to its own grammar.

## Configure and scan

~~~csharp
using DotNetCommons.Text.Tokenizer;

var tokenizer = StringTokenizer<Kind>.Configure()
    .SkipWhitespace()
    .Identifier(Kind.Identifier,
        start: c => char.IsLetter(c) || c == '_',
        continuation: c => char.IsLetterOrDigit(c) || c == '_')
    .Keyword(Kind.Include, "include")
    .Literal(Kind.Equals, "=")
    .Literal(Kind.Arrow, "=>")
    .Quoted(Kind.String, '"', escape: '\\')
    .TokenizedSection(Kind.Group, "[", "]")
    .SkipLineComment("//")
    .Build();

var tokens = tokenizer.Tokenize("""include "a\"b.conf" => includedFile // optional""");
var group = tokenizer.Tokenize("[include]")[0];
var child = group.Section[0]; // Kind.Include

enum Kind { Identifier, Include, Equals, Arrow, String, Group }
~~~

The first scan returns four tokens.

| ID | `Text` | `InsideText` |
| --- | --- | --- |
| `Include` | `include` | `include` |
| `String` | `"a\"b.conf"` | `a"b.conf` |
| `Arrow` | `=>` | `=>` |
| `Identifier` | `includedFile` | `includedFile` |

## How rules interact

- `Literal` uses ordinal matching. The longest matching literal wins and can interrupt a character run. For 
  example, `=>` wins over `=` regardless of their registration order.
- `Identifier` takes separate predicates for the first and subsequent characters. One identifier rule can be 
  configured. `Keyword` classifies a complete identifier, using case-sensitive ordinal comparison. This keeps `includedFile` together.
- `Characters` captures a run using the same predicate at every position. When multiple character rules can start 
  at the same position, the first registered rule wins. `SkipWhitespace` registers a discarded whitespace rule.
- `Quoted` captures raw content between matching characters. Its optional escape character can escape the 
  delimiter or itself. Other sequences, such as `\n`, stay literal. `RawSection` captures text between string 
  delimiters. `TokenizedSection` uses the same tokenizer rules for the contents and stores the child tokens 
  in `Section`. The closing delimiter is required for all three.
- `SkipLineComment` discards the comment through the next line ending or the end of input. Discarded input still 
  advances token locations.

## Read the tokens

`Id` is the enum value. `Text` preserves the source spelling, including delimiters and escapes. `InsideText` gives the body for a 
section or the value after decoding escapes for a quoted token. A tokenized section also keeps the original inner source 
in `InsideText`, with decoded values available on its child tokens.

`Line` and `Column` are one-based. Columns count UTF-16 code units, and CRLF counts as a single line break. An unexpected 
character or an unclosed section throws `StringTokenizerException`. Scanner errors include the source, a zero-based `Position`, 
and the line and column.

`TokenList<T>` is mutable. `Peek()` inspects the first token, while `Consume(required, allowed)` removes it, even if 
validation fails. `ConsumeAll` and `ConsumeUntil` remove tokens as you enumerate them. `ConsumeUntil` leaves the stop token in the list.

Build once and reuse the tokenizer. Built tokenizers can scan concurrently when any state captured by caller-supplied 
predicates is also safe to share.

## Constructor-based definitions

The `new StringTokenizer<T>(params Definition<T>[] definitions)` constructor supports existing grammars built with 
`Characters<T>`, `Strings<T>`, `Section<T>`, `EndOfLine<T>`, and `Escape<T>`. With these definitions, an active 
character run normally continues while its rule matches. Use `Characters<T>.Except("=;")` to let the excluded 
punctuation start literal tokens. Explicit `EndOfLine<T>` definitions can also interrupt a run.

The constructor indexes literal openers when the tokenizer is created. It reads legacy character rules and section 
closers from the supplied definitions during a scan, so keep those definitions stable while reusing the tokenizer.
