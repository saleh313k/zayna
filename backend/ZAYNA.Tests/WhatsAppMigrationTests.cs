using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;
using ZAYNA.Tests.Integration;

namespace ZAYNA.Tests;

public class WhatsAppMigrationTests
{
    private const string Before = "20261231000000_EmailOutbox";

    [SqlServerFact]
    public async Task Rollback_and_reapply_keep_existing_rows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var scenario = await Scenario.SeedAsync(database);
        await using var db = database.NewContext();
        var migrator = db.GetService<IMigrator>();

        var upgraded = await OtherColumnsAsync(db);
        await migrator.MigrateAsync(Before); // down: drops only WhatsApp objects
        Assert.Equal(upgraded, await OtherColumnsAsync(db));
        Assert.Equal(1, await db.Salons.CountAsync(s => s.Id == scenario.SalonId));
        await migrator.MigrateAsync();       // and up again
        Assert.Equal(1, await db.Salons.CountAsync(s => s.Id == scenario.SalonId));
        Assert.Empty(await db.WhatsAppConnections.ToListAsync());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Equal(upgraded, await OtherColumnsAsync(db));
    }

    private static Task<List<string>> OtherColumnsAsync(DbContext db) => db.Database.SqlQueryRaw<string>(
        "SELECT CONCAT(TABLE_NAME, '.', COLUMN_NAME, ' ', DATA_TYPE, ' ', IS_NULLABLE) AS Value FROM INFORMATION_SCHEMA.COLUMNS " +
        "WHERE TABLE_NAME NOT LIKE 'WhatsApp%' ORDER BY TABLE_NAME, COLUMN_NAME").ToListAsync();
}
