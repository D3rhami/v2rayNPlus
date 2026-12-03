namespace ServiceLib.Tests.Models;

public class SemanticVersionTests
{
    [Test]
    [Arguments("7.24.9-P1", "7.24.9")] // a PattN revision ranks above the bare upstream version
    [Arguments("7.24.9-P2", "7.24.9-P1")] // revisions compare numerically...
    [Arguments("7.24.9-P10", "7.24.9-P9")] // ...not lexically
    [Arguments("7.24.10", "7.24.9-P3")] // the upstream part still dominates
    [Arguments("7.24.9-P1", "7.24.9-beta.1")] // a PattN revision beats a real pre-release
    [Arguments("1.14.0", "1.14.0-beta.1")] // plain semver pre-release ordering is untouched
    public async Task CompareTo_ShouldOrderPattNRevisions(string greater, string lesser)
    {
        var greaterVersion = new SemanticVersion(greater);
        var lesserVersion = new SemanticVersion(lesser);

        await (greaterVersion > lesserVersion).Should().BeTrue();
        await (lesserVersion >= greaterVersion).Should().BeFalse();
    }

    [Test]
    public async Task ToStandardVersionString_ShouldKeepPattNRevision()
    {
        var version = new SemanticVersion("v7.24.9-P2");

        await version.ToStandardVersionString("v").Should().BeEqualTo("v7.24.9-P2");
        await version.Equals(new SemanticVersion("7.24.9-P2")).Should().BeTrue();
    }

    [Test]
    [Arguments("0.0.1.03", "0.0.1.02")]
    [Arguments("0.0.2.01", "0.0.1.99")]
    [Arguments("0.0.1.02", "0.0.1")]
    public async Task FourSegmentVersions_CompareByTheFourthSegment(string greater, string lesser)
    {
        var greaterVersion = new SemanticVersion(greater);
        var lesserVersion = new SemanticVersion(lesser);

        await (greaterVersion > lesserVersion).Should().BeTrue();
        await (greaterVersion.Equals(new SemanticVersion(lesser))).Should().BeFalse();
    }

    [Test]
    public async Task EqualFourSegmentVersions_AreEqualAndNotNewer()
    {
        var remote = new SemanticVersion("0.0.1.02");
        var installed = new SemanticVersion("0.0.1.02");

        await (remote <= installed).Should().BeTrue();
        await (remote > installed).Should().BeFalse();
        await remote.Equals(installed).Should().BeTrue();
    }

    [Test]
    public async Task ToStandardVersionString_ShowsTheFourthSegmentOnlyWhenPresent()
    {
        await new SemanticVersion("0.0.2.03").ToStandardVersionString("v").Should().BeEqualTo("v0.0.2.3");
        await new SemanticVersion("7.24.9").ToStandardVersionString("v").Should().BeEqualTo("v7.24.9");
    }

    [Test]
    public async Task ToString_KeepsTheOriginalTagText()
    {
        await new SemanticVersion("0.0.2.03").ToString().Should().BeEqualTo("0.0.2.03");
    }
}
