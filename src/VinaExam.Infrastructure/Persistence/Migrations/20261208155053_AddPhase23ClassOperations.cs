using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase23ClassOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "HoldUntil",
                table: "Enrollments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StatusReason",
                table: "Enrollments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TransferredFromClassId",
                table: "Enrollments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                table: "ClassSessions",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsMakeup",
                table: "ClassSessions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "OriginalSessionId",
                table: "ClassSessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "ClassSessions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Scheduled");

            migrationBuilder.AddColumn<Guid>(
                name: "SubstituteTeacherId",
                table: "ClassSessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancellationReason",
                table: "ClassGroups",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CancelledAt",
                table: "ClassGroups",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "ClassGroups",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Active");

            migrationBuilder.CreateTable(
                name: "ContactBookEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    AuthorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Content = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    VisibleToParent = table.Column<bool>(type: "boolean", nullable: false),
                    ParentAcknowledgedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContactBookEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TenantHolidays",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    IsRecurringAnnual = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantHolidays", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContactBookEntries_TenantId_ClassGroupId_StudentId_CreatedAt",
                table: "ContactBookEntries",
                columns: new[] { "TenantId", "ClassGroupId", "StudentId", "CreatedAt" },
                descending: new[] { false, false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_ContactBookEntries_TenantId_StudentId_CreatedAt",
                table: "ContactBookEntries",
                columns: new[] { "TenantId", "StudentId", "CreatedAt" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_TenantHolidays_TenantId_Date",
                table: "TenantHolidays",
                columns: new[] { "TenantId", "Date" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContactBookEntries");

            migrationBuilder.DropTable(
                name: "TenantHolidays");

            migrationBuilder.DropColumn(
                name: "HoldUntil",
                table: "Enrollments");

            migrationBuilder.DropColumn(
                name: "StatusReason",
                table: "Enrollments");

            migrationBuilder.DropColumn(
                name: "TransferredFromClassId",
                table: "Enrollments");

            migrationBuilder.DropColumn(
                name: "CancelReason",
                table: "ClassSessions");

            migrationBuilder.DropColumn(
                name: "IsMakeup",
                table: "ClassSessions");

            migrationBuilder.DropColumn(
                name: "OriginalSessionId",
                table: "ClassSessions");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "ClassSessions");

            migrationBuilder.DropColumn(
                name: "SubstituteTeacherId",
                table: "ClassSessions");

            migrationBuilder.DropColumn(
                name: "CancellationReason",
                table: "ClassGroups");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "ClassGroups");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "ClassGroups");
        }
    }
}
