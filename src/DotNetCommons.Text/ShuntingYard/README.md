# ShuntingYardEvaluator

`ShuntingYardEvaluator` evaluates expressions over `double` values. Use `Default` for the built-ins or create an instance to register 
your own constants and functions.

~~~csharp
using DotNetCommons.Text.ShuntingYard;

var evaluator = new ShuntingYardEvaluator();
evaluator.AddConstant("taxRate", 0.2);
evaluator.AddFunction(new FunctionDefinition("clamp", 3,
    args => Math.Clamp(args[0], args[1], args[2])));

var total = evaluator.Evaluate("clamp(120 * (1 + taxRate), 0, 200)"); // 144
var power = ShuntingYardEvaluator.Default.Evaluate("2 ^ 3 ^ 2");    // 512

var infix = evaluator.Tokenize("max(1, -2)");
var postfix = evaluator.ToPostfix(infix);
var result = evaluator.Evaluate(postfix);                           // 1
~~~

Use the three-stage API to inspect tokens or to prepare an expression for repeated evaluation. Constants and function definitions are 
resolved during tokenization. Tokenize again after changing a definition if subsequent evaluations should use it. Function callbacks 
run during evaluation and receive arguments in written order.

## Expression syntax

- Use a period for decimals, commas between arguments, and parentheses for grouping or function calls. Write numbers in decimal 
  notation, such as `12` or `0.25`. Write multiplication explicitly, as in `2 * pi`.
- Constant and function names are case-insensitive. Functions take a fixed number of arguments, and zero-argument functions still 
  use parentheses.
- Unary `+` and `-` apply to a number or a named constant in operand position, including after a comma. A signed number forms a single 
  operand, so `-2 ^ 2` evaluates to `4`. To negate a grouped expression, write `-1 * (2 ^ 2)`.

### Operators from highest to lowest precedence

1. Prefix logical `!`.
2. Exponentiation `^`, which groups from right to left.
3. Multiplication `*` and division `/`.
4. Addition `+` and subtraction `-`.
5. Ordering `<`, `<=`, `>`, and `>=`.
6. Equality `==` and inequality `!=` or `<>`.
7. Logical AND `&&`.
8. Logical OR `||`.

Binary operators at the same level group from left to right, except exponentiation. Comparisons and logical operators return `1` or `0`. 
A number is true when its absolute value exceeds `1e-10`. Equality uses an absolute difference below `1e-10`. Logical operators evaluate 
both operands, including any function calls.

## Built-ins

The constants are `pi` and `e`. Trigonometric functions use radians.

| Group | Functions |
| --- | --- |
| Roots, exponents, and logs | `sqrt(x)`, `exp(x)`, `log(x)` (base 10), `ln(x)` |
| Rounding and absolute value | `abs(x)`, `ceil(x)`, `floor(x)`, `trunc(x)` |
| Trigonometric | `sin(x)`, `cos(x)`, `tan(x)`, `asin(x)`, `acos(x)`, `atan(x)` |
| Hyperbolic | `sinh(x)`, `cosh(x)`, `tanh(x)`, `asinh(x)`, `acosh(x)`, `atanh(x)` |
| Other | `min(a, b)`, `max(a, b)`, `rnd()` (a random number in `[0, 1)`) |

Unknown identifiers, unexpected tokens, and wrong argument counts produce `InvalidOperationException`. Unrecognized input characters 
can produce `StringTokenizerException`. Floating-point arithmetic can return `NaN` or infinity.
