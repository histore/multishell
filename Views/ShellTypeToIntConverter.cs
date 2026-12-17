using System;
using System.Globalization;
using Avalonia.Data.Converters;
using MultiShell.Models;

namespace MultiShell.Views;

/// <summary>
/// AOT-safe value converter mapping <see cref="ShellType"/> enum values to ComboBox <see cref="int"/> indices.
/// </summary>
public sealed class ShellTypeToIntConverter : IValueConverter
{
    public static ShellTypeToIntConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value switch
        {
            ShellType.PowerShell => 0,
            ShellType.NuShell => 1,
            ShellType.WSL => 2,
            ShellType.CMD => 3,
            _ => 0
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value switch
        {
            0 => ShellType.PowerShell,
            1 => ShellType.NuShell,
            2 => ShellType.WSL,
            3 => ShellType.CMD,
            _ => ShellType.PowerShell
        };
    }
}
