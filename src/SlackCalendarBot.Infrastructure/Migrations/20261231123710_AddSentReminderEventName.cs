using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SlackCalendarBot.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSentReminderEventName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EventName",
                schema: "scb",
                table: "SentReminders",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EventName",
                schema: "scb",
                table: "SentReminders");
        }
    }
}
