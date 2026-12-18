using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CrmApi.Migrations
{
    /// <inheritdoc />
    public partial class AddReminderLogGuard : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_ReminderLogs_EntityType_EntityId_Channel",
                table: "ReminderLogs",
                columns: new[] { "EntityType", "EntityId", "Channel" },
                unique: true,
                filter: "[EntityType] = 'LEAD_SLA'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ReminderLogs_EntityType_EntityId_Channel",
                table: "ReminderLogs");
        }
    }
}
