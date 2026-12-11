using BasiCode4.Core;

namespace BasiCode4.Tests;

public class ValueTests
{
    [Fact]
    public void NumberValuesExposeNumber()
    {
        var value = Value.FromNumber(42.5);
        Assert.Equal(ValueKind.Number, value.Kind);
        Assert.False(value.IsText);
        Assert.Equal(42.5, value.Number);
        Assert.Equal(string.Empty, value.Text);
        Assert.Equal("42.5", value.ToString());
        Assert.True(value.AsBoolean());
        Assert.False(Value.FromNumber(0).AsBoolean());
    }

    [Fact]
    public void StringValuesExposeText()
    {
        var value = Value.FromText("HELLO");
        Assert.Equal(ValueKind.Text, value.Kind);
        Assert.True(value.IsText);
        Assert.Equal("HELLO", value.Text);
        Assert.Equal(0, value.Number);
        Assert.Equal("HELLO", value.ToString());
        Assert.Throws<InvalidOperationException>(() => value.AsBoolean());
    }

    [Fact]
    public void ValuesCompareByKindAndContent()
    {
        Assert.Equal(Value.FromNumber(1), Value.FromNumber(1));
        Assert.NotEqual(Value.FromNumber(1), Value.FromNumber(2));
        Assert.Equal(Value.FromText("A"), Value.FromText("A"));
        Assert.NotEqual(Value.FromText("A"), Value.FromNumber(1));
        Assert.True(Value.FromNumber(3) == Value.FromNumber(3));
        Assert.True(Value.FromNumber(3) != Value.FromNumber(4));
        Assert.Equal(Value.FromText("X").GetHashCode(), Value.FromText("X").GetHashCode());
        Assert.Equal(Value.FromNumber(2.5).GetHashCode(), Value.FromNumber(2.5).GetHashCode());
        Assert.False(Value.FromText("A").Equals((object?)null));
        Assert.True(Value.FromNumber(1).Equals((object)Value.FromNumber(1)));
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(-0.0, "0")]
    [InlineData(1, "1")]
    [InlineData(-42, "-42")]
    [InlineData(1.5, "1.5")]
    [InlineData(3.1415926535, "3.14159")]
    [InlineData(1000000, "1000000")]
    [InlineData(1234567, "1234570")]
    [InlineData(0.00001, "0.00001")]
    [InlineData(-0.00001, "-0.00001")]
    [InlineData(0.0000001, "1E-07")]
    [InlineData(1e13, "1E+13")]
    public void NumbersFormatLikeBasicode(double value, string expected) =>
        Assert.Equal(expected, NumberText.Format(value));

    [Fact]
    public void NonFiniteNumbersFormat()
    {
        Assert.Equal("NAN", NumberText.Format(double.NaN));
        Assert.Equal("INF", NumberText.Format(double.PositiveInfinity));
        Assert.Equal("-INF", NumberText.Format(double.NegativeInfinity));
    }

    [Theory]
    [InlineData("12", 12)]
    [InlineData(" -3.5 ", -3.5)]
    [InlineData("+7", 7)]
    public void ParsesNumbers(string text, double expected)
    {
        Assert.True(NumberText.TryParse(text, out var value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ABC")]
    [InlineData("1E5")]
    public void RejectsInvalidNumbers(string text) => Assert.False(NumberText.TryParse(text, out _));

    [Fact]
    public void DiagnosticBagCollectsDiagnostics()
    {
        var bag = new DiagnosticBag();
        bag.Add(new Diagnostic(DiagnosticSeverity.Warning, "BC0001", "warning"));
        Assert.Single(bag.Items);
        Assert.False(bag.HasErrors);
        Assert.Equal("warning BC0001: warning", bag.Items[0].ToString());
        Assert.Equal("12:3: error BC0002: broken", new Diagnostic(DiagnosticSeverity.Error, "BC0002", "broken", 12, 3).ToString());
    }
}
