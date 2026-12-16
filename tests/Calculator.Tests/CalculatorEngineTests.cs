using Calculator.Engine;
using Xunit;

namespace Calculator.Tests;

public class CalculatorEngineTests
{
    private static void EnterNumber(CalculatorEngine engine, string text)
    {
        foreach (char ch in text)
        {
            if (ch == '.')
            {
                engine.InputDecimalPoint();
            }
            else if (ch == '-')
            {
                engine.ToggleSign();
            }
            else
            {
                engine.InputDigit(ch);
            }
        }
    }

    [Fact]
    public void InitialState_IsZeroAndEmptyExpression()
    {
        var engine = new CalculatorEngine();

        Assert.Equal("0", engine.DisplayText);
        Assert.Equal(string.Empty, engine.ExpressionText);
        Assert.False(engine.HasError);
    }

    [Theory]
    [InlineData("12", BinaryOperation.Add, "34", "46", "12 + 34 =")]
    [InlineData("50", BinaryOperation.Subtract, "18", "32", "50 − 18 =")]
    [InlineData("7", BinaryOperation.Multiply, "8", "56", "7 × 8 =")]
    [InlineData("84", BinaryOperation.Divide, "4", "21", "84 ÷ 4 =")]
    public void BasicBinaryOperations_ReturnExpectedResult(
        string left,
        BinaryOperation operation,
        string right,
        string expectedDisplay,
        string expectedExpression)
    {
        var engine = new CalculatorEngine();

        EnterNumber(engine, left);
        engine.ApplyOperation(operation);
        EnterNumber(engine, right);
        engine.Evaluate();

        Assert.Equal(expectedDisplay, engine.DisplayText);
        Assert.Equal(expectedExpression, engine.ExpressionText);
    }

    [Fact]
    public void DecimalArithmetic_AvoidsBinaryFloatingPointArtifacts()
    {
        var engine = new CalculatorEngine();

        EnterNumber(engine, "0.1");
        engine.ApplyOperation(BinaryOperation.Add);
        EnterNumber(engine, "0.2");
        engine.Evaluate();

        Assert.Equal("0.3", engine.DisplayText);
    }

    [Fact]
    public void TrailingDecimalZeros_AreStrippedFromResults()
    {
        var engine = new CalculatorEngine();

        EnterNumber(engine, "1.50");
        engine.ApplyOperation(BinaryOperation.Add);
        EnterNumber(engine, "2.50");
        engine.Evaluate();

        Assert.Equal("4", engine.DisplayText);
    }

    [Fact]
    public void ChainedOperations_EvaluateLeftToRight()
    {
        var engine = new CalculatorEngine();

        EnterNumber(engine, "10");
        engine.ApplyOperation(BinaryOperation.Add);
        EnterNumber(engine, "5");
        engine.ApplyOperation(BinaryOperation.Multiply);

        Assert.Equal("15", engine.DisplayText);
        Assert.Equal("15 ×", engine.ExpressionText);

        EnterNumber(engine, "2");
        engine.Evaluate();

        Assert.Equal("30", engine.DisplayText);
        Assert.Equal("15 × 2 =", engine.ExpressionText);
    }

    [Fact]
    public void PressingOperatorTwice_ReplacesPendingOperatorWithoutEvaluating()
    {
        var engine = new CalculatorEngine();

        EnterNumber(engine, "12");
        engine.ApplyOperation(BinaryOperation.Add);
        engine.ApplyOperation(BinaryOperation.Subtract);
        EnterNumber(engine, "5");
        engine.Evaluate();

        Assert.Equal("7", engine.DisplayText);
        Assert.Equal("12 − 5 =", engine.ExpressionText);
    }

    [Fact]
    public void RepeatedEquals_RepeatsLastOperationAndOperand()
    {
        var engine = new CalculatorEngine();

        EnterNumber(engine, "2");
        engine.ApplyOperation(BinaryOperation.Add);
        EnterNumber(engine, "3");
        engine.Evaluate();
        Assert.Equal("5", engine.DisplayText);

        engine.Evaluate();
        Assert.Equal("8", engine.DisplayText);

        engine.Evaluate();
        Assert.Equal("11", engine.DisplayText);
    }

    [Fact]
    public void DivideByZero_SetsErrorAndRecoversOnNextDigit()
    {
        var engine = new CalculatorEngine();

        EnterNumber(engine, "9");
        engine.ApplyOperation(BinaryOperation.Divide);
        EnterNumber(engine, "0");
        engine.Evaluate();

        Assert.True(engine.HasError);
        Assert.Equal("Cannot divide by zero", engine.DisplayText);

        engine.InputDigit('4');
        Assert.False(engine.HasError);
        Assert.Equal("4", engine.DisplayText);
        Assert.Equal(string.Empty, engine.ExpressionText);
    }

    [Fact]
    public void Percent_WithAddition_AddsPercentageOfBase()
    {
        var engine = new CalculatorEngine();

        EnterNumber(engine, "200");
        engine.ApplyOperation(BinaryOperation.Add);
        EnterNumber(engine, "10");
        engine.Percent();

        Assert.Equal("20", engine.DisplayText);
        Assert.Equal("200 + 20", engine.ExpressionText);

        engine.Evaluate();
        Assert.Equal("220", engine.DisplayText);
    }

    [Fact]
    public void Percent_WithMultiplication_DividesByHundred()
    {
        var engine = new CalculatorEngine();

        EnterNumber(engine, "200");
        engine.ApplyOperation(BinaryOperation.Multiply);
        EnterNumber(engine, "10");
        engine.Percent();

        Assert.Equal("0.1", engine.DisplayText);

        engine.Evaluate();
        Assert.Equal("20", engine.DisplayText);
    }

    [Fact]
    public void Percent_Standalone_DividesByHundred()
    {
        var engine = new CalculatorEngine();

        EnterNumber(engine, "50");
        engine.Percent();

        Assert.Equal("0.5", engine.DisplayText);
        Assert.Equal("50%", engine.ExpressionText);
    }

    [Fact]
    public void UnaryOperations_WorkStandaloneAndWithinBinaryExpressions()
    {
        var engine = new CalculatorEngine();

        EnterNumber(engine, "4");
        engine.Reciprocal();
        Assert.Equal("0.25", engine.DisplayText);
        Assert.Equal("1/(4)", engine.ExpressionText);

        engine.ClearAll();
        EnterNumber(engine, "5");
        engine.Square();
        Assert.Equal("25", engine.DisplayText);
        Assert.Equal("sqr(5)", engine.ExpressionText);

        engine.ClearAll();
        EnterNumber(engine, "3");
        engine.ApplyOperation(BinaryOperation.Add);
        EnterNumber(engine, "16");
        engine.SquareRoot();
        Assert.Equal("4", engine.DisplayText);
        Assert.Equal("3 + √(16)", engine.ExpressionText);

        engine.Evaluate();
        Assert.Equal("7", engine.DisplayText);
    }

    [Fact]
    public void SquareRootOfNegative_SetsInvalidInputError()
    {
        var engine = new CalculatorEngine();

        EnterNumber(engine, "9");
        engine.ToggleSign();
        engine.SquareRoot();

        Assert.True(engine.HasError);
        Assert.Equal("Invalid input", engine.DisplayText);
    }

    [Fact]
    public void BackspaceAndClearEntry_PreservePendingOperation()
    {
        var engine = new CalculatorEngine();

        EnterNumber(engine, "10");
        engine.ApplyOperation(BinaryOperation.Add);
        EnterNumber(engine, "45");
        engine.Backspace();
        Assert.Equal("4", engine.DisplayText);

        engine.Backspace();
        Assert.Equal("0", engine.DisplayText);

        EnterNumber(engine, "25");
        engine.ClearEntry();
        Assert.Equal("0", engine.DisplayText);
        Assert.Equal("10 +", engine.ExpressionText);

        EnterNumber(engine, "7");
        engine.Evaluate();
        Assert.Equal("17", engine.DisplayText);
    }

    [Fact]
    public void ToggleSign_FlipsPositiveAndNegativeCorrectly()
    {
        var engine = new CalculatorEngine();

        EnterNumber(engine, "42");
        engine.ToggleSign();
        Assert.Equal("-42", engine.DisplayText);

        engine.ToggleSign();
        Assert.Equal("42", engine.DisplayText);

        engine.ClearAll();
        engine.ToggleSign();
        Assert.Equal("0", engine.DisplayText);
    }

    [Fact]
    public void DigitInputAfterResult_StartsNewCalculation()
    {
        var engine = new CalculatorEngine();

        EnterNumber(engine, "6");
        engine.ApplyOperation(BinaryOperation.Multiply);
        EnterNumber(engine, "7");
        engine.Evaluate();
        Assert.Equal("42", engine.DisplayText);

        engine.InputDigit('9');
        Assert.Equal("9", engine.DisplayText);
        Assert.Equal(string.Empty, engine.ExpressionText);
    }

    [Fact]
    public void OperatorAfterResult_ContinuesWithPreviousResult()
    {
        var engine = new CalculatorEngine();

        EnterNumber(engine, "6");
        engine.ApplyOperation(BinaryOperation.Multiply);
        EnterNumber(engine, "7");
        engine.Evaluate();

        engine.ApplyOperation(BinaryOperation.Add);
        EnterNumber(engine, "8");
        engine.Evaluate();

        Assert.Equal("50", engine.DisplayText);
        Assert.Equal("42 + 8 =", engine.ExpressionText);
    }

    [Fact]
    public void MultipleDecimalPoints_AreIgnored()
    {
        var engine = new CalculatorEngine();

        engine.InputDecimalPoint();
        engine.InputDigit('5');
        engine.InputDecimalPoint();
        engine.InputDigit('2');

        Assert.Equal("0.52", engine.DisplayText);
    }
}
