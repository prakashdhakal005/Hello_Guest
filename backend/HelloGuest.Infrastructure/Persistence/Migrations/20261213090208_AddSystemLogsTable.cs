using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HelloGuest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSystemLogsTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "system_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    timestamp_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    level = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    message = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    exception = table.Column<string>(type: "text", nullable: true),
                    source_context = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    event_name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    trace_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    restaurant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    request_path = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    status_code = table.Column<int>(type: "integer", nullable: true),
                    properties_json = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_system_logs", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_system_logs_level_timestamp_utc",
                table: "system_logs",
                columns: new[] { "level", "timestamp_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_system_logs_restaurant_id_timestamp_utc",
                table: "system_logs",
                columns: new[] { "restaurant_id", "timestamp_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_system_logs_timestamp_utc",
                table: "system_logs",
                column: "timestamp_utc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "system_logs");
        }
    }
}
