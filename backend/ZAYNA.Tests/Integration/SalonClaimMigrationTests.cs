using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;
using ZAYNA.Infrastructure.Data;

namespace ZAYNA.Tests.Integration
{
    public class SalonClaimMigrationTests
    {
        private const string Before = "20261231000000_EmailOutbox";

        private static async Task<int> ScalarAsync(string connectionString, string sql)
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            await using var command = new SqlCommand(sql, connection);
            return Convert.ToInt32(await command.ExecuteScalarAsync());
        }

        private const string DirectoryKeys =
            "SELECT COUNT(*) FROM sys.foreign_keys WHERE name LIKE 'FK_%_PublicSalons_PublicSalonId'";

        [SqlServerFact]
        public async Task A_new_database_gets_the_directory_table_and_its_keys()
        {
            await using var db = await TestDatabase.CreateAsync();

            Assert.Equal(2, await ScalarAsync(db.ConnectionString, DirectoryKeys));
            await using var context = db.NewContext();
            Assert.Equal(0, await context.PublicSalons.CountAsync());
        }

        // An existing installation may have loaded the directory by hand, without a primary key.
        [SqlServerFact]
        public async Task A_hand_made_directory_table_without_a_key_keeps_its_rows_and_does_not_block_the_upgrade()
        {
            await using var db = await TestDatabase.CreateAsync();
            await using (var context = db.NewContext())
            {
                var migrator = context.GetService<IMigrator>();
                await migrator.MigrateAsync(Before);
                // The roll-back leaves the directory table in place: replace it with a bare one.
                await context.Database.ExecuteSqlRawAsync(
                    "DROP TABLE [PublicSalons]; SELECT NEWID() AS [Id], CAST(N'Old listing' AS nvarchar(max)) AS [Name] INTO [PublicSalons];");
                await migrator.MigrateAsync();
            }

            Assert.Equal(0, await ScalarAsync(db.ConnectionString, DirectoryKeys));
            Assert.Equal(1, await ScalarAsync(db.ConnectionString, "SELECT COUNT(*) FROM [PublicSalons]"));
        }
    }
}
