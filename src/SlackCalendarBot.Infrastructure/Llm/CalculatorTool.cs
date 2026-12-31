using System.Globalization;

namespace SlackCalendarBot.Infrastructure.Llm;

/// <summary>
/// Calculator for the LLM (LLM-006): addition, subtraction, multiplication, division, parentheses and
/// percentages, with decimal arithmetic so 0.1 + 0.2 is exactly 0.3. Division by zero, invalid
/// expressions and results outside the decimal range return a clear Swedish error string as the tool
/// result and never throw.
/// </summary>
public static class CalculatorTool
{
    public static string Evaluate(string? expression)
    {
        var trimmed = expression?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            return "Ogiltigt uttryck: tomt uttryck.";
        }

        try
        {
            return ExpressionParser.Parse(trimmed).ToString(CultureInfo.InvariantCulture);
        }
        catch (CalculatorException ex)
        {
            return $"Ogiltigt uttryck: '{trimmed}'. {ex.Message}";
        }
        catch (OverflowException)
        {
            return $"Ogiltigt uttryck: '{trimmed}'. Resultatet blev för stort.";
        }
    }

    private sealed class CalculatorException : Exception
    {
        internal CalculatorException(string message) : base(message) { }
    }

    private sealed class ExpressionParser
    {
        private readonly string _text;
        private int _position;

        private ExpressionParser(string text)
        {
            _text = text;
        }

        public static decimal Parse(string text)
        {
            var parser = new ExpressionParser(text);
            var value = parser.ParseExpression();

            parser.SkipWhitespace();
            if (parser._position != parser._text.Length)
            {
                throw new CalculatorException("Det finns okända tecken i uttrycket.");
            }

            return value;
        }

        private bool HasNext => _position < _text.Length;

        private void SkipWhitespace()
        {
            while (HasNext && char.IsWhiteSpace(_text[_position]))
            {
                _position++;
            }
        }

        private decimal ParseExpression()
        {
            var value = ParseTerm();
            while (true)
            {
                SkipWhitespace();
                if (!HasNext) break;
                var op = _text[_position];
                if (op is not ('+' or '-')) break;

                _position++;
                var operand = ParseTerm();
                value = op == '+' ? value + operand : value - operand;
            }

            return value;
        }

        private decimal ParseTerm()
        {
            var value = ParseFactor();
            while (true)
            {
                SkipWhitespace();
                if (!HasNext) break;
                var op = _text[_position];
                if (op is not ('*' or '/')) break;

                _position++;
                var operand = ParseFactor();
                value = op == '*' ? value * operand : Divide(value, operand);
            }

            return value;
        }

        private decimal ParseFactor()
        {
            SkipWhitespace();
            if (!HasNext)
            {
                throw new CalculatorException("Uttrycket är ofullständigt.");
            }

            decimal value;
            if (_text[_position] is '-' or '+')
            {
                var negative = _text[_position] == '-';
                _position++;
                var operand = ParseFactor();
                value = negative ? -operand : operand;
            }
            else if (_text[_position] == '(')
            {
                value = ParseParenthesized();
            }
            else
            {
                value = ParseNumber();
            }

            SkipWhitespace();
            if (HasNext && _text[_position] == '%')
            {
                _position++;
                value /= 100m;
            }

            return value;
        }

        private decimal ParseParenthesized()
        {
            _position++; // Consume '('.
            var value = ParseExpression();
            SkipWhitespace();
            if (!HasNext || _text[_position] != ')')
            {
                throw new CalculatorException("Saknad högerparentes.");
            }

            _position++;
            return value;
        }

        private decimal ParseNumber()
        {
            var start = _position;
            while (HasNext && (char.IsDigit(_text[_position]) || _text[_position] == '.'))
            {
                _position++;
            }

            if (_position == start)
            {
                throw new CalculatorException("Förväntade ett tal.");
            }

            var literal = _text.AsSpan(start, _position - start).ToString();
            try
            {
                return decimal.Parse(literal, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            }
            catch (OverflowException)
            {
                throw new CalculatorException("Talet överstiger det tillåtna intervallet.");
            }
            catch (FormatException)
            {
                throw new CalculatorException($"Okänt tal: '{literal}'.");
            }
        }

        private static decimal Divide(decimal dividend, decimal divisor)
        {
            if (divisor == 0m)
            {
                throw new CalculatorException("Delning med noll är inte möjlig.");
            }

            // A result with too many decimals, such as 1 / 3, throws OverflowException — Evaluate turns it into a clear error string.
            return dividend / divisor;
        }
    }
}
