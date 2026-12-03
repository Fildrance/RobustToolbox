using NUnit.Framework;
using Robust.Client.UserInterface.XAML;

namespace Robust.Client.IntegrationTests.UserInterface;

[TestFixture, TestOf(typeof(FuncValueConverter<,>))]
public sealed class FuncValueConverterTest
{
    [Test]
    public void FuncValueConverter_NullableInputs_PassesNullToFunction()
    {
        var nullableNumber = new FuncValueConverter<int?, string>(number => number?.ToString() ?? "missing");
        var nullableText = new FuncValueConverter<string, string>(text => text ?? "missing");

        Assert.That(nullableNumber.Convert(null, typeof(string)), Is.EqualTo("missing"));
        Assert.That(nullableNumber.Convert(7, typeof(string)), Is.EqualTo("7"));
        Assert.That(nullableText.Convert(null, typeof(string)), Is.EqualTo("missing"));
        Assert.That(nullableText.Convert("text", typeof(string)), Is.EqualTo("text"));
    }

    [Test]
    public void FuncValueConverter_IncompatibleOrNullValueType_Throws()
    {
        var converter = new FuncValueConverter<int, string>(number => number.ToString());

        Assert.That(() => converter.Convert("wrong", typeof(string)), Throws.ArgumentException);
        Assert.That(() => converter.Convert(null, typeof(string)), Throws.ArgumentException);
    }
}
