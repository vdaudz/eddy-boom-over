using EddyBoomOver.Core.Progress;

namespace EddyBoomOver.Core.Tests.Progress;

public class DeathGagsTests
{
    public static TheoryData<DeathCause> Causes => new(Enum.GetValues<DeathCause>());

    [Theory]
    [MemberData(nameof(Causes))]
    public void DR07_Every_cause_has_gag_lines(DeathCause cause)
    {
        var lines = DeathGags.For(cause);
        Assert.NotEmpty(lines);
        Assert.All(lines, l => Assert.False(string.IsNullOrWhiteSpace(l)));
        Assert.Contains(DeathGags.Pick(cause, -12345), lines);
    }
}
