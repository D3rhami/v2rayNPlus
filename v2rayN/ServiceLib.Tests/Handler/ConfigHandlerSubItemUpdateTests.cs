using ServiceLib.Tests.CoreConfig;

namespace ServiceLib.Tests.Handler;

[NotInParallel]
public class ConfigHandlerSubItemUpdateTests
{
    private static string NewId() => $"subupd-{Guid.NewGuid():N}";

    [Test]
    public async Task AddSubItem_UpdatesAnExistingSub_PreservesEveryFieldIncludingDeduplicate()
    {
        SQLiteHelper.Instance.CreateTable<SubItem>();
        var config = CoreConfigTestFactory.CreateConfig();
        var id = NewId();
        await SQLiteHelper.Instance.ReplaceAsync(new SubItem
        {
            Id = id,
            Remarks = "before",
            Url = "http://127.0.0.1/a",
            Enabled = true,
            AutoUpdateInterval = 30,
            Sort = 3,
            DeduplicateAfterUpdate = true,
        });

        var changed = new SubItem
        {
            Id = id,
            Remarks = "after",
            Url = "http://127.0.0.1/b",
            Enabled = false,
            AutoUpdateInterval = 60,
            Sort = 3,
            DeduplicateAfterUpdate = false,
        };

        var saved = await ConfigHandler.AddSubItem(config, changed);
        var stored = await SQLiteHelper.Instance.TableAsync<SubItem>()
            .Where(t => t.Id == id).FirstAsync();

        await saved.Should().BeEqualTo(0);
        await stored.Remarks.Should().BeEqualTo("after");
        await stored.Url.Should().BeEqualTo("http://127.0.0.1/b");
        await stored.Enabled.Should().BeFalse();
        await stored.AutoUpdateInterval.Should().BeEqualTo(60);
        await stored.DeduplicateAfterUpdate.Should().BeFalse();
    }

    [Test]
    public async Task AddSubItem_NewSubDefaultsDeduplicateOn()
    {
        SQLiteHelper.Instance.CreateTable<SubItem>();
        var config = CoreConfigTestFactory.CreateConfig();
        var created = new SubItem
        {
            Id = string.Empty,
            Remarks = "fresh",
            Url = "http://127.0.0.1/fresh",
        };

        await ConfigHandler.AddSubItem(config, created);

        var stored = await SQLiteHelper.Instance.TableAsync<SubItem>()
            .Where(t => t.Url == "http://127.0.0.1/fresh").FirstAsync();
        await stored.DeduplicateAfterUpdate.Should().BeTrue();
    }
}
