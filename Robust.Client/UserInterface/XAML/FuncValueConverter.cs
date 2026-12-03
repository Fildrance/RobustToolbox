using System;

namespace Robust.Client.UserInterface.XAML;

/// <summary>
/// Converts a binding value using a typed function.
/// A convenience wrapper for <see cref="IValueConverter"/>
/// that allows you to use a strongly typed function to convert values in XAML bindings.
/// </summary>
/// <typeparam name="TIn"> The source value type. </typeparam>
/// <typeparam name="TOut"> The converted value type. </typeparam>
public sealed class FuncValueConverter<TIn, TOut> : IValueConverter
{
    private readonly Func<TIn?, TOut> _convert;

    /// <summary>
    /// Creates a one-way converter using the supplied function.
    /// </summary>
    public FuncValueConverter(Func<TIn?, TOut> convert)
    {
        _convert = convert ?? throw new ArgumentNullException(nameof(convert));
    }

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType)
    {
        if (value is TIn input)
            return _convert(input);

        if (value == null && default(TIn) is null)
            return _convert(default);

        throw new ArgumentException($"Converter requires a value of type {typeof(TIn).FullName}.", nameof(value));
    }
}
