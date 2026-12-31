using Microsoft.EntityFrameworkCore;
using Xunit;
using ZAYNA.Infrastructure.Data;

namespace ZAYNA.Tests;

/// <summary>Runs only against a real SQL Server: set ZAYNA_TEST_SQL to a connection string WITHOUT a database name.</summary>
public sealed class SqlFactAttribute : FactAttribute
{
    public SqlFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ZAYNA_TEST_SQL")))
            Skip = "Set ZAYNA_TEST_SQL to run the SQL Server tests.";
    }
}

public static class TestDb
{
    /// <summary>A throwaway database name. Never pointed at an existing one.</summary>
    public static string NewName() => "zayna_test_" + Guid.NewGuid().ToString("N");

    public static ApplicationDbContext Context(string database) => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseSqlServer($"{Environment.GetEnvironmentVariable("ZAYNA_TEST_SQL")!.TrimEnd(';')};Database={database}",
            sql => sql.MigrationsAssembly("ZAYNA.API"))
        .Options);
}
