using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZAYNA.API.Migrations
{
    /// <inheritdoc />
    public partial class SalonClaims : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // No earlier migration created the directory table: existing installations loaded it by hand,
            // new ones do not have it at all.
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'PublicSalons') IS NULL
CREATE TABLE [PublicSalons] (
    [Id] uniqueidentifier NOT NULL CONSTRAINT [PK_PublicSalons] PRIMARY KEY,
    [Name] nvarchar(max) NULL, [Address] nvarchar(max) NULL, [Phone] nvarchar(max) NULL,
    [Website] nvarchar(max) NULL, [PlaceId] nvarchar(max) NULL, [PhotoURL] nvarchar(max) NULL,
    [OpeningHours] nvarchar(max) NULL, [Lat] float NULL, [Lng] float NULL, [Rating] float NULL,
    [Reviews] float NULL, [CreatedAt] datetime2 NOT NULL, [UpdatedAt] datetime2 NULL);");

            migrationBuilder.AddColumn<Guid>(
                name: "PublicSalonId",
                table: "Salons",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Salons_PublicSalonId",
                table: "Salons",
                column: "PublicSalonId",
                unique: true,
                filter: "[PublicSalonId] IS NOT NULL");

            migrationBuilder.CreateTable(
                name: "SalonClaims",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PublicSalonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClaimantUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClaimantName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ClaimantPhone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    BusinessName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    VerificationMethod = table.Column<int>(type: "int", nullable: false),
                    VerificationCodeHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    VerificationAttempts = table.Column<int>(type: "int", nullable: false),
                    VerifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VerifiedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DecidedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecisionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SalonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalonClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalonClaims_Users_ClaimantUserId",
                        column: x => x.ClaimantUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalonClaimAudits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClaimId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Action = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalonClaimAudits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalonClaimAudits_SalonClaims_ClaimId",
                        column: x => x.ClaimId,
                        principalTable: "SalonClaims",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SalonClaims_ClaimantUserId",
                table: "SalonClaims",
                column: "ClaimantUserId",
                unique: true,
                filter: "[Status] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_SalonClaims_PublicSalonId",
                table: "SalonClaims",
                column: "PublicSalonId",
                unique: true,
                filter: "[Status] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_SalonClaimAudits_ClaimId",
                table: "SalonClaimAudits",
                column: "ClaimId");

            // A hand-made table may lack a primary key; the application checks the listing itself, so the missing
            // constraint must not block a deployment.
            foreach (var table in new[] { "Salons", "SalonClaims" })
            {
                migrationBuilder.Sql($@"
IF EXISTS (SELECT 1 FROM sys.indexes i
           JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal > 0
           JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
           WHERE i.object_id = OBJECT_ID(N'PublicSalons') AND i.is_unique = 1 AND i.has_filter = 0
           GROUP BY i.index_id HAVING COUNT(*) = 1 AND MAX(c.name) = N'Id')
ALTER TABLE [{table}] ADD CONSTRAINT [FK_{table}_PublicSalons_PublicSalonId]
    FOREIGN KEY ([PublicSalonId]) REFERENCES [PublicSalons] ([Id]);");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "SalonClaimAudits");
            migrationBuilder.DropTable(name: "SalonClaims");
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'FK_Salons_PublicSalons_PublicSalonId') IS NOT NULL
    ALTER TABLE [Salons] DROP CONSTRAINT [FK_Salons_PublicSalons_PublicSalonId];");
            migrationBuilder.DropIndex(name: "IX_Salons_PublicSalonId", table: "Salons");
            migrationBuilder.DropColumn(name: "PublicSalonId", table: "Salons");
        }
    }
}
