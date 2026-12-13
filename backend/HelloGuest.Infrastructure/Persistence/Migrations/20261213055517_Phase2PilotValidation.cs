using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HelloGuest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase2PilotValidation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "staff_feedbacks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    restaurant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    submitted_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    overall_rating = table.Column<int>(type: "integer", nullable: false),
                    ease_of_use_rating = table.Column<int>(type: "integer", nullable: true),
                    comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    submitted_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_staff_feedbacks", x => x.id);
                    table.ForeignKey(
                        name: "fk_staff_feedbacks_branches_branch_id",
                        column: x => x.branch_id,
                        principalTable: "branches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_staff_feedbacks_restaurants_restaurant_id",
                        column: x => x.restaurant_id,
                        principalTable: "restaurants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_staff_feedbacks_branch_id",
                table: "staff_feedbacks",
                column: "branch_id");

            migrationBuilder.CreateIndex(
                name: "ix_staff_feedbacks_restaurant_id_submitted_at_utc",
                table: "staff_feedbacks",
                columns: new[] { "restaurant_id", "submitted_at_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "staff_feedbacks");
        }
    }
}
