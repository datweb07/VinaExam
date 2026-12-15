using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTeacherPortalPhase1AttendanceLock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AttendanceEditWindowDays",
                table: "Tenants",
                type: "integer",
                nullable: false,
                defaultValue: 7);

            migrationBuilder.AddColumn<bool>(
                name: "NotifyParentsOnAbsence",
                table: "Tenants",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AttendanceUnlockedByAdminId",
                table: "ClassSessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AttendanceUnlockedUntil",
                table: "ClassSessions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LateEditReason",
                table: "AttendanceRecords",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AttendanceEditWindowDays",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "NotifyParentsOnAbsence",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "AttendanceUnlockedByAdminId",
                table: "ClassSessions");

            migrationBuilder.DropColumn(
                name: "AttendanceUnlockedUntil",
                table: "ClassSessions");

            migrationBuilder.DropColumn(
                name: "LateEditReason",
                table: "AttendanceRecords");
        }
    }
}
