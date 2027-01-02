using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZAYNA.API.Migrations
{
    /// <summary>One nullable column on a WhatsApp table. Hand-written; CI checks it against the model.</summary>
    public partial class WhatsAppTokenHealth : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(name: "TokenInvalidAt", table: "WhatsAppConnections", type: "datetime2", nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "TokenInvalidAt", table: "WhatsAppConnections");
        }
    }
}
