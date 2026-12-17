using DotNetCommons.Text.ShuntingYard;
using FluentAssertions;

namespace DotNetCommonTests.Text.ShuntingYard;

[TestClass]
public class ShuntingYardEvaluatorTests
{
    private ShuntingYardEvaluator _eval = null!;
    private const double RandomNumber = 0.4;

    [TestInitialize]
    public void SetUp()
    {
        _eval = new ShuntingYardEvaluator();
        _eval.AddFunction(new FunctionDefinition("rnd", 0, _ => RandomNumber)); // Define rnd() to be a testable number
    }

    [TestMethod]
    public void Test_SimpleAddition()
    {
        _eval.Evaluate("1 + 2").Should().Be(3.0);
    }

    [TestMethod]
    public void Test_OperatorPrecedence()
    {
        _eval.Evaluate("2 + 3 * 4").Should().Be(14.0);
    }

    [TestMethod]
    public void Test_ParenthesesOverridePrecedence()
    {
        _eval.Evaluate("(2 + 3) * 4").Should().Be(20.0);
    }

    [TestMethod]
    public void Test_NegativeNumberAtStart()
    {
        _eval.Evaluate("-4 + 6").Should().Be(2.0);
    }

    [TestMethod]
    public void Test_NegativeNumberAfterOperator()
    {
        _eval.Evaluate("3 * -2").Should().Be(-6.0);
    }

    [TestMethod]
    public void Test_Division()
    {
        _eval.Evaluate("8 / 2").Should().Be(4.0);
    }

    [TestMethod]
    public void Test_Exponentiation()
    {
        _eval.Evaluate("2 ^ 3").Should().Be(8.0);
        _eval.Evaluate("2 ^ 3 ^ 2").Should().Be(512.0);  // 2 ^ (3 ^ 2)
        _eval.Evaluate("(2 ^ 3) ^ 2").Should().Be(64.0); // (2 ^ 3) ^ 2 = 8 ^ 2
    }

    [TestMethod]
    public void Test_ComplexExpression()
    {
        _eval.Evaluate("3 + 4 * 2 / (1 - 5)").Should().Be(1.0);
    }

    [TestMethod]
    public void Test_UnaryPlusIsIgnored()
    {
        _eval.Evaluate("+5").Should().Be(5.0);
        _eval.Evaluate("+3 + +2").Should().Be(5.0);
    }

    [TestMethod]
    public void Test_InvalidNumberThrows()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => { _eval.Evaluate("12.3.4 + 5"); });
    }

    [TestMethod]
    public void NestedCalls_WithZeroArgumentsAndSignedArguments()
    {
        _eval.AddFunction(new FunctionDefinition("ZERO", 0, _ => 0));
        _eval.AddConstant("VALUE", 7);

        _eval.Evaluate("min(value, -2)").Should().Be(-2.0);
        _eval.Evaluate("max(1, zero())").Should().Be(1.0);
        _eval.Evaluate("max(zero(), +2)").Should().Be(2.0);
    }

    [TestMethod]
    [DataRow("1 2 +")]
    [DataRow("max((1, 2), 3)")]
    [DataRow("max(,1)")]
    [DataRow("max(1,)")]
    [DataRow("rnd(1)")]
    [DataRow("1 + ()")]
    public void ToPostfix_RejectsMisplacedOperandsAndArgumentSeparators(string expression)
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => _eval.ToPostfix(_eval.Tokenize(expression)));
    }

    [TestMethod]
    public void Test_MismatchedParenthesesThrows()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => { _eval.Evaluate("(2 + 3"); });

        Assert.ThrowsExactly<InvalidOperationException>(() => { _eval.Evaluate("2 + 3)"); });
    }

    [TestMethod]
    public void Test_NotEnoughOperandsThrows()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => { _eval.Evaluate("1 +"); });
    }

    [TestMethod]
    public void Test_EmptyExpressionThrows()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => { _eval.Evaluate(""); });
    }

    [TestMethod]
    public void Test_Constants()
    {
        _eval.Evaluate("pi").Should().Be(Math.PI);
        _eval.Evaluate("e").Should().Be(Math.E);
    }

    [TestMethod]
    public void Test_ConstantsInExpressions()
    {
        _eval.Evaluate("2 * pi").Should().Be(2 * Math.PI);
        _eval.Evaluate("e ^ 2").Should().Be(Math.Pow(Math.E, 2));
        _eval.Evaluate("pi + e").Should().Be(Math.PI + Math.E);
    }

    [TestMethod]
    public void Test_ConstantsCaseInsensitive()
    {
        _eval.Evaluate("PI").Should().Be(Math.PI);
        _eval.Evaluate("E").Should().Be(Math.E);
        _eval.Evaluate("Pi").Should().Be(Math.PI);
    }

    [TestMethod]
    public void Test_UnknownConstantThrows()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => { _eval.Evaluate("unknown + 5"); });
    }

    [TestMethod]
    public void Test_Functions()
    {
        _eval.Evaluate("sqrt(4)").Should().Be(2.0);
        _eval.Evaluate("abs(-5)").Should().Be(5.0);
        _eval.Evaluate("sin(0)").Should().Be(0.0);
        _eval.Evaluate("cos(0)").Should().Be(1.0);
        _eval.Evaluate("tan(0)").Should().Be(0.0);
        _eval.Evaluate("log(100)").Should().Be(2.0);
        _eval.Evaluate("ln(e)").Should().Be(1.0);
    }

    [TestMethod]
    public void Test_FunctionsInExpressions()
    {
        _eval.Evaluate("2 * sqrt(9)").Should().Be(6.0);
        _eval.Evaluate("sqrt(9) + abs(-3)").Should().Be(6.0);
        _eval.Evaluate("sin(pi/2)").Should().BeApproximately(1.0, 0.0000001);
        _eval.Evaluate("3 + sqrt(4 * 9)").Should().Be(9.0);
    }

    [TestMethod]
    public void Test_FunctionsCaseInsensitive()
    {
        _eval.Evaluate("SQRT(4)").Should().Be(2.0);
        _eval.Evaluate("Sqrt(4)").Should().Be(2.0);
        _eval.Evaluate("ABS(-3)").Should().Be(3.0);
    }

    [TestMethod]
    public void Test_NestedFunctions()
    {
        _eval.Evaluate("sqrt(abs(-16))").Should().Be(4.0);
        _eval.Evaluate("abs(sin(pi))").Should().BeApproximately(0.0, 0.0000001);
    }

    [TestMethod]
    public void Test_FunctionWithMissingArgumentThrows()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => { _eval.Evaluate("sqrt()"); });
    }

    [TestMethod]
    public void Test_UnknownFunctionThrows()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => { _eval.Evaluate("unknown(5)"); });
    }

    [TestMethod]
    public void Test_CustomConstants()
    {
        // Create a new evaluator instance (not the default one)
        var evaluator = new ShuntingYardEvaluator();

        // Add custom constants
        evaluator.AddConstant("golden", 1.618033988749895);
        evaluator.AddConstant("tau", Math.PI * 2);

        // Test the custom constants
        evaluator.Evaluate("golden").Should().Be(1.618033988749895);
        evaluator.Evaluate("tau").Should().Be(Math.PI * 2);
        evaluator.Evaluate("tau / 2").Should().Be(Math.PI);

        // Custom constants should be case-insensitive
        evaluator.Evaluate("GOLDEN").Should().Be(1.618033988749895);
        evaluator.Evaluate("Tau").Should().Be(Math.PI * 2);

        // Default constants should still work
        evaluator.Evaluate("pi").Should().Be(Math.PI);
        evaluator.Evaluate("e").Should().Be(Math.E);
    }

    [TestMethod]
    public void Test_CustomConstantsOverrideDefaults()
    {
        var evaluator = new ShuntingYardEvaluator();

        // Override built-in constant
        evaluator.AddConstant("pi", 3.0); // Not the real value

        evaluator.Evaluate("pi").Should().Be(3.0);
        evaluator.Evaluate("PI").Should().Be(3.0);
    }

    [TestMethod]
    public void Test_CannotModifyDefaultEvaluatorConstants()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => { ShuntingYardEvaluator.Default.AddConstant("tau", Math.PI * 2); });
    }

    [TestMethod]
    public void Test_CustomFunctions()
    {
        var evaluator = new ShuntingYardEvaluator();

        // Add custom functions
        evaluator.AddFunction(new FunctionDefinition("square", 1, x => x[0] * x[0]));
        evaluator.AddFunction(new FunctionDefinition("cube", 1, x => x[0] * x[0] * x[0]));
        evaluator.AddFunction(new FunctionDefinition("double", 1, x => x[0] * 2));
        evaluator.AddFunction(new FunctionDefinition("half", 1, x => x[0] / 2));

        // Test the custom functions
        evaluator.Evaluate("square(4)").Should().Be(16.0);
        evaluator.Evaluate("cube(3)").Should().Be(27.0);
        evaluator.Evaluate("double(5)").Should().Be(10.0);
        evaluator.Evaluate("half(8)").Should().Be(4.0);

        // Custom functions should be case-insensitive
        evaluator.Evaluate("SQUARE(4)").Should().Be(16.0);
        evaluator.Evaluate("Cube(3)").Should().Be(27.0);

        // Default functions should still work
        evaluator.Evaluate("sqrt(16)").Should().Be(4.0);
        evaluator.Evaluate("sin(0)").Should().Be(0.0);
    }

    [TestMethod]
    public void Test_CustomFunctionsInExpressions()
    {
        var evaluator = new ShuntingYardEvaluator();

        evaluator.AddFunction(new FunctionDefinition("square", 1, x => x[0] * x[0]));
        evaluator.AddFunction(new FunctionDefinition("increment", 1, x => x[0] + 1));

        evaluator.Evaluate("square(3) + 2").Should().Be(11.0);
        evaluator.Evaluate("square(sqrt(16))").Should().Be(16.0);
        evaluator.Evaluate("increment(square(3))").Should().Be(10.0);
        evaluator.Evaluate("square(increment(3))").Should().Be(16.0);
    }

    [TestMethod]
    public void Test_CustomFunctionsOverrideDefaults()
    {
        var evaluator = new ShuntingYardEvaluator();

        // Override the built-in function
        evaluator.AddFunction(new FunctionDefinition("sqrt", 1, x => x[0])); // Identity function instead of square root

        evaluator.Evaluate("sqrt(16)").Should().Be(16.0); // Not 4.0
        evaluator.Evaluate("SQRT(16)").Should().Be(16.0);
    }

    [TestMethod]
    public void Test_CannotModifyDefaultEvaluatorFunctions()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() =>
        {
            ShuntingYardEvaluator.Default.AddFunction(new FunctionDefinition("square", 1, x => x[0] * x[0]));
        });
    }

    [TestMethod]
    public void Test_CustomConstantsAndFunctionsTogether()
    {
        var evaluator = new ShuntingYardEvaluator();

        evaluator.AddConstant("c", 299792458); // Speed of light in m/s
        evaluator.AddFunction(new FunctionDefinition("square", 1, x => x[0] * x[0]));

        // E = mc²
        evaluator.Evaluate("10 * square(c)").Should().Be(10 * 299792458.0 * 299792458.0);
    }

    [TestMethod]
    public void Test_ZeroArityFunctions()
    {
        // Test built-in zero-arity functions
        // Note: We can't precisely test rnd() since it returns a random value,
        // but we can check that it returns a value in the expected range
        for (var i = 0; i < 100; i++)
        {
            var result = ShuntingYardEvaluator.Default.Evaluate("rnd()");
            result.Should().BeGreaterThanOrEqualTo(0.0);
            result.Should().BeLessThan(1.0);
        }
    }

    [TestMethod]
    public void Test_ZeroArityFunctionsInExpressions()
    {
        // Test using zero-arity functions in expressions
        _eval.Evaluate("2 * rnd()").Should().Be(2 * RandomNumber);

        // Test zero-arity functions with regular functions
        _eval.Evaluate("sin(rnd())").Should().BeApproximately(Math.Sin(RandomNumber), 0.0000001);
    }

    [TestMethod]
    public void Test_CustomZeroArityFunctions()
    {
        var evaluator = new ShuntingYardEvaluator();

        // Add custom zero-arity functions
        evaluator.AddFunction(new FunctionDefinition("random10", 0, _ => 10.0));
        evaluator.AddFunction(new FunctionDefinition("answer", 0, _ => 42.0));
        evaluator.AddFunction(new FunctionDefinition("zero", 0, _ => 0.0));

        // Test custom zero-arity functions
        evaluator.Evaluate("random10()").Should().Be(10.0);
        evaluator.Evaluate("answer()").Should().Be(42.0);
        evaluator.Evaluate("zero()").Should().Be(0.0);

        // Test in expressions
        evaluator.Evaluate("2 * answer()").Should().Be(84.0);
        evaluator.Evaluate("random10() + 5").Should().Be(15.0);
        evaluator.Evaluate("sqrt(random10())").Should().BeApproximately(Math.Sqrt(10.0), 0.0000001);
    }

    [TestMethod]
    public void Test_TwoArityFunctions()
    {
        _eval.Evaluate("min(3, 5)").Should().Be(3.0);
        _eval.Evaluate("max(3, 5)").Should().Be(5.0);
        _eval.Evaluate("min(-2, 2)").Should().Be(-2.0);
        _eval.Evaluate("max(-2, 2)").Should().Be(2.0);
    }

    [TestMethod]
    public void Test_TwoArityFunctionsInExpressions()
    {
        _eval.Evaluate("2 * min(3, 5)").Should().Be(6.0);
        _eval.Evaluate("max(2 * 3, 5)").Should().Be(6.0);
        _eval.Evaluate("min(sqrt(16), abs(-5))").Should().Be(4.0);
        _eval.Evaluate("max(pi, e)").Should().Be(Math.PI);
    }

    [TestMethod]
    public void Test_TwoArityFunctionsCaseInsensitive()
    {
        _eval.Evaluate("MIN(3, 5)").Should().Be(3.0);
        _eval.Evaluate("Max(3, 5)").Should().Be(5.0);
    }

    [TestMethod]
    public void Test_ZeroArityFunctionsCaseInsensitive()
    {
        // Zero-arity functions should be case insensitive
        _eval.Evaluate("RND()").Should().Be(RandomNumber);
    }

    [TestMethod]
    public void Test_CannotModifyDefaultEvaluatorZeroArityFunctions()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() =>
        {
            ShuntingYardEvaluator.Default.AddFunction(new FunctionDefinition("answer", 0, _ => 42.0));
        });
    }

    [TestMethod]
    public void Test_FunctionMustBeFollowedByLeftParen()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => { _eval.Evaluate("sin 30"); });

        Assert.ThrowsExactly<InvalidOperationException>(() => { _eval.Evaluate("rnd + 5"); });
    }

    [TestMethod]
    public void Test_BooleanAnd()
    {
        _eval.Evaluate("1 && 1").Should().Be(1.0);
        _eval.Evaluate("1 && 0").Should().Be(0.0);
        _eval.Evaluate("0 && 1").Should().Be(0.0);
        _eval.Evaluate("0 && 0").Should().Be(0.0);
    }

    [TestMethod]
    public void Test_BooleanOr()
    {
        _eval.Evaluate("1 || 1").Should().Be(1.0);
        _eval.Evaluate("1 || 0").Should().Be(1.0);
        _eval.Evaluate("0 || 1").Should().Be(1.0);
        _eval.Evaluate("0 || 0").Should().Be(0.0);
    }

    [TestMethod]
    public void Test_BooleanOperatorPrecedence()
    {
        _eval.Evaluate("1 && 0 || 1").Should().Be(1.0);
        _eval.Evaluate("1 || 0 && 1").Should().Be(1.0);
        _eval.Evaluate("0 && 1 || 0").Should().Be(0.0);
    }

    [TestMethod]
    public void Test_BooleanWithComparisons()
    {
        _eval.Evaluate("(2 > 1) && (3 < 4)").Should().Be(1.0);
        _eval.Evaluate("(2 < 1) || (3 > 2)").Should().Be(1.0);
        _eval.Evaluate("(2 > 3) && (4 < 3)").Should().Be(0.0);
    }

    [TestMethod]
    public void Test_LessThanOperator()
    {
        _eval.Evaluate("2 < 3").Should().Be(1.0);
        _eval.Evaluate("3 < 2").Should().Be(0.0);
        _eval.Evaluate("2 < 2").Should().Be(0.0);
    }

    [TestMethod]
    public void Test_LessThanOrEqualOperator()
    {
        _eval.Evaluate("2 <= 3").Should().Be(1.0);
        _eval.Evaluate("3 <= 2").Should().Be(0.0);
        _eval.Evaluate("2 <= 2").Should().Be(1.0);
    }

    [TestMethod]
    public void Test_GreaterThanOperator()
    {
        _eval.Evaluate("3 > 2").Should().Be(1.0);
        _eval.Evaluate("2 > 3").Should().Be(0.0);
        _eval.Evaluate("2 > 2").Should().Be(0.0);
    }

    [TestMethod]
    public void Test_GreaterThanOrEqualOperator()
    {
        _eval.Evaluate("3 >= 2").Should().Be(1.0);
        _eval.Evaluate("2 >= 3").Should().Be(0.0);
        _eval.Evaluate("2 >= 2").Should().Be(1.0);
    }

    [TestMethod]
    public void Test_EqualityOperator()
    {
        _eval.Evaluate("2 == 2").Should().Be(1.0);
        _eval.Evaluate("2 == 3").Should().Be(0.0);
        _eval.Evaluate("3 == 2").Should().Be(0.0);
    }

    [TestMethod]
    public void Test_InequalityOperatorNotEqual()
    {
        _eval.Evaluate("2 != 2").Should().Be(0.0);
        _eval.Evaluate("2 != 3").Should().Be(1.0);
        _eval.Evaluate("3 != 2").Should().Be(1.0);
    }

    [TestMethod]
    public void Test_InequalityOperatorLessGreater()
    {
        _eval.Evaluate("2 <> 2").Should().Be(0.0);
        _eval.Evaluate("2 <> 3").Should().Be(1.0);
        _eval.Evaluate("3 <> 2").Should().Be(1.0);
    }
    
    [TestMethod]
    public void Test_NotOperator()
    {
        _eval.Evaluate("!1").Should().Be(0.0);
        _eval.Evaluate("!0").Should().Be(1.0);
        _eval.Evaluate("!!1").Should().Be(1.0);
        _eval.Evaluate("!!0").Should().Be(0.0);
    }

    [TestMethod]
    public void Test_NotWithComplexExpressions()
    {
        _eval.Evaluate("!(2 + 3 - 5)").Should().Be(1.0);
        _eval.Evaluate("!(2 * 3 - 6)").Should().Be(1.0);
        _eval.Evaluate("!(sqrt(16) - 4)").Should().Be(1.0);
        _eval.Evaluate("!(-2 + 2)").Should().Be(1.0);
    }

    [TestMethod]
    public void Test_NotWithComparisons()
    {
        _eval.Evaluate("!(2 > 1)").Should().Be(0.0);
        _eval.Evaluate("!(2 < 1)").Should().Be(1.0);
        _eval.Evaluate("!(2 == 2)").Should().Be(0.0);
        _eval.Evaluate("!(2 != 2)").Should().Be(1.0);
    }

    [TestMethod]
    public void Test_NotWithLogicalOperators()
    {
        _eval.Evaluate("!1 && !0").Should().Be(0.0);
        _eval.Evaluate("!1 || !0").Should().Be(1.0);
        _eval.Evaluate("!(1 && 0)").Should().Be(1.0);
        _eval.Evaluate("!(1 || 0)").Should().Be(0.0);
    }

    [TestMethod]
    public void Test_NotWithParentheses()
    {
        _eval.Evaluate("!(!(1))").Should().Be(1.0);
        _eval.Evaluate("!((2 > 1) && (3 < 4))").Should().Be(0.0);
        _eval.Evaluate("!(2 > 1 && !(3 < 2))").Should().Be(0.0);
        _eval.Evaluate("!((2 < 1) || !(3 > 2))").Should().Be(1.0);
    }
}
