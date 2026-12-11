using System.Globalization;

namespace BasiCode4.Core;

public enum ValueKind
{
    Number,
    Text,
}

/// <summary>
/// A BASICODE value. BASICODE has single-precision numbers and strings of at most 255 characters.
/// </summary>
public readonly struct Value : IEquatable<Value>
{
    private readonly double _number;
    private readonly string? _text;

    private Value(double number, string? text, ValueKind kind)
    {
        _number = number;
        _text = text;
        Kind = kind;
    }

    public ValueKind Kind { get; }

    public bool IsText => Kind == ValueKind.Text;

    public double Number => _number;

    public string Text => _text ?? string.Empty;

    public static Value FromNumber(double number) => new(number, null, ValueKind.Number);

    public static Value FromText(string text) => new(0, text ?? throw new ArgumentNullException(nameof(text)), ValueKind.Text);

    public bool AsBoolean()
    {
        if (IsText)
        {
            throw new InvalidOperationException("A string cannot be used as a boolean.");
        }

        return _number != 0;
    }

    public bool Equals(Value other) =>
        Kind == other.Kind && (IsText ? string.Equals(Text, other.Text, StringComparison.Ordinal) : _number.Equals(other._number));

    public override bool Equals(object? obj) => obj is Value other && Equals(other);

    public override int GetHashCode() => IsText ? Text.GetHashCode(StringComparison.Ordinal) : _number.GetHashCode();

    public static bool operator ==(Value left, Value right) => left.Equals(right);

    public static bool operator !=(Value left, Value right) => !left.Equals(right);

    public override string ToString() => IsText ? Text : NumberText.Format(_number);
}

/// <summary>
/// Formats numbers the way BASICODE does: no leading or trailing spaces, at most six significant digits,
/// invariant decimal point, and no exponent for ordinary values.
/// </summary>
public static class NumberText
{
    public static string Format(double value)
    {
        if (double.IsNaN(value))
        {
            return "NAN";
        }

        if (double.IsInfinity(value))
        {
            return value > 0 ? "INF" : "-INF";
        }

        if (value == 0)
        {
            return "0";
        }

        var text = value.ToString("G6", CultureInfo.InvariantCulture);
        var exponentIndex = text.IndexOf('E', StringComparison.Ordinal);
        if (exponentIndex < 0)
        {
            return text;
        }

        // Expand small exponents so printed output stays valid BASICODE numeric text.
        var exponent = int.Parse(text[(exponentIndex + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        if (exponent is < -6 or > 12)
        {
            return text;
        }

        var mantissa = text[..exponentIndex];
        var negative = mantissa.StartsWith('-');
        if (negative)
        {
            mantissa = mantissa[1..];
        }

        var dot = mantissa.IndexOf('.', StringComparison.Ordinal);
        var digits = dot < 0 ? mantissa : mantissa.Remove(dot, 1);
        var pointPosition = (dot < 0 ? mantissa.Length : dot) + exponent;

        var expanded = pointPosition <= 0
            ? "0." + new string('0', -pointPosition) + digits
            : digits + new string('0', pointPosition - digits.Length);

        return negative ? "-" + expanded : expanded;
    }

    public static bool TryParse(string text, out double value) =>
        double.TryParse(text.Trim(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
}
