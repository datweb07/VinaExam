using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentPortalRound2Phases6To9 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ConsentUpdatedAt",
                table: "ParentStudentLinks",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "StudentShareAttendanceConsent",
                table: "ParentStudentLinks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "StudentShareGradesConsent",
                table: "ParentStudentLinks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "StudentShareScheduleConsent",
                table: "ParentStudentLinks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ShareLessonPlanWithStudents",
                table: "ClassGroups",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "SubmittedByStudentId",
                table: "AssignmentSubmissions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AssignmentExtensionRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    OriginalDueAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RequestedDueAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ResolvedByTeacherId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    TeacherNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssignmentExtensionRequests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AssignmentSubmissionAttachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmissionId = table.Column<Guid>(type: "uuid", nullable: true),
                    FileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    StorageKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Sha256Hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssignmentSubmissionAttachments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StudentOutcomeGoals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    LearningOutcomeId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetPercent = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: false),
                    TargetDate = table.Column<DateOnly>(type: "date", nullable: true),
                    PersonalPlan = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentOutcomeGoals", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StudentSelfStudyGroupMembers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    SelfStudyGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsLeader = table.Column<bool>(type: "boolean", nullable: false),
                    JoinedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentSelfStudyGroupMembers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StudentSelfStudyGroups",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatorStudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    StudyGoal = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    JoinCode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    MaxMembers = table.Column<int>(type: "integer", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentSelfStudyGroups", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StudentSessionNotes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassSessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Content = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    KeyTakeaways = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentSessionNotes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UserAccessibilityPreferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    FontScale = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false, defaultValue: "md"),
                    HighContrast = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    ReducedMotion = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    LineHeight = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false, defaultValue: "normal"),
                    KeyboardShortcutsEnabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserAccessibilityPreferences", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UserCalendarConnections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ExternalAccountEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    CalendarId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    AccessToken = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: false),
                    RefreshToken = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    TokenExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SyncTwoWayEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    LastSyncedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastSyncSummary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserCalendarConnections", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UserNotificationSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuietHoursEnabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    QuietHoursStart = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, defaultValue: "22:00"),
                    QuietHoursEnd = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, defaultValue: "07:00"),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserNotificationSettings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentSubmissions_TenantId_AssignmentId_StudyGroupId",
                table: "AssignmentSubmissions",
                columns: new[] { "TenantId", "AssignmentId", "StudyGroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentExtensionRequests_TenantId_AssignmentId_StudentId~",
                table: "AssignmentExtensionRequests",
                columns: new[] { "TenantId", "AssignmentId", "StudentId", "CreatedAt" },
                descending: new[] { false, false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentExtensionRequests_TenantId_Status_CreatedAt",
                table: "AssignmentExtensionRequests",
                columns: new[] { "TenantId", "Status", "CreatedAt" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentSubmissionAttachments_TenantId_AssignmentId_Stude~",
                table: "AssignmentSubmissionAttachments",
                columns: new[] { "TenantId", "AssignmentId", "StudentId" });

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentSubmissionAttachments_TenantId_SubmissionId",
                table: "AssignmentSubmissionAttachments",
                columns: new[] { "TenantId", "SubmissionId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentOutcomeGoals_TenantId_StudentId_LearningOutcomeId",
                table: "StudentOutcomeGoals",
                columns: new[] { "TenantId", "StudentId", "LearningOutcomeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentSelfStudyGroupMembers_TenantId_SelfStudyGroupId_Stud~",
                table: "StudentSelfStudyGroupMembers",
                columns: new[] { "TenantId", "SelfStudyGroupId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentSelfStudyGroupMembers_TenantId_StudentId",
                table: "StudentSelfStudyGroupMembers",
                columns: new[] { "TenantId", "StudentId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentSelfStudyGroups_TenantId_ClassGroupId_IsDeleted",
                table: "StudentSelfStudyGroups",
                columns: new[] { "TenantId", "ClassGroupId", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentSelfStudyGroups_TenantId_JoinCode",
                table: "StudentSelfStudyGroups",
                columns: new[] { "TenantId", "JoinCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentSessionNotes_TenantId_ClassSessionId_StudentId",
                table: "StudentSessionNotes",
                columns: new[] { "TenantId", "ClassSessionId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentSessionNotes_TenantId_StudentId_UpdatedAt",
                table: "StudentSessionNotes",
                columns: new[] { "TenantId", "StudentId", "UpdatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_UserAccessibilityPreferences_TenantId_UserId",
                table: "UserAccessibilityPreferences",
                columns: new[] { "TenantId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserCalendarConnections_TenantId_UserId_Provider",
                table: "UserCalendarConnections",
                columns: new[] { "TenantId", "UserId", "Provider" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserNotificationSettings_TenantId_UserId",
                table: "UserNotificationSettings",
                columns: new[] { "TenantId", "UserId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssignmentExtensionRequests");

            migrationBuilder.DropTable(
                name: "AssignmentSubmissionAttachments");

            migrationBuilder.DropTable(
                name: "StudentOutcomeGoals");

            migrationBuilder.DropTable(
                name: "StudentSelfStudyGroupMembers");

            migrationBuilder.DropTable(
                name: "StudentSelfStudyGroups");

            migrationBuilder.DropTable(
                name: "StudentSessionNotes");

            migrationBuilder.DropTable(
                name: "UserAccessibilityPreferences");

            migrationBuilder.DropTable(
                name: "UserCalendarConnections");

            migrationBuilder.DropTable(
                name: "UserNotificationSettings");

            migrationBuilder.DropIndex(
                name: "IX_AssignmentSubmissions_TenantId_AssignmentId_StudyGroupId",
                table: "AssignmentSubmissions");

            migrationBuilder.DropColumn(
                name: "ConsentUpdatedAt",
                table: "ParentStudentLinks");

            migrationBuilder.DropColumn(
                name: "StudentShareAttendanceConsent",
                table: "ParentStudentLinks");

            migrationBuilder.DropColumn(
                name: "StudentShareGradesConsent",
                table: "ParentStudentLinks");

            migrationBuilder.DropColumn(
                name: "StudentShareScheduleConsent",
                table: "ParentStudentLinks");

            migrationBuilder.DropColumn(
                name: "ShareLessonPlanWithStudents",
                table: "ClassGroups");

            migrationBuilder.DropColumn(
                name: "SubmittedByStudentId",
                table: "AssignmentSubmissions");
        }
    }
}
