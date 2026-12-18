using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace CrmApi.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase2Schema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AmountPaid",
                table: "Invoices",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                table: "Invoices",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "LockedExchangeRate",
                table: "Invoices",
                type: "decimal(12,6)",
                precision: 12,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "StageId",
                table: "Deals",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EnableEmailReminders",
                table: "CompanySettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "EnableWhatsAppReminders",
                table: "CompanySettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "MetadataJson",
                table: "AuditLogs",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Currencies",
                columns: table => new
                {
                    Code = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Symbol = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    ExchangeRateToBase = table.Column<decimal>(type: "decimal(12,6)", precision: 12, scale: 6, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Currencies", x => x.Code);
                });

            migrationBuilder.CreateTable(
                name: "Payments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InvoiceId = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    PaymentDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Method = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ReferenceNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RecordedByUserId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payments", x => x.Id);
                    table.CheckConstraint("CK_Payments_Amount_Positive", "[Amount] > 0");
                    table.ForeignKey(
                        name: "FK_Payments_Invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalTable: "Invoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payments_Users_RecordedByUserId",
                        column: x => x.RecordedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PipelineStages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    OrderIndex = table.Column<int>(type: "int", nullable: false),
                    IsSystemLocked = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PipelineStages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ReminderLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EntityType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    EntityId = table.Column<int>(type: "int", nullable: false),
                    Channel = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Recipient = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReminderLogs", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "PipelineStages",
                columns: new[] { "Id", "CreatedAt", "IsSystemLocked", "Name", "OrderIndex" },
                values: new object[,]
                {
                    { 1, new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), false, "New", 1 },
                    { 2, new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), false, "Contacted", 2 },
                    { 3, new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), false, "Proposal Sent", 3 },
                    { 4, new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), true, "Won", 4 },
                    { 5, new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), true, "Lost", 5 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Deals_StageId",
                table: "Deals",
                column: "StageId");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_InvoiceId",
                table: "Payments",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_RecordedByUserId",
                table: "Payments",
                column: "RecordedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PipelineStages_Name",
                table: "PipelineStages",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReminderLogs_EntityType_EntityId",
                table: "ReminderLogs",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Deals_PipelineStages_StageId",
                table: "Deals",
                column: "StageId",
                principalTable: "PipelineStages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // ---- Phase 2 data backfill (D-01, D-02, D-03). Nothing is dropped; Deals.Stage is kept. ----
            // Stage ids 1..5 match the Phase 1 DealStage enum.
            migrationBuilder.Sql(@"UPDATE Deals SET StageId = CASE Stage
                WHEN 'New' THEN 1 WHEN 'Contacted' THEN 2 WHEN 'ProposalSent' THEN 3 WHEN 'Won' THEN 4 WHEN 'Lost' THEN 5 END
                WHERE StageId IS NULL;");
            // Base currency at rate 1 (no other rates are invented).
            migrationBuilder.Sql(@"INSERT INTO Currencies (Code, Symbol, ExchangeRateToBase, IsActive)
                SELECT TOP 1 Currency, Currency, 1.000000, 1 FROM CompanySettings;");
            migrationBuilder.Sql(@"UPDATE Invoices SET CurrencyCode = (SELECT TOP 1 Currency FROM CompanySettings), LockedExchangeRate = 1.000000
                WHERE EXISTS (SELECT 1 FROM CompanySettings);");
            migrationBuilder.Sql("UPDATE Invoices SET AmountPaid = Total WHERE Status = 'Paid';");
            // One ledger row per already-Paid invoice, so the payments sum equals AmountPaid.
            migrationBuilder.Sql(@"INSERT INTO Payments (InvoiceId, Amount, PaymentDate, Method, ReferenceNote, RecordedByUserId, CreatedAt)
                SELECT Id, Total, COALESCE(PaidDate, IssueDate), PaymentMethod, 'Migrated from Phase 1', CreatedByUserId, SYSUTCDATETIME()
                FROM Invoices WHERE Status = 'Paid' AND Total > 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Deals_PipelineStages_StageId",
                table: "Deals");

            migrationBuilder.DropTable(
                name: "Currencies");

            migrationBuilder.DropTable(
                name: "Payments");

            migrationBuilder.DropTable(
                name: "PipelineStages");

            migrationBuilder.DropTable(
                name: "ReminderLogs");

            migrationBuilder.DropIndex(
                name: "IX_Deals_StageId",
                table: "Deals");

            migrationBuilder.DropColumn(
                name: "AmountPaid",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "LockedExchangeRate",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "StageId",
                table: "Deals");

            migrationBuilder.DropColumn(
                name: "EnableEmailReminders",
                table: "CompanySettings");

            migrationBuilder.DropColumn(
                name: "EnableWhatsAppReminders",
                table: "CompanySettings");

            migrationBuilder.DropColumn(
                name: "MetadataJson",
                table: "AuditLogs");
        }
    }
}
