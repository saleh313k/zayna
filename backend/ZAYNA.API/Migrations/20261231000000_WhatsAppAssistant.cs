using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZAYNA.API.Migrations
{
    /// <summary>Adds three WhatsApp tables; changes nothing existing. Hand-written: verify with `dotnet ef migrations add Check`.</summary>
    public partial class WhatsAppAssistant : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WhatsAppConnections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AllowBooking = table.Column<bool>(type: "bit", nullable: false),
                    AllowCancel = table.Column<bool>(type: "bit", nullable: false),
                    AllowReschedule = table.Column<bool>(type: "bit", nullable: false),
                    AssistantEnabled = table.Column<bool>(type: "bit", nullable: false),
                    BusinessInfo = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ConnectedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CustomInstructions = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    DisplayPhoneNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    EncryptedAccessToken = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Language = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    PhoneNumberId = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SalonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    VerifiedName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    WabaId = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WhatsAppConnections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WhatsAppConnections_Salons_SalonId",
                        column: x => x.SalonId,
                        principalTable: "Salons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(name: "IX_WhatsAppConnections_PhoneNumberId", table: "WhatsAppConnections", column: "PhoneNumberId", unique: true, filter: "[Status] = 1");

            migrationBuilder.CreateIndex(name: "IX_WhatsAppConnections_SalonId", table: "WhatsAppConnections", column: "SalonId", unique: true);

            migrationBuilder.CreateTable(
                name: "WhatsAppConversations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContactKey = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ContactName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Language = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    LastInboundAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastMessageAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Mode = table.Column<int>(type: "int", nullable: false),
                    PendingActionJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PhoneNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    SalonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnreadCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WhatsAppConversations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WhatsAppConversations_Salons_SalonId",
                        column: x => x.SalonId,
                        principalTable: "Salons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(name: "IX_WhatsAppConversations_SalonId_ContactKey", table: "WhatsAppConversations", columns: new[] { "SalonId", "ContactKey" }, unique: true);

            migrationBuilder.CreateIndex(name: "IX_WhatsAppConversations_SalonId_LastMessageAt", table: "WhatsAppConversations", columns: new[] { "SalonId", "LastMessageAt" });

            migrationBuilder.CreateTable(
                name: "WhatsAppMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Author = table.Column<int>(type: "int", nullable: false),
                    BookingEvent = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Error = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ProcessedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReplyId = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    SalonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    WamId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WhatsAppMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WhatsAppMessages_WhatsAppConversations_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "WhatsAppConversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(name: "IX_WhatsAppMessages_ConversationId_CreatedAt", table: "WhatsAppMessages", columns: new[] { "ConversationId", "CreatedAt" });

            migrationBuilder.CreateIndex(name: "IX_WhatsAppMessages_ProcessedAt_Author", table: "WhatsAppMessages", columns: new[] { "ProcessedAt", "Author" });

            migrationBuilder.CreateIndex(name: "IX_WhatsAppMessages_SalonId_CreatedAt", table: "WhatsAppMessages", columns: new[] { "SalonId", "CreatedAt" });

            migrationBuilder.CreateIndex(name: "IX_WhatsAppMessages_WamId", table: "WhatsAppMessages", column: "WamId", unique: true, filter: "[WamId] IS NOT NULL");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "WhatsAppMessages");
            migrationBuilder.DropTable(name: "WhatsAppConversations");
            migrationBuilder.DropTable(name: "WhatsAppConnections");
        }
    }
}
