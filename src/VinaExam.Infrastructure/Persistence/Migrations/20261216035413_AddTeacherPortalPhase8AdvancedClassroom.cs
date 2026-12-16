using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTeacherPortalPhase8AdvancedClassroom : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AutoAttendanceOnJoin",
                table: "ClassSessions",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "JoinWindowMinutesBefore",
                table: "ClassSessions",
                type: "integer",
                nullable: false,
                defaultValue: 15);

            migrationBuilder.AddColumn<string>(
                name: "OnlineMeetingProvider",
                table: "ClassSessions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OnlineMeetingUrl",
                table: "ClassSessions",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QrRotationSalt",
                table: "ClassSessions",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StudyGroupId",
                table: "AssignmentSubmissions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsGroupAssignment",
                table: "Assignments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ClassStudyGroupMembers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudyGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsLeader = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassStudyGroupMembers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ClassStudyGroups",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassStudyGroups", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ClassTeachingAssistants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CanTakeAttendance = table.Column<bool>(type: "boolean", nullable: false),
                    CanGradeAssignments = table.Column<bool>(type: "boolean", nullable: false),
                    CanManageMaterials = table.Column<bool>(type: "boolean", nullable: false),
                    CanViewRoster = table.Column<bool>(type: "boolean", nullable: false),
                    CanModerateDiscussions = table.Column<bool>(type: "boolean", nullable: false),
                    CanEditGradebook = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    AssignedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassTeachingAssistants", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ConferenceSlots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    TeacherId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    StartsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LocationOrMeetingUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "Open"),
                    BookedByParentUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: true),
                    BookedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ParentNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    TeacherSummary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConferenceSlots", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LearningOutcomeMappings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    LearningOutcomeId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                    Weight = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false, defaultValue: 1.0m),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LearningOutcomeMappings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LearningOutcomes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CourseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LearningOutcomes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClassStudyGroupMembers_TenantId_StudentId",
                table: "ClassStudyGroupMembers",
                columns: new[] { "TenantId", "StudentId" });

            migrationBuilder.CreateIndex(
                name: "IX_ClassStudyGroupMembers_TenantId_StudyGroupId_StudentId",
                table: "ClassStudyGroupMembers",
                columns: new[] { "TenantId", "StudyGroupId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassStudyGroups_TenantId_ClassGroupId_Name",
                table: "ClassStudyGroups",
                columns: new[] { "TenantId", "ClassGroupId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_ClassTeachingAssistants_TenantId_ClassGroupId_UserId",
                table: "ClassTeachingAssistants",
                columns: new[] { "TenantId", "ClassGroupId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassTeachingAssistants_TenantId_UserId_IsActive",
                table: "ClassTeachingAssistants",
                columns: new[] { "TenantId", "UserId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ConferenceSlots_TenantId_BookedByParentUserId",
                table: "ConferenceSlots",
                columns: new[] { "TenantId", "BookedByParentUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_ConferenceSlots_TenantId_ClassGroupId_Status_StartsAt",
                table: "ConferenceSlots",
                columns: new[] { "TenantId", "ClassGroupId", "Status", "StartsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ConferenceSlots_TenantId_TeacherId_StartsAt",
                table: "ConferenceSlots",
                columns: new[] { "TenantId", "TeacherId", "StartsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LearningOutcomeMappings_TenantId_LearningOutcomeId_TargetTy~",
                table: "LearningOutcomeMappings",
                columns: new[] { "TenantId", "LearningOutcomeId", "TargetType", "TargetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LearningOutcomeMappings_TenantId_TargetType_TargetId",
                table: "LearningOutcomeMappings",
                columns: new[] { "TenantId", "TargetType", "TargetId" });

            migrationBuilder.CreateIndex(
                name: "IX_LearningOutcomes_TenantId_CourseId_Code",
                table: "LearningOutcomes",
                columns: new[] { "TenantId", "CourseId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LearningOutcomes_TenantId_CourseId_DisplayOrder",
                table: "LearningOutcomes",
                columns: new[] { "TenantId", "CourseId", "DisplayOrder" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClassStudyGroupMembers");

            migrationBuilder.DropTable(
                name: "ClassStudyGroups");

            migrationBuilder.DropTable(
                name: "ClassTeachingAssistants");

            migrationBuilder.DropTable(
                name: "ConferenceSlots");

            migrationBuilder.DropTable(
                name: "LearningOutcomeMappings");

            migrationBuilder.DropTable(
                name: "LearningOutcomes");

            migrationBuilder.DropColumn(
                name: "AutoAttendanceOnJoin",
                table: "ClassSessions");

            migrationBuilder.DropColumn(
                name: "JoinWindowMinutesBefore",
                table: "ClassSessions");

            migrationBuilder.DropColumn(
                name: "OnlineMeetingProvider",
                table: "ClassSessions");

            migrationBuilder.DropColumn(
                name: "OnlineMeetingUrl",
                table: "ClassSessions");

            migrationBuilder.DropColumn(
                name: "QrRotationSalt",
                table: "ClassSessions");

            migrationBuilder.DropColumn(
                name: "StudyGroupId",
                table: "AssignmentSubmissions");

            migrationBuilder.DropColumn(
                name: "IsGroupAssignment",
                table: "Assignments");
        }
    }
}
