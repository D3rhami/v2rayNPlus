namespace ServiceLib.Tests.Manager;

public class ProfileExItemCountryMigrationTests
{
    private static (SQLiteConnection Db, string Directory) OpenOnOldSchema()
    {
        var directory = Path.Combine(Path.GetTempPath(), "v2np-country-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var db = new SQLiteConnection(Path.Combine(directory, "guiNDB.db"));
        db.Execute("""
            create table ProfileExItem (
                IndexId varchar primary key not null,
                Delay integer,
                Speed float,
                Sort integer,
                Message varchar,
                IpInfo varchar
            )
            """);
        db.Execute("insert into ProfileExItem (IndexId, Delay, Speed, Sort, Message, IpInfo) values (?, ?, ?, ?, ?, ?)",
            "old-1", 120, 5.5, 10, "completed", "none");
        db.Execute("insert into ProfileExItem (IndexId, Delay, Speed, Sort, Message, IpInfo) values (?, ?, ?, ?, ?, ?)",
            "old-2", -1, 0, 20, null, null);
        return (db, directory);
    }

    private static int ColumnCount(SQLiteConnection db, string name)
    {
        return db.ExecuteScalar<int>("select count(*) from pragma_table_info('ProfileExItem') where name = ?", name);
    }

    [Test]
    public async Task CreateTableAddsTheCountryColumnAndKeepsEveryRow()
    {
        var (db, directory) = OpenOnOldSchema();
        try
        {
            await ColumnCount(db, "Country").Should().BeEqualTo(0);

            var result = db.CreateTable<ProfileExItem>();

            await result.Should().BeEqualTo(CreateTableResult.Migrated);
            await ColumnCount(db, "Country").Should().BeEqualTo(1);
            var rows = db.Table<ProfileExItem>().ToList();
            await rows.Count.Should().BeEqualTo(2);
            await rows.All(t => t.Country == null).Should().BeTrue();
            await rows.First(t => t.IndexId == "old-1").Delay.Should().BeEqualTo(120);
        }
        finally
        {
            db.Close();
            Directory.Delete(directory, true);
        }
    }

    [Test]
    public async Task CreateTableOnAMigratedDatabaseChangesNothingAndKeepsTheCountryValues()
    {
        var (db, directory) = OpenOnOldSchema();
        try
        {
            db.CreateTable<ProfileExItem>();
            db.Execute("update ProfileExItem set Country = ? where IndexId = ?", "NL", "old-1");

            var result = db.CreateTable<ProfileExItem>();

            await result.Should().BeEqualTo(CreateTableResult.Migrated);
            await db.Table<ProfileExItem>().First(t => t.IndexId == "old-1").Country.Should().BeEqualTo("NL");
        }
        finally
        {
            db.Close();
            Directory.Delete(directory, true);
        }
    }

    [Test]
    public async Task SaveAndReloadKeepsTheStoredCountry()
    {
        var (db, directory) = OpenOnOldSchema();
        try
        {
            db.CreateTable<ProfileExItem>();
            var item = db.Table<ProfileExItem>().First(t => t.IndexId == "old-1");
            item.Country = "DE";
            db.InsertOrReplace(item);

            var reloaded = db.Table<ProfileExItem>().First(t => t.IndexId == "old-1");

            await reloaded.Country.Should().BeEqualTo("DE");
        }
        finally
        {
            db.Close();
            Directory.Delete(directory, true);
        }
    }
}
