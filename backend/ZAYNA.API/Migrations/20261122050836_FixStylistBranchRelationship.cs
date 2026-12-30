using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZAYNA.API.Migrations
{
    /// <inheritdoc />
    public partial class FixStylistBranchRelationship : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Stylists_Branches_BranchId1",
                table: "Stylists");

            migrationBuilder.DropIndex(
                name: "IX_Stylists_BranchId1",
                table: "Stylists");

            migrationBuilder.DropColumn(
                name: "BranchId1",
                table: "Stylists");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BranchId1",
                table: "Stylists",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Stylists_BranchId1",
                table: "Stylists",
                column: "BranchId1");

            migrationBuilder.AddForeignKey(
                name: "FK_Stylists_Branches_BranchId1",
                table: "Stylists",
                column: "BranchId1",
                principalTable: "Branches",
                principalColumn: "Id");
        }
    }
}
