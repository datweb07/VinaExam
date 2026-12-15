using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTeacherPortalPhase4LmsTeaching : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AttachmentsJson",
                table: "LearningMaterials",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "LearningMaterials",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "LearningMaterials",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "UnlockAt",
                table: "LearningMaterials",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AttachmentsJson",
                table: "ClassAnnouncements",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "ClassAnnouncements",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ScheduledPublishAt",
                table: "ClassAnnouncements",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AttachmentsJson",
                table: "Assignments",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "Assignments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "LessonPlanItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderIndex = table.Column<int>(type: "integer", nullable: false),
                    SessionNumber = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Objectives = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    LinkedMaterialId = table.Column<Guid>(type: "uuid", nullable: true),
                    LinkedAssignmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsCompleted = table.Column<bool>(type: "boolean", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LessonPlanItems", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SessionLogbooks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassSessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    TeacherId = table.Column<Guid>(type: "uuid", nullable: false),
                    TopicTaught = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    LessonSummary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    HomeworkAssigned = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    GeneralRemarks = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ShareHomeworkWithStudents = table.Column<bool>(type: "boolean", nullable: false),
                    LoggedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionLogbooks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TeacherScheduleRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    TeacherId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassSessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Reason = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: false),
                    ProposedSubstituteTeacherId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProposedMakeupStartsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ProposedMakeupEndsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ProposedClassroomId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ReviewedByAdminId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AdminNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeacherScheduleRequests", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LessonPlanItems_TenantId_ClassGroupId_OrderIndex",
                table: "LessonPlanItems",
                columns: new[] { "TenantId", "ClassGroupId", "OrderIndex" });

            migrationBuilder.CreateIndex(
                name: "IX_SessionLogbooks_TenantId_ClassGroupId_LoggedAt",
                table: "SessionLogbooks",
                columns: new[] { "TenantId", "ClassGroupId", "LoggedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SessionLogbooks_TenantId_ClassSessionId",
                table: "SessionLogbooks",
                columns: new[] { "TenantId", "ClassSessionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TeacherScheduleRequests_TenantId_Status_CreatedAt",
                table: "TeacherScheduleRequests",
                columns: new[] { "TenantId", "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TeacherScheduleRequests_TenantId_TeacherId_CreatedAt",
                table: "TeacherScheduleRequests",
                columns: new[] { "TenantId", "TeacherId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LessonPlanItems");

            migrationBuilder.DropTable(
                name: "SessionLogbooks");

            migrationBuilder.DropTable(
                name: "TeacherScheduleRequests");

            migrationBuilder.DropColumn(
                name: "AttachmentsJson",
                table: "LearningMaterials");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "LearningMaterials");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "LearningMaterials");

            migrationBuilder.DropColumn(
                name: "UnlockAt",
                table: "LearningMaterials");

            migrationBuilder.DropColumn(
                name: "AttachmentsJson",
                table: "ClassAnnouncements");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "ClassAnnouncements");

            migrationBuilder.DropColumn(
                name: "ScheduledPublishAt",
                table: "ClassAnnouncements");

            migrationBuilder.DropColumn(
                name: "AttachmentsJson",
                table: "Assignments");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "Assignments");
        }
    }
}
