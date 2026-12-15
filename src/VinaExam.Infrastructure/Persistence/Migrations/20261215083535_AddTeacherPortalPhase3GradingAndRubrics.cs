using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTeacherPortalPhase3GradingAndRubrics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsGradePublished",
                table: "AssignmentSubmissions",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LatePenaltyApplied",
                table: "AssignmentSubmissions",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "RubricScoresJson",
                table: "AssignmentSubmissions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AllowResubmission",
                table: "Assignments",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "GradeReleasePolicy",
                table: "Assignments",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Immediate");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "GradesPublishedAt",
                table: "Assignments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LatePenaltyPercentPerDay",
                table: "Assignments",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "RubricId",
                table: "Assignments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CommentBankEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Content = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Category = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TagsCsv = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    OwnerTeacherId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsSharedWithTenant = table.Column<bool>(type: "boolean", nullable: false),
                    UsageCount = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommentBankEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GradeChangeLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    ExamId = table.Column<Guid>(type: "uuid", nullable: true),
                    OldScore = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                    NewScore = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    MaxScore = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ChangedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    WasPublishedAtChange = table.Column<bool>(type: "boolean", nullable: false),
                    ChangedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GradeChangeLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GradingRubrics",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    SubjectId = table.Column<Guid>(type: "uuid", nullable: true),
                    MaxTotalPoints = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    CriteriaJson = table.Column<string>(type: "text", nullable: false),
                    CreatedByTeacherId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsSharedWithTenant = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GradingRubrics", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CommentBankEntries_TenantId_IsSharedWithTenant",
                table: "CommentBankEntries",
                columns: new[] { "TenantId", "IsSharedWithTenant" });

            migrationBuilder.CreateIndex(
                name: "IX_CommentBankEntries_TenantId_OwnerTeacherId",
                table: "CommentBankEntries",
                columns: new[] { "TenantId", "OwnerTeacherId" });

            migrationBuilder.CreateIndex(
                name: "IX_GradeChangeLogs_TenantId_StudentId_ChangedAt",
                table: "GradeChangeLogs",
                columns: new[] { "TenantId", "StudentId", "ChangedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_GradeChangeLogs_TenantId_TargetType_TargetId",
                table: "GradeChangeLogs",
                columns: new[] { "TenantId", "TargetType", "TargetId" });

            migrationBuilder.CreateIndex(
                name: "IX_GradingRubrics_TenantId_CreatedByTeacherId",
                table: "GradingRubrics",
                columns: new[] { "TenantId", "CreatedByTeacherId" });

            migrationBuilder.CreateIndex(
                name: "IX_GradingRubrics_TenantId_IsSharedWithTenant",
                table: "GradingRubrics",
                columns: new[] { "TenantId", "IsSharedWithTenant" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommentBankEntries");

            migrationBuilder.DropTable(
                name: "GradeChangeLogs");

            migrationBuilder.DropTable(
                name: "GradingRubrics");

            migrationBuilder.DropColumn(
                name: "IsGradePublished",
                table: "AssignmentSubmissions");

            migrationBuilder.DropColumn(
                name: "LatePenaltyApplied",
                table: "AssignmentSubmissions");

            migrationBuilder.DropColumn(
                name: "RubricScoresJson",
                table: "AssignmentSubmissions");

            migrationBuilder.DropColumn(
                name: "AllowResubmission",
                table: "Assignments");

            migrationBuilder.DropColumn(
                name: "GradeReleasePolicy",
                table: "Assignments");

            migrationBuilder.DropColumn(
                name: "GradesPublishedAt",
                table: "Assignments");

            migrationBuilder.DropColumn(
                name: "LatePenaltyPercentPerDay",
                table: "Assignments");

            migrationBuilder.DropColumn(
                name: "RubricId",
                table: "Assignments");
        }
    }
}
