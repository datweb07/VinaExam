using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMultiTenancy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_NormalizedEmail",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_Role",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Topics_SubjectId_Name",
                table: "Topics");

            migrationBuilder.DropIndex(
                name: "IX_SuspiciousActivityLogs_AttemptId_OccurredAt",
                table: "SuspiciousActivityLogs");

            migrationBuilder.DropIndex(
                name: "IX_Subjects_Code",
                table: "Subjects");

            migrationBuilder.DropIndex(
                name: "IX_RefundApprovalRequests_InvoiceId",
                table: "RefundApprovalRequests");

            migrationBuilder.DropIndex(
                name: "IX_RefundApprovalRequests_Status_CreatedAt",
                table: "RefundApprovalRequests");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_UserId_FamilyId",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_Questions_CreatedByTeacherId",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_Questions_SubjectId_TopicId_Difficulty",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_QuestionOptions_QuestionId_DisplayOrder",
                table: "QuestionOptions");

            migrationBuilder.DropIndex(
                name: "IX_ProgressGrades_ClassGroupId_StudentId",
                table: "ProgressGrades");

            migrationBuilder.DropIndex(
                name: "IX_ProgressGrades_StudentId",
                table: "ProgressGrades");

            migrationBuilder.DropIndex(
                name: "IX_PasswordResetTokens_UserId_ExpiresAt",
                table: "PasswordResetTokens");

            migrationBuilder.DropIndex(
                name: "IX_ParentStudentLinks_ParentId_StudentId",
                table: "ParentStudentLinks");

            migrationBuilder.DropIndex(
                name: "IX_ParentStudentLinks_StudentId",
                table: "ParentStudentLinks");

            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_ProcessedAt_OccurredAt",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_UserId_IsRead_CreatedAt",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_NotificationPreferences_UserId_Type",
                table: "NotificationPreferences");

            migrationBuilder.DropIndex(
                name: "IX_LedgerEntries_IdempotencyKey",
                table: "LedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_LedgerEntries_InvoiceId_OccurredAt",
                table: "LedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_LearningMaterials_ClassGroupId_ChapterName",
                table: "LearningMaterials");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_InvoiceCode",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_StudentId_Status",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_InvoiceInstallments_InvoiceId_InstallmentNumber",
                table: "InvoiceInstallments");

            migrationBuilder.DropIndex(
                name: "IX_InvoiceInstallments_Status_DueDate",
                table: "InvoiceInstallments");

            migrationBuilder.DropIndex(
                name: "IX_GradebookWeightConfigs_ClassGroupId",
                table: "GradebookWeightConfigs");

            migrationBuilder.DropIndex(
                name: "IX_GradeAppeals_AttemptId",
                table: "GradeAppeals");

            migrationBuilder.DropIndex(
                name: "IX_GradeAppeals_Status_CreatedAt",
                table: "GradeAppeals");

            migrationBuilder.DropIndex(
                name: "IX_Exams_CreatedByTeacherId",
                table: "Exams");

            migrationBuilder.DropIndex(
                name: "IX_Exams_SubjectId_IsPublished",
                table: "Exams");

            migrationBuilder.DropIndex(
                name: "IX_ExamMatrixRules_ExamId_TopicId_Difficulty",
                table: "ExamMatrixRules");

            migrationBuilder.DropIndex(
                name: "IX_ExamAttempts_ExamId_Status",
                table: "ExamAttempts");

            migrationBuilder.DropIndex(
                name: "IX_ExamAttempts_ExamId_StudentId_ActiveSlot",
                table: "ExamAttempts");

            migrationBuilder.DropIndex(
                name: "IX_ExamAttempts_Status_ExpiresAt",
                table: "ExamAttempts");

            migrationBuilder.DropIndex(
                name: "IX_ExamAccommodations_ExamId_StudentId",
                table: "ExamAccommodations");

            migrationBuilder.DropIndex(
                name: "IX_Enrollments_ClassGroupId_StudentId",
                table: "Enrollments");

            migrationBuilder.DropIndex(
                name: "IX_Enrollments_StudentId_Status",
                table: "Enrollments");

            migrationBuilder.DropIndex(
                name: "IX_Courses_Code",
                table: "Courses");

            migrationBuilder.DropIndex(
                name: "IX_ClassSessions_ClassGroupId_StartsAt",
                table: "ClassSessions");

            migrationBuilder.DropIndex(
                name: "IX_ClassSessions_ClassroomId_StartsAt_EndsAt",
                table: "ClassSessions");

            migrationBuilder.DropIndex(
                name: "IX_ClassSessions_TeacherId_StartsAt_EndsAt",
                table: "ClassSessions");

            migrationBuilder.DropIndex(
                name: "IX_Classrooms_Code",
                table: "Classrooms");

            migrationBuilder.DropIndex(
                name: "IX_ClassGroups_Code",
                table: "ClassGroups");

            migrationBuilder.DropIndex(
                name: "IX_ClassGroups_TeacherId",
                table: "ClassGroups");

            migrationBuilder.DropIndex(
                name: "IX_ClassAnnouncements_ClassGroupId_IsPinned_CreatedAt",
                table: "ClassAnnouncements");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_EntityName_EntityId",
                table: "AuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_OccurredAt",
                table: "AuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_UserId",
                table: "AuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AttendanceRecords_ClassSessionId_StudentId",
                table: "AttendanceRecords");

            migrationBuilder.DropIndex(
                name: "IX_AttendanceRecords_StudentId",
                table: "AttendanceRecords");

            migrationBuilder.DropIndex(
                name: "IX_AttemptQuestions_AttemptId_QuestionId",
                table: "AttemptQuestions");

            migrationBuilder.DropIndex(
                name: "IX_AttemptAnswers_AttemptId_QuestionId",
                table: "AttemptAnswers");

            migrationBuilder.DropIndex(
                name: "IX_AssignmentSubmissions_AssignmentId_StudentId",
                table: "AssignmentSubmissions");

            migrationBuilder.DropIndex(
                name: "IX_Assignments_ClassGroupId_DueAt",
                table: "Assignments");

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Users",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Topics",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "SuspiciousActivityLogs",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Subjects",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "RefundApprovalRequests",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "RefreshTokens",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Questions",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "QuestionOptions",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "ProgressGrades",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "PasswordResetTokens",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "ParentStudentLinks",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "OutboxMessages",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Notifications",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "NotificationPreferences",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "LedgerEntries",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "LearningMaterials",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Invoices",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "InvoiceInstallments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "GradebookWeightConfigs",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "GradeAppeals",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Exams",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "ExamMatrixRules",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "ExamAttempts",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "ExamAccommodations",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Enrollments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Courses",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "ClassSessions",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Classrooms",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "ClassGroups",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "ClassAnnouncements",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "AuditLogs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "AttendanceRecords",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "AttemptQuestions",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "AttemptAnswers",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "AssignmentSubmissions",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Assignments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.CreateTable(
                name: "Tenants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Slug = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    LogoUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    AccentColor = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Timezone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    DefaultLocale = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    ContactEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    ContactPhone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    FromName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    AllowSelfRegistration = table.Column<bool>(type: "boolean", nullable: false),
                    RequireApproval = table.Column<bool>(type: "boolean", nullable: false),
                    AllowedSelfRegRoles = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    AllowedEmailDomains = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    MaxUsers = table.Column<int>(type: "integer", nullable: false),
                    MaxStorageBytes = table.Column<long>(type: "bigint", nullable: false),
                    StorageUsedBytes = table.Column<long>(type: "bigint", nullable: false),
                    VietQrBankCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    VietQrAccountNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    VietQrAccountName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    VietQrTemplate = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    SePayApiKeyEncrypted = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tenants", x => x.Id);
                });

            // Seed default tenant and backfill all pre-existing nullable TenantId rows so legacy data is 100% preserved.
            migrationBuilder.Sql("""
                INSERT INTO "Tenants" (
                    "Id", "Name", "Slug", "Status", "Timezone", "DefaultLocale",
                    "AllowSelfRegistration", "RequireApproval", "AllowedSelfRegRoles",
                    "MaxUsers", "MaxStorageBytes", "StorageUsedBytes", "CreatedAt"
                )
                VALUES (
                    '11111111-1111-1111-1111-111111111111',
                    'VinaExam Default Center',
                    'default',
                    'Active',
                    'Asia/Ho_Chi_Minh',
                    'vi',
                    FALSE,
                    TRUE,
                    'Student',
                    500,
                    1073741824,
                    0,
                    NOW() AT TIME ZONE 'UTC'
                )
                ON CONFLICT ("Id") DO NOTHING;

                UPDATE "Users" SET "TenantId" = '11111111-1111-1111-1111-111111111111' WHERE "TenantId" IS NULL AND "Role" <> 'SuperAdmin';
                UPDATE "RefreshTokens" SET "TenantId" = '11111111-1111-1111-1111-111111111111' WHERE "TenantId" IS NULL;
                UPDATE "PasswordResetTokens" SET "TenantId" = '11111111-1111-1111-1111-111111111111' WHERE "TenantId" IS NULL;
                UPDATE "AuditLogs" SET "TenantId" = '11111111-1111-1111-1111-111111111111' WHERE "TenantId" IS NULL;
                UPDATE "OutboxMessages" SET "TenantId" = '11111111-1111-1111-1111-111111111111' WHERE "TenantId" IS NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Users_NormalizedEmail",
                table: "Users",
                column: "NormalizedEmail",
                unique: true,
                filter: "\"TenantId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Users_TenantId_NormalizedEmail",
                table: "Users",
                columns: new[] { "TenantId", "NormalizedEmail" },
                unique: true,
                filter: "\"TenantId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Users_TenantId_Role",
                table: "Users",
                columns: new[] { "TenantId", "Role" });

            migrationBuilder.CreateIndex(
                name: "IX_Topics_SubjectId",
                table: "Topics",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Topics_TenantId_SubjectId_Name",
                table: "Topics",
                columns: new[] { "TenantId", "SubjectId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_SuspiciousActivityLogs_AttemptId",
                table: "SuspiciousActivityLogs",
                column: "AttemptId");

            migrationBuilder.CreateIndex(
                name: "IX_SuspiciousActivityLogs_TenantId_AttemptId_OccurredAt",
                table: "SuspiciousActivityLogs",
                columns: new[] { "TenantId", "AttemptId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Subjects_TenantId_Code",
                table: "Subjects",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefundApprovalRequests_TenantId_InvoiceId",
                table: "RefundApprovalRequests",
                columns: new[] { "TenantId", "InvoiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_RefundApprovalRequests_TenantId_Status_CreatedAt",
                table: "RefundApprovalRequests",
                columns: new[] { "TenantId", "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_TenantId_UserId_FamilyId",
                table: "RefreshTokens",
                columns: new[] { "TenantId", "UserId", "FamilyId" });

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_UserId",
                table: "RefreshTokens",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Questions_SubjectId",
                table: "Questions",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Questions_TenantId_CreatedByTeacherId",
                table: "Questions",
                columns: new[] { "TenantId", "CreatedByTeacherId" });

            migrationBuilder.CreateIndex(
                name: "IX_Questions_TenantId_SubjectId_TopicId_Difficulty",
                table: "Questions",
                columns: new[] { "TenantId", "SubjectId", "TopicId", "Difficulty" });

            migrationBuilder.CreateIndex(
                name: "IX_QuestionOptions_QuestionId",
                table: "QuestionOptions",
                column: "QuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_QuestionOptions_TenantId_QuestionId_DisplayOrder",
                table: "QuestionOptions",
                columns: new[] { "TenantId", "QuestionId", "DisplayOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_ProgressGrades_ClassGroupId",
                table: "ProgressGrades",
                column: "ClassGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgressGrades_TenantId_ClassGroupId_StudentId",
                table: "ProgressGrades",
                columns: new[] { "TenantId", "ClassGroupId", "StudentId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProgressGrades_TenantId_StudentId",
                table: "ProgressGrades",
                columns: new[] { "TenantId", "StudentId" });

            migrationBuilder.CreateIndex(
                name: "IX_PasswordResetTokens_TenantId_UserId_ExpiresAt",
                table: "PasswordResetTokens",
                columns: new[] { "TenantId", "UserId", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ParentStudentLinks_TenantId_ParentId_StudentId",
                table: "ParentStudentLinks",
                columns: new[] { "TenantId", "ParentId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ParentStudentLinks_TenantId_StudentId",
                table: "ParentStudentLinks",
                columns: new[] { "TenantId", "StudentId" });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_TenantId_ProcessedAt_OccurredAt",
                table: "OutboxMessages",
                columns: new[] { "TenantId", "ProcessedAt", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_TenantId_UserId_IsRead_CreatedAt",
                table: "Notifications",
                columns: new[] { "TenantId", "UserId", "IsRead", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationPreferences_TenantId_UserId_Type",
                table: "NotificationPreferences",
                columns: new[] { "TenantId", "UserId", "Type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_InvoiceId",
                table: "LedgerEntries",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_TenantId_IdempotencyKey",
                table: "LedgerEntries",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_TenantId_InvoiceId_OccurredAt",
                table: "LedgerEntries",
                columns: new[] { "TenantId", "InvoiceId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LearningMaterials_TenantId_ClassGroupId_ChapterName",
                table: "LearningMaterials",
                columns: new[] { "TenantId", "ClassGroupId", "ChapterName" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_TenantId_InvoiceCode",
                table: "Invoices",
                columns: new[] { "TenantId", "InvoiceCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_TenantId_Status_DueDate",
                table: "Invoices",
                columns: new[] { "TenantId", "Status", "DueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_TenantId_StudentId_Status",
                table: "Invoices",
                columns: new[] { "TenantId", "StudentId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceInstallments_TenantId_InvoiceId_InstallmentNumber",
                table: "InvoiceInstallments",
                columns: new[] { "TenantId", "InvoiceId", "InstallmentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceInstallments_TenantId_Status_DueDate",
                table: "InvoiceInstallments",
                columns: new[] { "TenantId", "Status", "DueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_GradebookWeightConfigs_TenantId_ClassGroupId",
                table: "GradebookWeightConfigs",
                columns: new[] { "TenantId", "ClassGroupId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GradeAppeals_TenantId_AttemptId",
                table: "GradeAppeals",
                columns: new[] { "TenantId", "AttemptId" });

            migrationBuilder.CreateIndex(
                name: "IX_GradeAppeals_TenantId_Status_CreatedAt",
                table: "GradeAppeals",
                columns: new[] { "TenantId", "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Exams_SubjectId",
                table: "Exams",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Exams_TenantId_CreatedByTeacherId",
                table: "Exams",
                columns: new[] { "TenantId", "CreatedByTeacherId" });

            migrationBuilder.CreateIndex(
                name: "IX_Exams_TenantId_SubjectId_IsPublished",
                table: "Exams",
                columns: new[] { "TenantId", "SubjectId", "IsPublished" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamMatrixRules_ExamId",
                table: "ExamMatrixRules",
                column: "ExamId");

            migrationBuilder.CreateIndex(
                name: "IX_ExamMatrixRules_TenantId_ExamId_TopicId_Difficulty",
                table: "ExamMatrixRules",
                columns: new[] { "TenantId", "ExamId", "TopicId", "Difficulty" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamAttempts_ExamId",
                table: "ExamAttempts",
                column: "ExamId");

            migrationBuilder.CreateIndex(
                name: "IX_ExamAttempts_TenantId_ExamId_Status",
                table: "ExamAttempts",
                columns: new[] { "TenantId", "ExamId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamAttempts_TenantId_ExamId_StudentId_ActiveSlot",
                table: "ExamAttempts",
                columns: new[] { "TenantId", "ExamId", "StudentId", "ActiveSlot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamAttempts_TenantId_Status_ExpiresAt",
                table: "ExamAttempts",
                columns: new[] { "TenantId", "Status", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamAccommodations_TenantId_ExamId_StudentId",
                table: "ExamAccommodations",
                columns: new[] { "TenantId", "ExamId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_ClassGroupId",
                table: "Enrollments",
                column: "ClassGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_TenantId_ClassGroupId_StudentId",
                table: "Enrollments",
                columns: new[] { "TenantId", "ClassGroupId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_TenantId_StudentId_Status",
                table: "Enrollments",
                columns: new[] { "TenantId", "StudentId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Courses_TenantId_Code",
                table: "Courses",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassSessions_ClassGroupId",
                table: "ClassSessions",
                column: "ClassGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassSessions_ClassroomId",
                table: "ClassSessions",
                column: "ClassroomId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassSessions_TenantId_ClassGroupId_StartsAt",
                table: "ClassSessions",
                columns: new[] { "TenantId", "ClassGroupId", "StartsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ClassSessions_TenantId_ClassroomId_StartsAt_EndsAt",
                table: "ClassSessions",
                columns: new[] { "TenantId", "ClassroomId", "StartsAt", "EndsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ClassSessions_TenantId_TeacherId_StartsAt_EndsAt",
                table: "ClassSessions",
                columns: new[] { "TenantId", "TeacherId", "StartsAt", "EndsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Classrooms_TenantId_Code",
                table: "Classrooms",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassGroups_TenantId_Code",
                table: "ClassGroups",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassGroups_TenantId_TeacherId",
                table: "ClassGroups",
                columns: new[] { "TenantId", "TeacherId" });

            migrationBuilder.CreateIndex(
                name: "IX_ClassAnnouncements_TenantId_ClassGroupId_IsPinned_CreatedAt",
                table: "ClassAnnouncements",
                columns: new[] { "TenantId", "ClassGroupId", "IsPinned", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_TenantId_EntityName_EntityId",
                table: "AuditLogs",
                columns: new[] { "TenantId", "EntityName", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_TenantId_OccurredAt",
                table: "AuditLogs",
                columns: new[] { "TenantId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_TenantId_UserId",
                table: "AuditLogs",
                columns: new[] { "TenantId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_ClassSessionId",
                table: "AttendanceRecords",
                column: "ClassSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_TenantId_ClassSessionId_StudentId",
                table: "AttendanceRecords",
                columns: new[] { "TenantId", "ClassSessionId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_TenantId_StudentId",
                table: "AttendanceRecords",
                columns: new[] { "TenantId", "StudentId" });

            migrationBuilder.CreateIndex(
                name: "IX_AttemptQuestions_AttemptId",
                table: "AttemptQuestions",
                column: "AttemptId");

            migrationBuilder.CreateIndex(
                name: "IX_AttemptQuestions_TenantId_AttemptId_QuestionId",
                table: "AttemptQuestions",
                columns: new[] { "TenantId", "AttemptId", "QuestionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttemptAnswers_AttemptId",
                table: "AttemptAnswers",
                column: "AttemptId");

            migrationBuilder.CreateIndex(
                name: "IX_AttemptAnswers_TenantId_AttemptId_QuestionId",
                table: "AttemptAnswers",
                columns: new[] { "TenantId", "AttemptId", "QuestionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentSubmissions_TenantId_AssignmentId_StudentId",
                table: "AssignmentSubmissions",
                columns: new[] { "TenantId", "AssignmentId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Assignments_TenantId_ClassGroupId_DueAt",
                table: "Assignments",
                columns: new[] { "TenantId", "ClassGroupId", "DueAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_Slug",
                table: "Tenants",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_Status",
                table: "Tenants",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Tenants");

            migrationBuilder.DropIndex(
                name: "IX_Users_NormalizedEmail",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_TenantId_NormalizedEmail",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_TenantId_Role",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Topics_SubjectId",
                table: "Topics");

            migrationBuilder.DropIndex(
                name: "IX_Topics_TenantId_SubjectId_Name",
                table: "Topics");

            migrationBuilder.DropIndex(
                name: "IX_SuspiciousActivityLogs_AttemptId",
                table: "SuspiciousActivityLogs");

            migrationBuilder.DropIndex(
                name: "IX_SuspiciousActivityLogs_TenantId_AttemptId_OccurredAt",
                table: "SuspiciousActivityLogs");

            migrationBuilder.DropIndex(
                name: "IX_Subjects_TenantId_Code",
                table: "Subjects");

            migrationBuilder.DropIndex(
                name: "IX_RefundApprovalRequests_TenantId_InvoiceId",
                table: "RefundApprovalRequests");

            migrationBuilder.DropIndex(
                name: "IX_RefundApprovalRequests_TenantId_Status_CreatedAt",
                table: "RefundApprovalRequests");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_TenantId_UserId_FamilyId",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_UserId",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_Questions_SubjectId",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_Questions_TenantId_CreatedByTeacherId",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_Questions_TenantId_SubjectId_TopicId_Difficulty",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_QuestionOptions_QuestionId",
                table: "QuestionOptions");

            migrationBuilder.DropIndex(
                name: "IX_QuestionOptions_TenantId_QuestionId_DisplayOrder",
                table: "QuestionOptions");

            migrationBuilder.DropIndex(
                name: "IX_ProgressGrades_ClassGroupId",
                table: "ProgressGrades");

            migrationBuilder.DropIndex(
                name: "IX_ProgressGrades_TenantId_ClassGroupId_StudentId",
                table: "ProgressGrades");

            migrationBuilder.DropIndex(
                name: "IX_ProgressGrades_TenantId_StudentId",
                table: "ProgressGrades");

            migrationBuilder.DropIndex(
                name: "IX_PasswordResetTokens_TenantId_UserId_ExpiresAt",
                table: "PasswordResetTokens");

            migrationBuilder.DropIndex(
                name: "IX_ParentStudentLinks_TenantId_ParentId_StudentId",
                table: "ParentStudentLinks");

            migrationBuilder.DropIndex(
                name: "IX_ParentStudentLinks_TenantId_StudentId",
                table: "ParentStudentLinks");

            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_TenantId_ProcessedAt_OccurredAt",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_TenantId_UserId_IsRead_CreatedAt",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_NotificationPreferences_TenantId_UserId_Type",
                table: "NotificationPreferences");

            migrationBuilder.DropIndex(
                name: "IX_LedgerEntries_InvoiceId",
                table: "LedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_LedgerEntries_TenantId_IdempotencyKey",
                table: "LedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_LedgerEntries_TenantId_InvoiceId_OccurredAt",
                table: "LedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_LearningMaterials_TenantId_ClassGroupId_ChapterName",
                table: "LearningMaterials");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_TenantId_InvoiceCode",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_TenantId_Status_DueDate",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_TenantId_StudentId_Status",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_InvoiceInstallments_TenantId_InvoiceId_InstallmentNumber",
                table: "InvoiceInstallments");

            migrationBuilder.DropIndex(
                name: "IX_InvoiceInstallments_TenantId_Status_DueDate",
                table: "InvoiceInstallments");

            migrationBuilder.DropIndex(
                name: "IX_GradebookWeightConfigs_TenantId_ClassGroupId",
                table: "GradebookWeightConfigs");

            migrationBuilder.DropIndex(
                name: "IX_GradeAppeals_TenantId_AttemptId",
                table: "GradeAppeals");

            migrationBuilder.DropIndex(
                name: "IX_GradeAppeals_TenantId_Status_CreatedAt",
                table: "GradeAppeals");

            migrationBuilder.DropIndex(
                name: "IX_Exams_SubjectId",
                table: "Exams");

            migrationBuilder.DropIndex(
                name: "IX_Exams_TenantId_CreatedByTeacherId",
                table: "Exams");

            migrationBuilder.DropIndex(
                name: "IX_Exams_TenantId_SubjectId_IsPublished",
                table: "Exams");

            migrationBuilder.DropIndex(
                name: "IX_ExamMatrixRules_ExamId",
                table: "ExamMatrixRules");

            migrationBuilder.DropIndex(
                name: "IX_ExamMatrixRules_TenantId_ExamId_TopicId_Difficulty",
                table: "ExamMatrixRules");

            migrationBuilder.DropIndex(
                name: "IX_ExamAttempts_ExamId",
                table: "ExamAttempts");

            migrationBuilder.DropIndex(
                name: "IX_ExamAttempts_TenantId_ExamId_Status",
                table: "ExamAttempts");

            migrationBuilder.DropIndex(
                name: "IX_ExamAttempts_TenantId_ExamId_StudentId_ActiveSlot",
                table: "ExamAttempts");

            migrationBuilder.DropIndex(
                name: "IX_ExamAttempts_TenantId_Status_ExpiresAt",
                table: "ExamAttempts");

            migrationBuilder.DropIndex(
                name: "IX_ExamAccommodations_TenantId_ExamId_StudentId",
                table: "ExamAccommodations");

            migrationBuilder.DropIndex(
                name: "IX_Enrollments_ClassGroupId",
                table: "Enrollments");

            migrationBuilder.DropIndex(
                name: "IX_Enrollments_TenantId_ClassGroupId_StudentId",
                table: "Enrollments");

            migrationBuilder.DropIndex(
                name: "IX_Enrollments_TenantId_StudentId_Status",
                table: "Enrollments");

            migrationBuilder.DropIndex(
                name: "IX_Courses_TenantId_Code",
                table: "Courses");

            migrationBuilder.DropIndex(
                name: "IX_ClassSessions_ClassGroupId",
                table: "ClassSessions");

            migrationBuilder.DropIndex(
                name: "IX_ClassSessions_ClassroomId",
                table: "ClassSessions");

            migrationBuilder.DropIndex(
                name: "IX_ClassSessions_TenantId_ClassGroupId_StartsAt",
                table: "ClassSessions");

            migrationBuilder.DropIndex(
                name: "IX_ClassSessions_TenantId_ClassroomId_StartsAt_EndsAt",
                table: "ClassSessions");

            migrationBuilder.DropIndex(
                name: "IX_ClassSessions_TenantId_TeacherId_StartsAt_EndsAt",
                table: "ClassSessions");

            migrationBuilder.DropIndex(
                name: "IX_Classrooms_TenantId_Code",
                table: "Classrooms");

            migrationBuilder.DropIndex(
                name: "IX_ClassGroups_TenantId_Code",
                table: "ClassGroups");

            migrationBuilder.DropIndex(
                name: "IX_ClassGroups_TenantId_TeacherId",
                table: "ClassGroups");

            migrationBuilder.DropIndex(
                name: "IX_ClassAnnouncements_TenantId_ClassGroupId_IsPinned_CreatedAt",
                table: "ClassAnnouncements");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_TenantId_EntityName_EntityId",
                table: "AuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_TenantId_OccurredAt",
                table: "AuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_TenantId_UserId",
                table: "AuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AttendanceRecords_ClassSessionId",
                table: "AttendanceRecords");

            migrationBuilder.DropIndex(
                name: "IX_AttendanceRecords_TenantId_ClassSessionId_StudentId",
                table: "AttendanceRecords");

            migrationBuilder.DropIndex(
                name: "IX_AttendanceRecords_TenantId_StudentId",
                table: "AttendanceRecords");

            migrationBuilder.DropIndex(
                name: "IX_AttemptQuestions_AttemptId",
                table: "AttemptQuestions");

            migrationBuilder.DropIndex(
                name: "IX_AttemptQuestions_TenantId_AttemptId_QuestionId",
                table: "AttemptQuestions");

            migrationBuilder.DropIndex(
                name: "IX_AttemptAnswers_AttemptId",
                table: "AttemptAnswers");

            migrationBuilder.DropIndex(
                name: "IX_AttemptAnswers_TenantId_AttemptId_QuestionId",
                table: "AttemptAnswers");

            migrationBuilder.DropIndex(
                name: "IX_AssignmentSubmissions_TenantId_AssignmentId_StudentId",
                table: "AssignmentSubmissions");

            migrationBuilder.DropIndex(
                name: "IX_Assignments_TenantId_ClassGroupId_DueAt",
                table: "Assignments");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Topics");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "SuspiciousActivityLogs");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Subjects");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "RefundApprovalRequests");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "QuestionOptions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "ProgressGrades");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "PasswordResetTokens");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "ParentStudentLinks");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "NotificationPreferences");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "LedgerEntries");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "LearningMaterials");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "InvoiceInstallments");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "GradebookWeightConfigs");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "GradeAppeals");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Exams");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "ExamMatrixRules");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "ExamAttempts");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "ExamAccommodations");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Enrollments");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "ClassSessions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Classrooms");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "ClassGroups");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "ClassAnnouncements");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "AuditLogs");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "AttemptQuestions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "AttemptAnswers");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "AssignmentSubmissions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Assignments");

            migrationBuilder.CreateIndex(
                name: "IX_Users_NormalizedEmail",
                table: "Users",
                column: "NormalizedEmail",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_Role",
                table: "Users",
                column: "Role");

            migrationBuilder.CreateIndex(
                name: "IX_Topics_SubjectId_Name",
                table: "Topics",
                columns: new[] { "SubjectId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_SuspiciousActivityLogs_AttemptId_OccurredAt",
                table: "SuspiciousActivityLogs",
                columns: new[] { "AttemptId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Subjects_Code",
                table: "Subjects",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefundApprovalRequests_InvoiceId",
                table: "RefundApprovalRequests",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_RefundApprovalRequests_Status_CreatedAt",
                table: "RefundApprovalRequests",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_UserId_FamilyId",
                table: "RefreshTokens",
                columns: new[] { "UserId", "FamilyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Questions_CreatedByTeacherId",
                table: "Questions",
                column: "CreatedByTeacherId");

            migrationBuilder.CreateIndex(
                name: "IX_Questions_SubjectId_TopicId_Difficulty",
                table: "Questions",
                columns: new[] { "SubjectId", "TopicId", "Difficulty" });

            migrationBuilder.CreateIndex(
                name: "IX_QuestionOptions_QuestionId_DisplayOrder",
                table: "QuestionOptions",
                columns: new[] { "QuestionId", "DisplayOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_ProgressGrades_ClassGroupId_StudentId",
                table: "ProgressGrades",
                columns: new[] { "ClassGroupId", "StudentId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProgressGrades_StudentId",
                table: "ProgressGrades",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_PasswordResetTokens_UserId_ExpiresAt",
                table: "PasswordResetTokens",
                columns: new[] { "UserId", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ParentStudentLinks_ParentId_StudentId",
                table: "ParentStudentLinks",
                columns: new[] { "ParentId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ParentStudentLinks_StudentId",
                table: "ParentStudentLinks",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_ProcessedAt_OccurredAt",
                table: "OutboxMessages",
                columns: new[] { "ProcessedAt", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_UserId_IsRead_CreatedAt",
                table: "Notifications",
                columns: new[] { "UserId", "IsRead", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationPreferences_UserId_Type",
                table: "NotificationPreferences",
                columns: new[] { "UserId", "Type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_IdempotencyKey",
                table: "LedgerEntries",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_InvoiceId_OccurredAt",
                table: "LedgerEntries",
                columns: new[] { "InvoiceId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LearningMaterials_ClassGroupId_ChapterName",
                table: "LearningMaterials",
                columns: new[] { "ClassGroupId", "ChapterName" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_InvoiceCode",
                table: "Invoices",
                column: "InvoiceCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_StudentId_Status",
                table: "Invoices",
                columns: new[] { "StudentId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceInstallments_InvoiceId_InstallmentNumber",
                table: "InvoiceInstallments",
                columns: new[] { "InvoiceId", "InstallmentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceInstallments_Status_DueDate",
                table: "InvoiceInstallments",
                columns: new[] { "Status", "DueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_GradebookWeightConfigs_ClassGroupId",
                table: "GradebookWeightConfigs",
                column: "ClassGroupId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GradeAppeals_AttemptId",
                table: "GradeAppeals",
                column: "AttemptId");

            migrationBuilder.CreateIndex(
                name: "IX_GradeAppeals_Status_CreatedAt",
                table: "GradeAppeals",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Exams_CreatedByTeacherId",
                table: "Exams",
                column: "CreatedByTeacherId");

            migrationBuilder.CreateIndex(
                name: "IX_Exams_SubjectId_IsPublished",
                table: "Exams",
                columns: new[] { "SubjectId", "IsPublished" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamMatrixRules_ExamId_TopicId_Difficulty",
                table: "ExamMatrixRules",
                columns: new[] { "ExamId", "TopicId", "Difficulty" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamAttempts_ExamId_Status",
                table: "ExamAttempts",
                columns: new[] { "ExamId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamAttempts_ExamId_StudentId_ActiveSlot",
                table: "ExamAttempts",
                columns: new[] { "ExamId", "StudentId", "ActiveSlot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamAttempts_Status_ExpiresAt",
                table: "ExamAttempts",
                columns: new[] { "Status", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamAccommodations_ExamId_StudentId",
                table: "ExamAccommodations",
                columns: new[] { "ExamId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_ClassGroupId_StudentId",
                table: "Enrollments",
                columns: new[] { "ClassGroupId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_StudentId_Status",
                table: "Enrollments",
                columns: new[] { "StudentId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Courses_Code",
                table: "Courses",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassSessions_ClassGroupId_StartsAt",
                table: "ClassSessions",
                columns: new[] { "ClassGroupId", "StartsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ClassSessions_ClassroomId_StartsAt_EndsAt",
                table: "ClassSessions",
                columns: new[] { "ClassroomId", "StartsAt", "EndsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ClassSessions_TeacherId_StartsAt_EndsAt",
                table: "ClassSessions",
                columns: new[] { "TeacherId", "StartsAt", "EndsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Classrooms_Code",
                table: "Classrooms",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassGroups_Code",
                table: "ClassGroups",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassGroups_TeacherId",
                table: "ClassGroups",
                column: "TeacherId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassAnnouncements_ClassGroupId_IsPinned_CreatedAt",
                table: "ClassAnnouncements",
                columns: new[] { "ClassGroupId", "IsPinned", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EntityName_EntityId",
                table: "AuditLogs",
                columns: new[] { "EntityName", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_OccurredAt",
                table: "AuditLogs",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_UserId",
                table: "AuditLogs",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_ClassSessionId_StudentId",
                table: "AttendanceRecords",
                columns: new[] { "ClassSessionId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_StudentId",
                table: "AttendanceRecords",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_AttemptQuestions_AttemptId_QuestionId",
                table: "AttemptQuestions",
                columns: new[] { "AttemptId", "QuestionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttemptAnswers_AttemptId_QuestionId",
                table: "AttemptAnswers",
                columns: new[] { "AttemptId", "QuestionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentSubmissions_AssignmentId_StudentId",
                table: "AssignmentSubmissions",
                columns: new[] { "AssignmentId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Assignments_ClassGroupId_DueAt",
                table: "Assignments",
                columns: new[] { "ClassGroupId", "DueAt" });
        }
    }
}
