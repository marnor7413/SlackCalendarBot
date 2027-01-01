using SlackCalendarBot.Infrastructure.Llm;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests.Llm;

public sealed class CalculatorToolTests
{
    [Fact]
    public void Evaluate_WhenAddingDecimals_ReturnsExactDecimalResult_Llm006()
    {
        var result = CalculatorTool.Evaluate("0.1 + 0.2");

        Assert.Equal("0.3", result);
    }

    [Fact]
    public void Evaluate_WhenMultiplicationBeforeAddition_ReturnsPrecedenceResult_Llm006()
    {
        var result = CalculatorTool.Evaluate("2 + 3 * 4");

        Assert.Equal("14", result);
    }

    [Fact]
    public void Evaluate_WhenParenthesized_AddsBeforeMultiplying_Llm006()
    {
        var result = CalculatorTool.Evaluate("(2 + 3) * 4");

        Assert.Equal("20", result);
    }

    [Fact]
    public void Evaluate_WhenDivisionIsChained_DividesLeftToRight_Llm006()
    {
        var result = CalculatorTool.Evaluate("14 / 2 * 3");

        Assert.Equal("21", result);
    }

    [Fact]
    public void Evaluate_WhenDivisionIsNotEven_ReturnsDecimalResult_Llm006()
    {
        var result = CalculatorTool.Evaluate("10 / 4");

        Assert.Equal("2.5", result);
    }

    [Fact]
    public void Evaluate_WhenDividingByThree_ReturnsTruncatedRepeatingDecimal_Llm006()
    {
        var result = CalculatorTool.Evaluate("1 / 3");

        Assert.Equal("0.3333333333333333333333333333", result);
    }

    [Fact]
    public void Evaluate_WhenPercentIsPostfix_DividesByHundred_Llm006()
    {
        var result = CalculatorTool.Evaluate("50 %");

        Assert.Equal("0.5", result);
    }

    [Fact]
    public void Evaluate_WhenPercentIsOnProduct_DividesResultByHundred_Llm006()
    {
        var result = CalculatorTool.Evaluate("200 * 10 %");

        Assert.Equal("20.0", result);
    }

    [Fact]
    public void Evaluate_WhenUnaryMinusAppliesToParenthesizedOperand_NegatesOperands_Llm006()
    {
        var result = CalculatorTool.Evaluate("-(3 + 2)");

        Assert.Equal("-5", result);
    }

    [Fact]
    public void Evaluate_WhenSubtractionGoesNegative_ReturnsNegativeResult_Llm006()
    {
        var result = CalculatorTool.Evaluate("3 - 10");

        Assert.Equal("-7", result);
    }

    [Fact]
    public void Evaluate_WhenInputHasSurroundingSpaces_IgnoresSpaces_Llm006()
    {
        var result = CalculatorTool.Evaluate("  7 * 6  ");

        Assert.Equal("42", result);
    }

    [Fact]
    public void Evaluate_WhenDividingByZero_ReturnsErrorStringWithoutThrowing_Llm006()
    {
        var result = CalculatorTool.Evaluate("1 / 0");

        Assert.Equal("Ogiltigt uttryck: '1 / 0'. Delning med noll är inte möjlig.", result);
    }

    [Fact]
    public void Evaluate_WhenDividingByZeroPointZero_ReturnsErrorStringWithoutThrowing_Llm006()
    {
        var result = CalculatorTool.Evaluate("5 / 0.0");

        Assert.Equal("Ogiltigt uttryck: '5 / 0.0'. Delning med noll är inte möjlig.", result);
    }

    [Fact]
    public void Evaluate_WhenLiteralIsNotANumber_ReturnsErrorString_Llm006()
    {
        var result = CalculatorTool.Evaluate("abc");

        Assert.Equal("Ogiltigt uttryck: 'abc'. Förväntade ett tal.", result);
    }

    [Fact]
    public void Evaluate_WhenExpressionIsMissingOperand_ReturnsErrorString_Llm006()
    {
        var result = CalculatorTool.Evaluate("2 +");

        Assert.Equal("Ogiltigt uttryck: '2 +'. Uttrycket är ofullständigt.", result);
    }

    [Fact]
    public void Evaluate_WhenParenthesisIsNotClosed_ReturnsErrorString_Llm006()
    {
        var result = CalculatorTool.Evaluate("(2 + 3");

        Assert.Equal("Ogiltigt uttryck: '(2 + 3'. Saknad högerparentes.", result);
    }

    [Fact]
    public void Evaluate_WhenLiteralIsMalformed_ReturnsErrorString_Llm006()
    {
        var result = CalculatorTool.Evaluate("12.34.56 * 2");

        Assert.Equal("Ogiltigt uttryck: '12.34.56 * 2'. Okänt tal: '12.34.56'.", result);
    }

    [Fact]
    public void Evaluate_WhenInputIsEmpty_ReturnsErrorString_Llm006()
    {
        var result = CalculatorTool.Evaluate("");

        Assert.Equal("Ogiltigt uttryck: tomt uttryck.", result);
    }

    [Fact]
    public void Evaluate_WhenInputIsNull_ReturnsErrorString_Llm006()
    {
        var result = CalculatorTool.Evaluate(null);

        Assert.Equal("Ogiltigt uttryck: tomt uttryck.", result);
    }

    [Fact]
    public void Evaluate_WhenAdditionExceedsDecimalRange_ReturnsTooLargeErrorString_Llm006()
    {
        var result = CalculatorTool.Evaluate("79228162514264337593543950334 + 5");

        Assert.Equal("Ogiltigt uttryck: '79228162514264337593543950334 + 5'. Resultatet blev för stort.", result);
    }

    [Fact]
    public void Evaluate_WhenMultiplicationExceedsDecimalRange_ReturnsTooLargeErrorString_Llm006()
    {
        var result = CalculatorTool.Evaluate("79228162514264337593543950335 * 2");

        Assert.Equal("Ogiltigt uttryck: '79228162514264337593543950335 * 2'. Resultatet blev för stort.", result);
    }

    [Fact]
    public void Evaluate_WhenDivisionExceedsDecimalRange_ReturnsTooLargeErrorString_Llm006()
    {
        var result = CalculatorTool.Evaluate("79228162514264337593543950335 / 0.5");

        Assert.Equal("Ogiltigt uttryck: '79228162514264337593543950335 / 0.5'. Resultatet blev för stort.", result);
    }

    [Fact]
    public void Evaluate_WhenLiteralExceedsDecimalRange_ReturnsOutOfRangeErrorString_Llm006()
    {
        var result = CalculatorTool.Evaluate("99999999999999999999999999999 * 2");

        Assert.Equal("Ogiltigt uttryck: '99999999999999999999999999999 * 2'. Talet överstiger det tillåtna intervallet.", result);
    }
}
