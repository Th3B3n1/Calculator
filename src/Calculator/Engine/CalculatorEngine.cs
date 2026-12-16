using System.Globalization;

namespace Calculator.Engine;

/// <summary>
/// Pure, UI-independent calculator state machine with decimal precision.
/// </summary>
public sealed class CalculatorEngine
{
    public const int MaxInputDigits = 16;

    private string _inputBuffer = "0";
    private decimal _currentValue;
    private decimal? _accumulator;
    private BinaryOperation _pendingOperation = BinaryOperation.None;
    private BinaryOperation _lastOperation = BinaryOperation.None;
    private decimal? _lastOperand;

    private bool _isEnteringNumber;
    private bool _awaitingSecondOperand;
    private bool _isResultDisplayed;
    private bool _hasError;

    /// <summary>
    /// Text shown in the primary calculator display.
    /// </summary>
    public string DisplayText { get; private set; } = "0";

    /// <summary>
    /// Secondary expression/history text shown above the primary display.
    /// </summary>
    public string ExpressionText { get; private set; } = string.Empty;

    /// <summary>
    /// Indicates whether the calculator is currently in an error state.
    /// </summary>
    public bool HasError => _hasError;

    /// <summary>
    /// Appends a digit ('0'–'9') to the current entry.
    /// </summary>
    public void InputDigit(char digit)
    {
        if (digit is < '0' or > '9')
        {
            throw new ArgumentOutOfRangeException(nameof(digit), digit, "Digit must be between '0' and '9'.");
        }

        if (_hasError || _isResultDisplayed)
        {
            ClearAll();
        }

        if (!_isEnteringNumber)
        {
            _inputBuffer = digit == '0' ? "0" : digit.ToString();
            _isEnteringNumber = true;
            _awaitingSecondOperand = false;
            UpdateDisplayFromInput();
            return;
        }

        if (_inputBuffer == "0")
        {
            _inputBuffer = digit == '0' ? "0" : digit.ToString();
            UpdateDisplayFromInput();
            return;
        }

        if (_inputBuffer == "-0")
        {
            _inputBuffer = digit == '0' ? "-0" : $"-{digit}";
            UpdateDisplayFromInput();
            return;
        }

        if (CountDigits(_inputBuffer) >= MaxInputDigits)
        {
            return;
        }

        _inputBuffer += digit;
        UpdateDisplayFromInput();
    }

    /// <summary>
    /// Appends a decimal point ('.') to the current entry if not already present.
    /// </summary>
    public void InputDecimalPoint()
    {
        if (_hasError || _isResultDisplayed)
        {
            ClearAll();
        }

        if (!_isEnteringNumber)
        {
            _inputBuffer = "0.";
            _isEnteringNumber = true;
            _awaitingSecondOperand = false;
            UpdateDisplayFromInput();
            return;
        }

        if (_inputBuffer.Contains('.'))
        {
            return;
        }

        _inputBuffer += ".";
        UpdateDisplayFromInput();
    }

    /// <summary>
    /// Removes the last entered character from the current entry.
    /// </summary>
    public void Backspace()
    {
        if (_hasError)
        {
            ClearAll();
            return;
        }

        if (_isResultDisplayed)
        {
            ExpressionText = string.Empty;
            return;
        }

        if (!_isEnteringNumber)
        {
            return;
        }

        if (_inputBuffer.Length <= 1)
        {
            _inputBuffer = "0";
        }
        else
        {
            _inputBuffer = _inputBuffer[..^1];
            if (_inputBuffer is "-" or "-0" or "")
            {
                _inputBuffer = "0";
            }
        }

        UpdateDisplayFromInput();
    }

    /// <summary>
    /// Resets the current entry to zero without clearing any pending operation.
    /// </summary>
    public void ClearEntry()
    {
        if (_hasError || _isResultDisplayed)
        {
            ClearAll();
            return;
        }

        _inputBuffer = "0";
        _currentValue = 0m;
        _isEnteringNumber = true;
        _awaitingSecondOperand = false;
        DisplayText = "0";
    }

    /// <summary>
    /// Resets the calculator completely to its initial state.
    /// </summary>
    public void ClearAll()
    {
        _inputBuffer = "0";
        _currentValue = 0m;
        _accumulator = null;
        _pendingOperation = BinaryOperation.None;
        _lastOperation = BinaryOperation.None;
        _lastOperand = null;
        _isEnteringNumber = false;
        _awaitingSecondOperand = false;
        _isResultDisplayed = false;
        _hasError = false;
        DisplayText = "0";
        ExpressionText = string.Empty;
    }

    /// <summary>
    /// Toggles the sign (+/-) of the current value.
    /// </summary>
    public void ToggleSign()
    {
        if (_hasError)
        {
            return;
        }

        if (_isEnteringNumber)
        {
            decimal parsed = ParseInputBuffer();
            if (parsed == 0m)
            {
                return;
            }

            _inputBuffer = _inputBuffer.StartsWith('-')
                ? _inputBuffer[1..]
                : $"-{_inputBuffer}";
            UpdateDisplayFromInput();
            return;
        }

        decimal value = GetCurrentValue();
        if (value == 0m)
        {
            return;
        }

        decimal negated = -value;
        if (_isResultDisplayed)
        {
            ExpressionText = $"negate({FormatNumber(value)})";
        }

        SetComputedValue(negated, keepResultState: _isResultDisplayed);
        _awaitingSecondOperand = false;
    }

    /// <summary>
    /// Applies a binary operation (+, -, *, /) and evaluates any pending left-hand operation.
    /// </summary>
    public void ApplyOperation(BinaryOperation operation)
    {
        if (operation == BinaryOperation.None)
        {
            throw new ArgumentOutOfRangeException(nameof(operation), operation, "Operation cannot be None.");
        }

        if (_hasError)
        {
            return;
        }

        if (_pendingOperation != BinaryOperation.None && _awaitingSecondOperand)
        {
            _pendingOperation = operation;
            ExpressionText = $"{FormatNumber(_accumulator!.Value)} {GetOperationSymbol(operation)}";
            return;
        }

        if (_pendingOperation != BinaryOperation.None && _accumulator.HasValue)
        {
            decimal right = GetCurrentValue();
            if (!TryCompute(_accumulator.Value, _pendingOperation, right, out decimal result, out string? error))
            {
                SetError(error!);
                return;
            }

            _accumulator = result;
            SetComputedValue(result, keepResultState: false);
        }
        else
        {
            decimal current = GetCurrentValue();
            _accumulator = current;
            SetComputedValue(current, keepResultState: false);
        }

        _pendingOperation = operation;
        _awaitingSecondOperand = true;
        _isResultDisplayed = false;
        ExpressionText = $"{FormatNumber(_accumulator.Value)} {GetOperationSymbol(operation)}";
    }

    /// <summary>
    /// Evaluates the pending operation, or repeats the last operation if pressed repeatedly.
    /// </summary>
    public void Evaluate()
    {
        if (_hasError)
        {
            ClearAll();
            return;
        }

        if (_pendingOperation != BinaryOperation.None && _accumulator.HasValue)
        {
            decimal left = _accumulator.Value;
            decimal right = GetCurrentValue();

            if (!TryCompute(left, _pendingOperation, right, out decimal result, out string? error))
            {
                SetError(error!);
                return;
            }

            ExpressionText = $"{FormatNumber(left)} {GetOperationSymbol(_pendingOperation)} {FormatNumber(right)} =";
            _lastOperation = _pendingOperation;
            _lastOperand = right;
            _pendingOperation = BinaryOperation.None;
            _accumulator = result;
            _awaitingSecondOperand = false;
            SetComputedValue(result, keepResultState: true);
            return;
        }

        if (_lastOperation != BinaryOperation.None && _lastOperand.HasValue)
        {
            decimal left = GetCurrentValue();
            decimal right = _lastOperand.Value;

            if (!TryCompute(left, _lastOperation, right, out decimal result, out string? error))
            {
                SetError(error!);
                return;
            }

            ExpressionText = $"{FormatNumber(left)} {GetOperationSymbol(_lastOperation)} {FormatNumber(right)} =";
            _accumulator = result;
            SetComputedValue(result, keepResultState: true);
            return;
        }

        decimal value = GetCurrentValue();
        ExpressionText = $"{FormatNumber(value)} =";
        SetComputedValue(value, keepResultState: true);
    }

    /// <summary>
    /// Computes the percentage value relative to the pending operation, or divides by 100 when standalone.
    /// </summary>
    public void Percent()
    {
        if (_hasError)
        {
            return;
        }

        decimal current = GetCurrentValue();

        try
        {
            decimal result;
            if (_pendingOperation is BinaryOperation.Add or BinaryOperation.Subtract && _accumulator.HasValue)
            {
                result = _accumulator.Value * current / 100m;
                ExpressionText = $"{FormatNumber(_accumulator.Value)} {GetOperationSymbol(_pendingOperation)} {FormatNumber(result)}";
                SetComputedValue(result, keepResultState: false);
                _awaitingSecondOperand = false;
                return;
            }

            if (_pendingOperation is BinaryOperation.Multiply or BinaryOperation.Divide && _accumulator.HasValue)
            {
                result = current / 100m;
                ExpressionText = $"{FormatNumber(_accumulator.Value)} {GetOperationSymbol(_pendingOperation)} {FormatNumber(result)}";
                SetComputedValue(result, keepResultState: false);
                _awaitingSecondOperand = false;
                return;
            }

            result = current / 100m;
            ExpressionText = $"{FormatNumber(current)}%";
            SetComputedValue(result, keepResultState: true);
        }
        catch (OverflowException)
        {
            SetError("Overflow");
        }
    }

    /// <summary>
    /// Computes the reciprocal (1 / x) of the current value.
    /// </summary>
    public void Reciprocal()
    {
        if (_hasError)
        {
            return;
        }

        decimal current = GetCurrentValue();
        if (current == 0m)
        {
            SetError("Cannot divide by zero");
            return;
        }

        try
        {
            decimal result = 1m / current;
            ApplyUnaryResult($"1/({FormatNumber(current)})", result);
        }
        catch (OverflowException)
        {
            SetError("Overflow");
        }
    }

    /// <summary>
    /// Computes the square (x²) of the current value.
    /// </summary>
    public void Square()
    {
        if (_hasError)
        {
            return;
        }

        decimal current = GetCurrentValue();
        try
        {
            decimal result = current * current;
            ApplyUnaryResult($"sqr({FormatNumber(current)})", result);
        }
        catch (OverflowException)
        {
            SetError("Overflow");
        }
    }

    /// <summary>
    /// Computes the square root (√x) of the current value.
    /// </summary>
    public void SquareRoot()
    {
        if (_hasError)
        {
            return;
        }

        decimal current = GetCurrentValue();
        if (current < 0m)
        {
            SetError("Invalid input");
            return;
        }

        try
        {
            decimal result = (decimal)Math.Sqrt((double)current);
            ApplyUnaryResult($"√({FormatNumber(current)})", result);
        }
        catch (OverflowException)
        {
            SetError("Overflow");
        }
    }

    private void ApplyUnaryResult(string unaryExpression, decimal result)
    {
        if (_pendingOperation != BinaryOperation.None && _accumulator.HasValue)
        {
            ExpressionText = $"{FormatNumber(_accumulator.Value)} {GetOperationSymbol(_pendingOperation)} {unaryExpression}";
            SetComputedValue(result, keepResultState: false);
            _awaitingSecondOperand = false;
            return;
        }

        ExpressionText = unaryExpression;
        SetComputedValue(result, keepResultState: true);
    }

    private decimal GetCurrentValue() =>
        _isEnteringNumber ? ParseInputBuffer() : _currentValue;

    private decimal ParseInputBuffer()
    {
        if (_inputBuffer is "" or "-" or "." or "-.")
        {
            return 0m;
        }

        return decimal.Parse(_inputBuffer, NumberStyles.Number, CultureInfo.InvariantCulture);
    }

    private void UpdateDisplayFromInput()
    {
        _currentValue = ParseInputBuffer();
        DisplayText = _inputBuffer;
    }

    private void SetComputedValue(decimal value, bool keepResultState)
    {
        _currentValue = value == 0m ? 0m : value;
        _inputBuffer = FormatNumber(_currentValue);
        _isEnteringNumber = false;
        _isResultDisplayed = keepResultState;
        DisplayText = _inputBuffer;
    }

    private void SetError(string message)
    {
        _hasError = true;
        _isEnteringNumber = false;
        _awaitingSecondOperand = false;
        _isResultDisplayed = false;
        _pendingOperation = BinaryOperation.None;
        _accumulator = null;
        _lastOperation = BinaryOperation.None;
        _lastOperand = null;
        _currentValue = 0m;
        _inputBuffer = "0";
        DisplayText = message;
    }

    private static bool TryCompute(
        decimal left,
        BinaryOperation operation,
        decimal right,
        out decimal result,
        out string? error)
    {
        try
        {
            switch (operation)
            {
                case BinaryOperation.Add:
                    result = left + right;
                    error = null;
                    return true;
                case BinaryOperation.Subtract:
                    result = left - right;
                    error = null;
                    return true;
                case BinaryOperation.Multiply:
                    result = left * right;
                    error = null;
                    return true;
                case BinaryOperation.Divide:
                    if (right == 0m)
                    {
                        result = 0m;
                        error = "Cannot divide by zero";
                        return false;
                    }

                    result = left / right;
                    error = null;
                    return true;
                default:
                    throw new ArgumentOutOfRangeException(nameof(operation), operation, null);
            }
        }
        catch (OverflowException)
        {
            result = 0m;
            error = "Overflow";
            return false;
        }
    }

    private static string GetOperationSymbol(BinaryOperation operation) => operation switch
    {
        BinaryOperation.Add => "+",
        BinaryOperation.Subtract => "−",
        BinaryOperation.Multiply => "×",
        BinaryOperation.Divide => "÷",
        _ => string.Empty
    };

    private static int CountDigits(string text)
    {
        int count = 0;
        foreach (char ch in text)
        {
            if (char.IsAsciiDigit(ch))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Formats a decimal value for display without trailing zeros and within display bounds.
    /// </summary>
    public static string FormatNumber(decimal value)
    {
        if (value == 0m)
        {
            return "0";
        }

        decimal abs = Math.Abs(value);
        if (abs >= 10_000_000_000_000_000m || (abs > 0m && abs < 0.0000000001m))
        {
            return ((double)value).ToString("0.##########E+0", CultureInfo.InvariantCulture);
        }

        string raw = TrimTrailingDecimalZeros(value.ToString(CultureInfo.InvariantCulture));
        if (CountDigits(raw) <= MaxInputDigits)
        {
            return raw == "-0" ? "0" : raw;
        }

        int integerDigits = raw.Contains('.')
            ? raw.IndexOf('.') - (raw.StartsWith('-') ? 1 : 0)
            : raw.Length - (raw.StartsWith('-') ? 1 : 0);

        int maxFractionDigits = Math.Max(0, MaxInputDigits - Math.Max(1, integerDigits));
        decimal rounded = Math.Round(value, maxFractionDigits, MidpointRounding.AwayFromZero);

        if (Math.Abs(rounded) >= 10_000_000_000_000_000m)
        {
            return ((double)value).ToString("0.##########E+0", CultureInfo.InvariantCulture);
        }

        string formatted = TrimTrailingDecimalZeros(rounded.ToString(CultureInfo.InvariantCulture));
        return formatted == "-0" ? "0" : formatted;
    }

    private static string TrimTrailingDecimalZeros(string value)
    {
        if (!value.Contains('.'))
        {
            return value;
        }

        return value.TrimEnd('0').TrimEnd('.');
    }
}
