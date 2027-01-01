using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Datily.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonalRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "personal_records",
                columns: table => new
                {
                    distance_key = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    distance_meters = table.Column<double>(type: "double precision", nullable: false),
                    time_seconds = table.Column<int>(type: "integer", nullable: false),
                    recorded_date = table.Column<DateOnly>(type: "date", nullable: true),
                    activity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_personal_records", x => x.distance_key);
                    table.CheckConstraint("ck_personal_records_distance_positive", "distance_meters > 0");
                    table.CheckConstraint("ck_personal_records_time_positive", "time_seconds > 0");
                    table.ForeignKey(
                        name: "FK_personal_records_activities_activity_id",
                        column: x => x.activity_id,
                        principalTable: "activities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_personal_records_activity_id",
                table: "personal_records",
                column: "activity_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "personal_records");
        }
    }
}
