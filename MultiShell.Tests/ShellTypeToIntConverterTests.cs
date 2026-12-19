using System.Globalization;
using MultiShell.Models;
using MultiShell.Views;
using Xunit;

namespace MultiShell.Tests;

public class ShellTypeToIntConverterTests
{
    [Theory]
    [InlineData(ShellType.PowerShell, 0)]
    [InlineData(ShellType.NuShell, 1)]
    [InlineData(ShellType.WSL, 2)]
    [InlineData(ShellType.CMD, 3)]
    public void Convert_MapsKnownShellTypesToExpectedIndices(ShellType shellType, int expectedIndex)
    {
        var result = ShellTypeToIntConverter.Instance.Convert(shellType, typeof(int), null, CultureInfo.InvariantCulture);

        Assert.Equal(expectedIndex, result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid")]
    [InlineData(99)]
    public void Convert_WithUnknownOrNullValue_DefaultsToPowerShellIndex(object? input)
    {
        var result = ShellTypeToIntConverter.Instance.Convert(input, typeof(int), null, CultureInfo.InvariantCulture);

        Assert.Equal(0, result);
    }

    [Theory]
    [InlineData(0, ShellType.PowerShell)]
    [InlineData(1, ShellType.NuShell)]
    [InlineData(2, ShellType.WSL)]
    [InlineData(3, ShellType.CMD)]
    public void ConvertBack_MapsKnownIndicesToExpectedShellTypes(int index, ShellType expectedShellType)
    {
        var result = ShellTypeToIntConverter.Instance.ConvertBack(index, typeof(ShellType), null, CultureInfo.InvariantCulture);

        Assert.Equal(expectedShellType, result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1)]
    [InlineData(42)]
    [InlineData("invalid")]
    public void ConvertBack_WithUnknownOrNullValue_DefaultsToPowerShell(object? input)
    {
        var result = ShellTypeToIntConverter.Instance.ConvertBack(input, typeof(ShellType), null, CultureInfo.InvariantCulture);

        Assert.Equal(ShellType.PowerShell, result);
    }
}
