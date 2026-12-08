using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase21ExamLifecycleAndQuestionBankPro : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApprovalStatus",
                table: "Questions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Approved");

            migrationBuilder.AddColumn<int>(
                name: "CurrentVersion",
                table: "Questions",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<Guid>(
                name: "PassageId",
                table: "Questions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewNotes",
                table: "Questions",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAt",
                table: "Questions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewedByUserId",
                table: "Questions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CooldownMinutes",
                table: "Exams",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "Exams",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsTemplate",
                table: "Exams",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "LateEntryMinutes",
                table: "Exams",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ScoringMethod",
                table: "Exams",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Highest");

            migrationBuilder.AddColumn<Guid>(
                name: "QuestionVersionId",
                table: "AttemptQuestions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ExamAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExamId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: true),
                    AssignedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AssignedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExamAssignments_Exams_ExamId",
                        column: x => x.ExamId,
                        principalTable: "Exams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExamReminderDispatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExamId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReminderKind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamReminderDispatches", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "QuestionIssueReports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExamId = table.Column<Guid>(type: "uuid", nullable: false),
                    AttemptId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReportedByStudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ResolutionNotes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ResolvedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuestionIssueReports", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "QuestionPassages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    TopicId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    Content = table.Column<string>(type: "character varying(16000)", maxLength: 16000, nullable: false),
                    AudioUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ImageUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedByTeacherId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuestionPassages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "QuestionVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uuid", nullable: false),
                    VersionNumber = table.Column<int>(type: "integer", nullable: false),
                    Difficulty = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Content = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    ImageUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Explanation = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    MetadataJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    OptionsSnapshotJson = table.Column<string>(type: "character varying(16000)", maxLength: 16000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuestionVersions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RegradeRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExamId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    NewCorrectOptionIdsCsv = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    TriggeredByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    TriggeredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AffectedAttemptCount = table.Column<int>(type: "integer", nullable: false),
                    ScoreChangedCount = table.Column<int>(type: "integer", nullable: false),
                    SummaryJson = table.Column<string>(type: "character varying(16000)", maxLength: 16000, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegradeRuns", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Questions_PassageId",
                table: "Questions",
                column: "PassageId");

            migrationBuilder.CreateIndex(
                name: "IX_Questions_TenantId_PassageId",
                table: "Questions",
                columns: new[] { "TenantId", "PassageId" });

            migrationBuilder.CreateIndex(
                name: "IX_Questions_TenantId_SubjectId_TopicId_Difficulty_ApprovalSta~",
                table: "Questions",
                columns: new[] { "TenantId", "SubjectId", "TopicId", "Difficulty", "ApprovalStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_Exams_TenantId_UpcomingReminder_Partial",
                table: "Exams",
                columns: new[] { "TenantId", "IsPublished", "IsArchived", "StartsAt" },
                filter: "\"IsPublished\" = true AND \"IsArchived\" = false AND \"StartsAt\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AttemptQuestions_TenantId_QuestionVersionId",
                table: "AttemptQuestions",
                columns: new[] { "TenantId", "QuestionVersionId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamAssignments_ExamId",
                table: "ExamAssignments",
                column: "ExamId");

            migrationBuilder.CreateIndex(
                name: "IX_ExamAssignments_TenantId_ClassGroupId",
                table: "ExamAssignments",
                columns: new[] { "TenantId", "ClassGroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamAssignments_TenantId_ExamId_ClassGroupId_Unique",
                table: "ExamAssignments",
                columns: new[] { "TenantId", "ExamId", "ClassGroupId" },
                unique: true,
                filter: "\"ClassGroupId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ExamAssignments_TenantId_ExamId_StudentId_Unique",
                table: "ExamAssignments",
                columns: new[] { "TenantId", "ExamId", "StudentId" },
                unique: true,
                filter: "\"StudentId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ExamAssignments_TenantId_StudentId",
                table: "ExamAssignments",
                columns: new[] { "TenantId", "StudentId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamReminderDispatches_TenantId_ExamId_StudentId_ReminderKi~",
                table: "ExamReminderDispatches",
                columns: new[] { "TenantId", "ExamId", "StudentId", "ReminderKind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuestionIssueReports_TenantId_AttemptId_QuestionId",
                table: "QuestionIssueReports",
                columns: new[] { "TenantId", "AttemptId", "QuestionId" });

            migrationBuilder.CreateIndex(
                name: "IX_QuestionIssueReports_TenantId_QuestionId",
                table: "QuestionIssueReports",
                columns: new[] { "TenantId", "QuestionId" });

            migrationBuilder.CreateIndex(
                name: "IX_QuestionIssueReports_TenantId_Status_CreatedAt",
                table: "QuestionIssueReports",
                columns: new[] { "TenantId", "Status", "CreatedAt" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_QuestionPassages_TenantId_SubjectId_TopicId",
                table: "QuestionPassages",
                columns: new[] { "TenantId", "SubjectId", "TopicId" });

            migrationBuilder.CreateIndex(
                name: "IX_QuestionVersions_TenantId_QuestionId_VersionNumber",
                table: "QuestionVersions",
                columns: new[] { "TenantId", "QuestionId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RegradeRuns_TenantId_ExamId_TriggeredAt",
                table: "RegradeRuns",
                columns: new[] { "TenantId", "ExamId", "TriggeredAt" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_RegradeRuns_TenantId_IdempotencyKey_Unique",
                table: "RegradeRuns",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true,
                filter: "\"IdempotencyKey\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Questions_QuestionPassages_PassageId",
                table: "Questions",
                column: "PassageId",
                principalTable: "QuestionPassages",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // Backfill legacy single-class exam assignments into ExamAssignments (additive & idempotent).
            migrationBuilder.Sql(
                """
                INSERT INTO "ExamAssignments" ("Id", "TenantId", "ExamId", "ClassGroupId", "StudentId", "AssignedAt", "AssignedByUserId", "CreatedAt", "CreatedBy")
                SELECT
                    md5(e."Id"::text || ':' || e."AssignedClassGroupId"::text)::uuid,
                    e."TenantId",
                    e."Id",
                    e."AssignedClassGroupId",
                    NULL,
                    e."CreatedAt",
                    e."CreatedByTeacherId",
                    e."CreatedAt",
                    e."CreatedBy"
                FROM "Exams" e
                WHERE e."AssignedClassGroupId" IS NOT NULL
                ON CONFLICT DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Questions_QuestionPassages_PassageId",
                table: "Questions");

            migrationBuilder.DropTable(
                name: "ExamAssignments");

            migrationBuilder.DropTable(
                name: "ExamReminderDispatches");

            migrationBuilder.DropTable(
                name: "QuestionIssueReports");

            migrationBuilder.DropTable(
                name: "QuestionPassages");

            migrationBuilder.DropTable(
                name: "QuestionVersions");

            migrationBuilder.DropTable(
                name: "RegradeRuns");

            migrationBuilder.DropIndex(
                name: "IX_Questions_PassageId",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_Questions_TenantId_PassageId",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_Questions_TenantId_SubjectId_TopicId_Difficulty_ApprovalSta~",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_Exams_TenantId_UpcomingReminder_Partial",
                table: "Exams");

            migrationBuilder.DropIndex(
                name: "IX_AttemptQuestions_TenantId_QuestionVersionId",
                table: "AttemptQuestions");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "CurrentVersion",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "PassageId",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "ReviewNotes",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "ReviewedByUserId",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "CooldownMinutes",
                table: "Exams");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "Exams");

            migrationBuilder.DropColumn(
                name: "IsTemplate",
                table: "Exams");

            migrationBuilder.DropColumn(
                name: "LateEntryMinutes",
                table: "Exams");

            migrationBuilder.DropColumn(
                name: "ScoringMethod",
                table: "Exams");

            migrationBuilder.DropColumn(
                name: "QuestionVersionId",
                table: "AttemptQuestions");
        }
    }
}
