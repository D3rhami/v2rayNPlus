using System.Globalization;

namespace ServiceLib.Tests.Common;

public class UtilsHumanFyTests
{
    [Before(Class)]
    public static void ForceInvariantCulture()
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
    }

    [Test]
    [Arguments(0L, "0.0 B")]
    [Arguments(-5L, "-5.0 B")]
    [Arguments(1L, "1.0 B")]
    [Arguments(1023L, "1023.0 B")]
    [Arguments(1024L, "1.0 KB")]
    [Arguments(1536L, "1.5 KB")]
    [Arguments(1048575L, "1024.0 KB")]
    [Arguments(1048576L, "1.0 MB")]
    [Arguments(1073741824L, "1.0 GB")]
    [Arguments(1099511627776L, "1.0 TB")]
    [Arguments(562949953421312L, "512.0 TB")]
    [Arguments(1125899906842624L, "1.0 PB")]
    [Arguments(1152921504606846976L, "1024.0 PB")]
    public async Task AmountsAreHumanizedByPowersOf1024(long amount, string expected)
    {
        await Utils.HumanFy(amount).Should().BeEqualTo(expected);
    }
}
