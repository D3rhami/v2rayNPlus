namespace ServiceLib.Tests.Models;

public class CountryHintTests
{
    private static ProfileItemModel Profile(string? remarks = null, string? address = null)
    {
        return new ProfileItemModel
        {
            Remarks = remarks ?? string.Empty,
            Address = address ?? string.Empty,
        };
    }

    [Test]
    public async Task RemarksWithSeparatorDelimitedIsoTokenResolveToTheCode()
    {
        await CountryHint.FromRemarks("- DE").Should().BeEqualTo("DE");
        await CountryHint.FromRemarks("Prod - DE").Should().BeEqualTo("DE");
        await CountryHint.FromRemarks("US_Fast_Node").Should().BeEqualTo("US");
        await CountryHint.FromRemarks("Tokyo (JP) 01").Should().BeEqualTo("JP");
        await CountryHint.FromRemarks("US_").Should().BeEqualTo("US");
    }

    [Test]
    public async Task RemarksWithIsoTokenFollowedByDigitsResolveToTheCode()
    {
        await CountryHint.FromRemarks("DE01 premium").Should().BeEqualTo("DE");
        await CountryHint.FromRemarks("JP1").Should().BeEqualTo("JP");
    }

    [Test]
    public async Task RemarksRequireUppercaseTwoLetterTokens()
    {
        await CountryHint.FromRemarks("us12 node").Should().BeEqualTo(string.Empty);
        await CountryHint.FromRemarks("de node").Should().BeEqualTo(string.Empty);
    }

    [Test]
    public async Task FirstMatchingRemarkTokenWins()
    {
        await CountryHint.FromRemarks("US JP").Should().BeEqualTo("US");
        await CountryHint.FromRemarks("JP;DE").Should().BeEqualTo("JP");
    }

    [Test]
    public async Task NonIsoTwoLetterTokensAreIgnored()
    {
        await CountryHint.FromRemarks("node zz").Should().BeEqualTo(string.Empty);
        await CountryHint.FromRemarks("xk cd").Should().BeEqualTo(string.Empty);
    }

    [Test]
    public async Task AddressHostLabelFallsBackForTheCountryHint()
    {
        await CountryHint.FromAddress("de.example.com").Should().BeEqualTo("DE");
        await CountryHint.FromAddress("https://user@nl.example.com:443/path").Should().BeEqualTo("NL");
        await CountryHint.FromAddress("uk.example.com").Should().BeEqualTo(string.Empty);
        await CountryHint.FromAddress("[2606:4700::1]:443").Should().BeEqualTo(string.Empty);
    }

    [Test]
    public async Task NoHintAnywhereResolvesToEmpty()
    {
        await CountryHint.From("home lab", "192.168.1.1").Should().BeEqualTo(string.Empty);
        await CountryHint.From(null, null).Should().BeEqualTo(string.Empty);
        await CountryHint.From("", "").Should().BeEqualTo(string.Empty);
    }

    [Test]
    public async Task ProfileItemModelCountryComesOnlyFromTheDetectedValue()
    {
        await new ProfileItemModel { Remarks = "Prod - DE", Address = "nl.example.com", Country = "JP" }.Country.Should().BeEqualTo("JP");
        await Profile().Country.Should().BeEqualTo(string.Empty);
    }

    [Test]
    public async Task NormalizeAcceptsOnlyKnownUppercaseIsoCodes()
    {
        await CountryHint.Normalize("NL").Should().BeEqualTo("NL");
        await CountryHint.Normalize(" nl ").Should().BeEqualTo("NL");
        await CountryHint.Normalize("T1").Should().BeEqualTo(string.Empty);
        await CountryHint.Normalize("XX").Should().BeEqualTo(string.Empty);
        await CountryHint.Normalize("KZ1").Should().BeEqualTo(string.Empty);
        await CountryHint.Normalize("").Should().BeEqualTo(string.Empty);
        await CountryHint.Normalize(null).Should().BeEqualTo(string.Empty);
    }

    [Test]
    public async Task DistinctCountriesAreSortedUniqueAndSkipEmpty()
    {
        var items = new List<ProfileItemModel>
        {
            new() { Remarks = "US_1", Country = "US" },
            new() { Remarks = "node - DE", Country = "DE" },
            new() { Remarks = "US_2", Country = "US" },
            new() { Remarks = "plain" },
            new() { Remarks = "(JP)", Country = "JP" },
            new() { Remarks = "bogus", Country = "T1" },
        };
        var countries = CountryHint.DistinctCountries(items);
        await countries.Should().HaveCount(3);
        await countries[0].Should().BeEqualTo("DE");
        await countries[1].Should().BeEqualTo("JP");
        await countries[2].Should().BeEqualTo("US");
    }

    [Test]
    public async Task DistinctCountriesOfNoMatchingRowsIsEmpty()
    {
        var items = new List<ProfileItemModel> { Profile(remarks: "a"), Profile(remarks: "b") };
        await CountryHint.DistinctCountries(items).Should().HaveCount(0);
    }

    [Test]
    public async Task FilterPredicateMatchesEveryRowWhenNoCountryIsSelected()
    {
        await CountryHint.Matches("DE", string.Empty).Should().BeTrue();
        await CountryHint.Matches(string.Empty, string.Empty).Should().BeTrue();
        await CountryHint.Matches("US", null).Should().BeTrue();
        await CountryHint.Matches(string.Empty, null).Should().BeTrue();
    }

    [Test]
    public async Task FilterPredicateKeepsOnlyRowsOfTheSelectedCountry()
    {
        await CountryHint.Matches("DE", "DE").Should().BeTrue();
        await CountryHint.Matches("US", "DE").Should().BeFalse();
        await CountryHint.Matches(string.Empty, "DE").Should().BeFalse();
        await CountryHint.Matches("de", "DE").Should().BeTrue();
    }
}
