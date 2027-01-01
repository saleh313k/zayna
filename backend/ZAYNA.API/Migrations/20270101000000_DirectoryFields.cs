using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZAYNA.API.Migrations
{
    /// <inheritdoc />
    public partial class DirectoryFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The directory table may have been loaded by hand and already carry some of these columns.
            foreach (var column in new[] { "NameAr", "City", "CityAr" })
            {
                migrationBuilder.Sql($@"
IF COL_LENGTH(N'PublicSalons', N'{column}') IS NULL
    ALTER TABLE [PublicSalons] ADD [{column}] nvarchar(max) NULL;");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Left in place on purpose: the columns may hold data that existed before this migration.
        }
    }
}
