using System;

namespace Robust.Client.UserInterface.XAML;

/// <summary>
/// Converters for boolean binding values.
/// </summary>
public static class BoolConverters
{
    /// <summary>
    /// Inverts a non-null boolean value.
    /// </summary>
    public static IValueConverter Not { get; } = new NotConverter();

    /// <summary>
    /// Simple converter for inverting boolean value.
    /// Use '!' in the start of binding path, instead of explicitly using this converter.
    /// </summary>
    private sealed class NotConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType)
        {
            if (value is not bool boolean)
                throw new ArgumentException("BoolConverters.Not requires a boolean source value.", nameof(value));

            return !boolean;
        }
    }
}
