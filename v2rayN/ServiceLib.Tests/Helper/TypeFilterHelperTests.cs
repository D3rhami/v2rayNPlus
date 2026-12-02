using ServiceLib.Enums;
using ServiceLib.Helper;
using ServiceLib.Models.Dto;

namespace ServiceLib.Tests.Helper;

public class TypeFilterHelperTests
{
    private static ProfileItemModel Item(EConfigType type)
    {
        return new ProfileItemModel { ConfigType = type, Remarks = type.ToString() };
    }

    [Test]
    public async Task DistinctTypesAreSortedAndUnique()
    {
        var items = new[] { Item(EConfigType.VMess), Item(EConfigType.VLESS), Item(EConfigType.VMess), Item(EConfigType.Trojan) };
        await TypeFilterHelper.DistinctTypes(items).Should().BeEquivalentTo(["Trojan", "VLESS", "VMess"]);
    }

    [Test]
    public async Task EmptyCheckedSetMatchesEverything()
    {
        await TypeFilterHelper.Matches(EConfigType.VMess.ToString(), new HashSet<string>()).Should().BeTrue();
        await TypeFilterHelper.Matches("", new HashSet<string>()).Should().BeTrue();
        await TypeFilterHelper.Matches(null, new HashSet<string>()).Should().BeTrue();
    }

    [Test]
    public async Task CheckedSetMatchesOnlyThoseTypes()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "vless" };
        await TypeFilterHelper.Matches(EConfigType.VLESS.ToString(), set).Should().BeTrue();
        await TypeFilterHelper.Matches(EConfigType.VMess.ToString(), set).Should().BeFalse();
        await TypeFilterHelper.Matches("", set).Should().BeFalse();
        await TypeFilterHelper.Matches(null, set).Should().BeFalse();
    }
}
