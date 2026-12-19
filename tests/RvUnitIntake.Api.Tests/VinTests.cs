using RvUnitIntake.Api.Domain;

namespace RvUnitIntake.Api.Tests;

public class VinTests
{
    [Theory]
    [InlineData("1FDXE45S5YHB00001", "1FDXE45S5YHB00001")]
    [InlineData("  1fdxe45s5yhb00001 ", "1FDXE45S5YHB00001")] // trimmed and upper-cased
    public void Accepts_valid_vin_and_normalizes_it(string input, string expected)
    {
        Assert.True(Vin.TryNormalize(input, out var vin, out var error));
        Assert.Equal(expected, vin);
        Assert.Null(error);
    }

    [Theory]
    [InlineData(null, "required")]
    [InlineData("   ", "required")]
    [InlineData("1FDXE45S5YHB0000", "exactly 17")]   // 16 characters
    [InlineData("1FDXE45S5YHB000011", "exactly 17")] // 18 characters
    [InlineData("1FDXE45S5YHB0000I", "excluding I, O and Q")]
    [InlineData("1FDXE45S5YHB0000O", "excluding I, O and Q")]
    [InlineData("1FDXE45S5YHB0000Q", "excluding I, O and Q")]
    [InlineData("1FDXE45S5YHB-0001", "excluding I, O and Q")]
    public void Rejects_invalid_vin_with_reason(string? input, string expectedReason)
    {
        Assert.False(Vin.TryNormalize(input, out _, out var error));
        Assert.Contains(expectedReason, error);
    }
}
