using ServiceLib.Services.Unblock;

namespace ServiceLib.Tests.Services;

public class UnblockCountryLockTests
{
    [Test]
    [Arguments("CN", true)]
    [Arguments("CU", true)]
    [Arguments("HK", true)]
    [Arguments("MO", true)]
    [Arguments("IR", true)]
    [Arguments("KP", true)]
    [Arguments("RU", true)]
    [Arguments("SY", true)]
    [Arguments("BY", true)]
    [Arguments("VE", true)]
    [Arguments("US", false)]
    [Arguments("DE", false)]
    [Arguments("JP", false)]
    [Arguments("cn", true)]
    [Arguments("hk", true)]
    [Arguments("ru", true)]
    [Arguments("us", false)]
    public async Task GeminiLocksFollowTheCountryList(string iso, bool expected)
    {
        await CountryLockLists.IsGeminiLocked(iso).Should().BeEqualTo(expected);
    }

    [Test]
    [Arguments("CN", true)]
    [Arguments("CU", true)]
    [Arguments("IR", true)]
    [Arguments("KP", true)]
    [Arguments("RU", true)]
    [Arguments("SY", true)]
    [Arguments("BY", true)]
    [Arguments("VE", true)]
    [Arguments("US", false)]
    [Arguments("HK", false)]
    [Arguments("MO", false)]
    [Arguments("ru", true)]
    [Arguments("cn", true)]
    [Arguments("us", false)]
    public async Task ChatGptLocksFollowTheCountryList(string iso, bool expected)
    {
        await CountryLockLists.IsChatGptLocked(iso).Should().BeEqualTo(expected);
    }

    [Test]
    public async Task MissingCountriesAreNeverLocked()
    {
        await CountryLockLists.IsGeminiLocked(null).Should().BeFalse();
        await CountryLockLists.IsChatGptLocked(null).Should().BeFalse();
        await CountryLockLists.IsGeminiLocked(string.Empty).Should().BeFalse();
        await CountryLockLists.IsChatGptLocked(string.Empty).Should().BeFalse();
    }
}
