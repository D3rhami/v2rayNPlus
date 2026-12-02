using ServiceLib.Tests.CoreConfig;

namespace ServiceLib.Tests.Handler;

[NotInParallel]
public class ConfigHandlerSubDeduplicateTests
{
    private static ProfileItem Node(string indexId, string remarks, string address = "example.com", int port = 443,
        string? password = null)
    {
        var node = new ProfileItem
        {
            IndexId = indexId,
            ConfigType = EConfigType.VMess,
            Remarks = remarks,
            Address = address,
            Port = port,
            Password = password ?? Guid.NewGuid().ToString(),
            Network = nameof(ETransport.raw),
            StreamSecurity = string.Empty,
            Subid = string.Empty,
        };
        node.SetProtocolExtra(node.GetProtocolExtra() with { AlterId = "0", VmessSecurity = Global.DefaultSecurity, });
        return node;
    }

    private static string NewId() => $"dedup-{Guid.NewGuid():N}";

    private static async Task<string> CreateSubAsync(bool deduplicate = true)
    {
        SQLiteHelper.Instance.CreateTable<SubItem>();
        SQLiteHelper.Instance.CreateTable<ProfileItem>();
        var subId = NewId();
        await SQLiteHelper.Instance.ReplaceAsync(new SubItem
        {
            Id = subId,
            Remarks = "dedup-sub",
            Url = "http://127.0.0.1/sub",
            DeduplicateAfterUpdate = deduplicate,
        });
        return subId;
    }

    private static async Task InsertAsync(string subId, params ProfileItem[] nodes)
    {
        foreach (var node in nodes)
        {
            node.Subid = subId;
            node.IsSub = true;
            await SQLiteHelper.Instance.InsertAsync(node);
        }
    }

    [Test]
    public async Task NewSubItem_DeduplicatesByDefault()
    {
        await new SubItem().DeduplicateAfterUpdate.Should().BeTrue();
    }

    [Test]
    public async Task SameAddressPortUuidWithDifferentRemarks_IsDuplicate()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        var subId = await CreateSubAsync();
        var password = NewId();
        var first = Node(NewId(), "alpha", password: password);
        var second = Node(NewId(), "beta", password: password);
        await InsertAsync(subId, first, second);

        var removed = await ConfigHandler.RemoveDuplicateServersInSub(config, subId);
        var remaining = await AppManager.Instance.ProfileItems(subId) ?? [];

        await removed.Should().BeEqualTo(1);
        await remaining.Should().HaveCount(1);
        await remaining.Single().IndexId.Should().BeEqualTo(first.IndexId);
    }

    [Test]
    public async Task DifferentPort_IsNotDuplicate()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        var subId = await CreateSubAsync();
        var password = NewId();
        var first = Node(NewId(), "alpha", password: password);
        var second = Node(NewId(), "beta", port: 8443, password: password);
        await InsertAsync(subId, first, second);

        var removed = await ConfigHandler.RemoveDuplicateServersInSub(config, subId);
        var remaining = await AppManager.Instance.ProfileItems(subId) ?? [];

        await removed.Should().BeEqualTo(0);
        await remaining.Should().HaveCount(2);
    }

    [Test]
    public async Task DifferentUuid_IsNotDuplicate()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        var subId = await CreateSubAsync();
        var first = Node(NewId(), "alpha");
        var second = Node(NewId(), "beta", password: first.Password);
        var third = Node(NewId(), "gamma", password: first.Password);
        third.Password = $"{first.Password}-x";
        await InsertAsync(subId, first, second, third);

        var removed = await ConfigHandler.RemoveDuplicateServersInSub(config, subId);
        var remaining = await AppManager.Instance.ProfileItems(subId) ?? [];

        await removed.Should().BeEqualTo(1);
        await remaining.Should().HaveCount(2);
        await remaining.Any(item => item.IndexId == first.IndexId).Should().BeTrue();
        await remaining.Any(item => item.IndexId == third.IndexId).Should().BeTrue();
    }

    [Test]
    public async Task FirstOccurrenceIsKeptAndLaterDuplicatesAreRemoved()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        var subId = await CreateSubAsync();
        var password = NewId();
        var first = Node(NewId(), "alpha", password: password);
        var second = Node(NewId(), "beta", password: password);
        var third = Node(NewId(), "gamma", password: password);
        await InsertAsync(subId, first, second, third);

        var removed = await ConfigHandler.RemoveDuplicateServersInSub(config, subId);
        var remaining = await AppManager.Instance.ProfileItems(subId) ?? [];

        await removed.Should().BeEqualTo(2);
        await remaining.Should().HaveCount(1);
        await remaining.Single().IndexId.Should().BeEqualTo(first.IndexId);
    }

    [Test]
    public async Task ActiveRowIsKeptAndEarlierDuplicateIsRemoved()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        var subId = await CreateSubAsync();
        var password = NewId();
        var first = Node(NewId(), "alpha", password: password);
        var active = Node(NewId(), "beta", password: password);
        await InsertAsync(subId, first, active);
        config.IndexId = active.IndexId;

        var removed = await ConfigHandler.RemoveDuplicateServersInSub(config, subId);
        var remaining = await AppManager.Instance.ProfileItems(subId) ?? [];

        await removed.Should().BeEqualTo(1);
        await remaining.Should().HaveCount(1);
        await remaining.Single().IndexId.Should().BeEqualTo(active.IndexId);
    }

    [Test]
    public async Task ActiveRowAsFirstOccurrenceIsKept()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        var subId = await CreateSubAsync();
        var password = NewId();
        var active = Node(NewId(), "alpha", password: password);
        var second = Node(NewId(), "beta", password: password);
        await InsertAsync(subId, active, second);
        config.IndexId = active.IndexId;

        var removed = await ConfigHandler.RemoveDuplicateServersInSub(config, subId);
        var remaining = await AppManager.Instance.ProfileItems(subId) ?? [];

        await removed.Should().BeEqualTo(1);
        await remaining.Should().HaveCount(1);
        await remaining.Single().IndexId.Should().BeEqualTo(active.IndexId);
    }

    [Test]
    public async Task OtherGroupsAreUntouched()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        var subId = await CreateSubAsync();
        var otherSubId = await CreateSubAsync();
        var password = NewId();
        var first = Node(NewId(), "alpha", password: password);
        var second = Node(NewId(), "beta", password: password);
        var otherFirst = Node(NewId(), "alpha", password: password);
        var otherSecond = Node(NewId(), "beta", password: password);
        await InsertAsync(subId, first, second);
        await InsertAsync(otherSubId, otherFirst, otherSecond);

        var removed = await ConfigHandler.RemoveDuplicateServersInSub(config, subId);
        var remaining = await AppManager.Instance.ProfileItems(subId) ?? [];
        var otherRemaining = await AppManager.Instance.ProfileItems(otherSubId) ?? [];

        await removed.Should().BeEqualTo(1);
        await remaining.Should().HaveCount(1);
        await remaining.Single().IndexId.Should().BeEqualTo(first.IndexId);
        await otherRemaining.Should().HaveCount(2);
    }

    [Test]
    public async Task FlagOff_NoRemoval()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        var subId = await CreateSubAsync(deduplicate: false);
        var password = NewId();
        var first = Node(NewId(), "alpha", password: password);
        var second = Node(NewId(), "beta", password: password);
        await InsertAsync(subId, first, second);

        var removed = await ConfigHandler.RemoveDuplicateServersInSub(config, subId);
        var remaining = await AppManager.Instance.ProfileItems(subId) ?? [];

        await removed.Should().BeEqualTo(0);
        await remaining.Should().HaveCount(2);
    }

    [Test]
    public async Task UnknownSubId_NoRemoval()
    {
        var config = CoreConfigTestFactory.CreateConfig();

        var removed = await ConfigHandler.RemoveDuplicateServersInSub(config, NewId());

        await removed.Should().BeEqualTo(0);
    }
}
