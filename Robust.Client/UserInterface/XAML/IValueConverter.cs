using System;
using Avalonia.Data;

namespace Robust.Client.UserInterface.XAML;

/// <summary>
/// Converts a resolved binding source value to a value for the target property.
/// </summary>
/// <seealso cref="Binding"/>
public interface IValueConverter
{
    /// <summary>
    /// Converts a value, respecting target type. Any exceptions are propagated.
    /// </summary>
    /// <param name="value"> Value to be converted. </param>
    /// <param name="targetType"> Type of target value. </param>
    /// <exception cref="InvalidCastException"> Thrown when converter is provided with invalid-ly typed value from the source. </exception>
    /// <returns> Converted value. </returns>
    object? Convert(object? value, Type targetType);
}
