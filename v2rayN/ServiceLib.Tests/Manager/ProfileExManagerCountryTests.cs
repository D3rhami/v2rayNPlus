namespace ServiceLib.Tests.Manager;

public class ProfileExManagerCountryTests
{
    [Test]
    public async Task SetTestCountryStoresAValidCode()
    {
        SQLiteHelper.Instance.CreateTable<ProfileExItem>();
        var manager = new ProfileExManager();
        var id = Guid.NewGuid().ToString("N");
        try
        {
            manager.SetTestCountry(id, "nl");

            var saved = (await manager.GetProfileExs()).First(t => t.IndexId == id);
            await saved.Country.Should().BeEqualTo("NL");
        }
        finally
        {
            await manager.SaveTo();
            await SQLiteHelper.Instance.TableAsync<ProfileExItem>()
                .Where(t => t.IndexId == id).DeleteAsync();
        }
    }

    [Test]
    [Arguments("T1")]
    [Arguments("XX")]
    [Arguments("")]
    [Arguments("unknown")]
    public async Task SetTestCountryIgnoresValuesThatAreNotIsoCodes(string value)
    {
        SQLiteHelper.Instance.CreateTable<ProfileExItem>();
        var manager = new ProfileExManager();
        var id = Guid.NewGuid().ToString("N");
        manager.SetTestCountry(id, value);

        var stored = (await manager.GetProfileExs()).Where(t => t.IndexId == id).ToList();
        await stored.Count.Should().BeEqualTo(0);
    }

    [Test]
    public async Task TheLatestValidCountryReplacesTheEarlierOne()
    {
        SQLiteHelper.Instance.CreateTable<ProfileExItem>();
        var manager = new ProfileExManager();
        var id = Guid.NewGuid().ToString("N");
        try
        {
            manager.SetTestCountry(id, "US");
            manager.SetTestCountry(id, "SG");

            var saved = (await manager.GetProfileExs()).First(t => t.IndexId == id);
            await saved.Country.Should().BeEqualTo("SG");
        }
        finally
        {
            await manager.SaveTo();
            await SQLiteHelper.Instance.TableAsync<ProfileExItem>()
                .Where(t => t.IndexId == id).DeleteAsync();
        }
    }
}
