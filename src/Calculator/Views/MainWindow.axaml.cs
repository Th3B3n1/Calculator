using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Calculator.Engine;

namespace Calculator.Views;

public partial class MainWindow : Window
{
    private readonly CalculatorEngine _engine = new();

    public MainWindow()
    {
        InitializeComponent();
        RefreshDisplay();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        switch (e.Key)
        {
            case Key.Enter:
                _engine.Evaluate();
                e.Handled = true;
                break;
            case Key.Back:
                _engine.Backspace();
                e.Handled = true;
                break;
            case Key.Escape:
                _engine.ClearAll();
                e.Handled = true;
                break;
            case Key.Delete:
                _engine.ClearEntry();
                e.Handled = true;
                break;
            case Key.F9:
                _engine.ToggleSign();
                e.Handled = true;
                break;
            default:
                return;
        }

        RefreshDisplay();
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);

        if (string.IsNullOrEmpty(e.Text))
        {
            return;
        }

        bool handled = true;
        switch (e.Text)
        {
            case { Length: 1 } text when text[0] is >= '0' and <= '9':
                _engine.InputDigit(text[0]);
                break;
            case "." or ",":
                _engine.InputDecimalPoint();
                break;
            case "+":
                _engine.ApplyOperation(BinaryOperation.Add);
                break;
            case "-":
                _engine.ApplyOperation(BinaryOperation.Subtract);
                break;
            case "*":
                _engine.ApplyOperation(BinaryOperation.Multiply);
                break;
            case "/":
                _engine.ApplyOperation(BinaryOperation.Divide);
                break;
            case "%":
                _engine.Percent();
                break;
            case "=":
                _engine.Evaluate();
                break;
            default:
                handled = false;
                break;
        }

        if (handled)
        {
            e.Handled = true;
            RefreshDisplay();
        }
    }

    private void OnDigitClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && tag.Length == 1)
        {
            _engine.InputDigit(tag[0]);
            RefreshDisplay();
        }
    }

    private void OnDecimalClick(object? sender, RoutedEventArgs e)
    {
        _engine.InputDecimalPoint();
        RefreshDisplay();
    }

    private void OnOperationClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && Enum.TryParse<BinaryOperation>(tag, out var operation))
        {
            _engine.ApplyOperation(operation);
            RefreshDisplay();
        }
    }

    private void OnEqualsClick(object? sender, RoutedEventArgs e)
    {
        _engine.Evaluate();
        RefreshDisplay();
    }

    private void OnPercentClick(object? sender, RoutedEventArgs e)
    {
        _engine.Percent();
        RefreshDisplay();
    }

    private void OnReciprocalClick(object? sender, RoutedEventArgs e)
    {
        _engine.Reciprocal();
        RefreshDisplay();
    }

    private void OnSquareClick(object? sender, RoutedEventArgs e)
    {
        _engine.Square();
        RefreshDisplay();
    }

    private void OnSquareRootClick(object? sender, RoutedEventArgs e)
    {
        _engine.SquareRoot();
        RefreshDisplay();
    }

    private void OnToggleSignClick(object? sender, RoutedEventArgs e)
    {
        _engine.ToggleSign();
        RefreshDisplay();
    }

    private void OnBackspaceClick(object? sender, RoutedEventArgs e)
    {
        _engine.Backspace();
        RefreshDisplay();
    }

    private void OnClearEntryClick(object? sender, RoutedEventArgs e)
    {
        _engine.ClearEntry();
        RefreshDisplay();
    }

    private void OnClearAllClick(object? sender, RoutedEventArgs e)
    {
        _engine.ClearAll();
        RefreshDisplay();
    }

    private void RefreshDisplay()
    {
        ExpressionTextBlock.Text = _engine.ExpressionText;
        DisplayTextBlock.Text = _engine.DisplayText;

        DisplayTextBlock.FontSize = _engine.HasError
            ? 24
            : _engine.DisplayText.Length switch
            {
                >= 15 => 26,
                >= 12 => 32,
                _ => 40
            };
    }
}
