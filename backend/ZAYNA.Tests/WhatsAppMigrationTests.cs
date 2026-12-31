using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;
using ZAYNA.Core.Entities;
using ZAYNA.Core.Enums;

namespace ZAYNA.Tests;

public class WhatsAppMigrationTests
{
    private const string Before = "20261230074754_NotificationUserIndex";

    [SqlFact]
    public async Task Upgrade_and_rollback_keep_existing_rows()
    {
        var name = TestDb.NewName();
        await using var db = TestDb.Context(name);
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync(Before);
            var owner = new User { Id = Guid.NewGuid(), FullName = "Owner", Role = UserRole.Salon };
            db.Users.Add(owner);
            db.Salons.Add(new Salon { Id = Guid.NewGuid(), UserId = owner.Id, SalonName = "Existing" });
            await db.SaveChangesAsync();

            await migrator.MigrateAsync();                 // up
            Assert.Empty(await db.WhatsAppConnections.ToListAsync());
            await migrator.MigrateAsync(Before);           // down: drops only WhatsApp objects
            Assert.Equal("Existing", (await db.Salons.AsNoTracking().SingleAsync()).SalonName);
            await migrator.MigrateAsync();                 // and up again
            Assert.Single(await db.Salons.AsNoTracking().ToListAsync());
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}
