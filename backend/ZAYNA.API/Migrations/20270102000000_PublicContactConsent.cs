using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZAYNA.API.Migrations
{
    /// <inheritdoc />
    public partial class PublicContactConsent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Deliberately no back-fill: consent cannot be assumed for existing salons.
            migrationBuilder.AddColumn<bool>(
                name: "ShowPhonePublicly", table: "Salons", type: "bit", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<string>(
                name: "WhatsAppNumber", table: "Salons", type: "nvarchar(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<DateTime>(
                name: "WhatsAppConfirmedAt", table: "Salons", type: "datetime2", nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "ShowPhonePublicly", table: "Salons");
            migrationBuilder.DropColumn(name: "WhatsAppNumber", table: "Salons");
            migrationBuilder.DropColumn(name: "WhatsAppConfirmedAt", table: "Salons");
        }
    }
}
