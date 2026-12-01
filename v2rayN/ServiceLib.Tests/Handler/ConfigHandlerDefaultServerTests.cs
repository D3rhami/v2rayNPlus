using ServiceLib.Tests.CoreConfig;

namespace ServiceLib.Tests.Handler;

public class ConfigHandlerDefaultServerTests
{
    private static List<ProfileItemModel> Profiles(params string[] indexIds)
    {
        return indexIds.Select(indexId => new ProfileItemModel { IndexId = indexId, ConfigType = EConfigType.VMess, Port = 443 }).ToList();
    }

    private static async Task AssertDefaultServerUnchanged(Config config, string indexId, List<ProfileItemModel> profiles)
    {
        await (await ConfigHandler.SetDefaultServer(config, profiles)).Should().BeEqualTo(0);
        await config.IndexId.Should().BeEqualTo(indexId);
    }

    [Test]
    public async Task AnEmptyIndexIdKeepsNoDefaultServer()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        config.IndexId = string.Empty;

        await AssertDefaultServerUnchanged(config, string.Empty, Profiles("pick-me"));
    }

    [Test]
    public async Task TheNoneNodeSentinelKeepsNoDefaultServer()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        config.IndexId = Global.NoneNodeId;

        await AssertDefaultServerUnchanged(config, Global.NoneNodeId, Profiles("pick-me"));
    }

    [Test]
    public async Task AnIndexIdInTheListIsKeptWithoutTouchingTheList()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        config.IndexId = "kept-node";
        var profiles = Profiles("pick-me", "kept-node");

        await AssertDefaultServerUnchanged(config, "kept-node", profiles);
        await profiles[0].IndexId.Should().BeEqualTo("pick-me");
    }

    [Test]
    public async Task AnIndexIdInTheListIsKeptWhenTheProfileHasNoPort()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        config.IndexId = "kept-node";
        List<ProfileItemModel> profiles = [new() { IndexId = "kept-node", ConfigType = EConfigType.PolicyGroup, Port = 0 }];

        await AssertDefaultServerUnchanged(config, "kept-node", profiles);
    }

    [Test]
    public async Task AnEmptyIndexIdGetsNoDefaultServer()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        config.IndexId = string.Empty;

        await (await ConfigHandler.GetDefaultServer(config)).Should().BeNull();
        await config.IndexId.Should().BeEqualTo(string.Empty);
    }

    [Test]
    public async Task TheNoneNodeSentinelGetsNoDefaultServer()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        config.IndexId = Global.NoneNodeId;

        await (await ConfigHandler.GetDefaultServer(config)).Should().BeNull();
        await config.IndexId.Should().BeEqualTo(Global.NoneNodeId);
    }
}
