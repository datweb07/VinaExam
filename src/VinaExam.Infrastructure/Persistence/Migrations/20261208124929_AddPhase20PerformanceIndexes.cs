using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase20PerformanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Users_TenantId_CreatedAt_Id",
                table: "Users",
                columns: new[] { "TenantId", "CreatedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_Users_TenantId_DeletedAt_Trash_Partial",
                table: "Users",
                columns: new[] { "TenantId", "DeletedAt" },
                descending: new[] { false, true },
                filter: "\"IsDeleted\" = true");

            migrationBuilder.CreateIndex(
                name: "IX_Users_TenantId_Role_Status_IsActive",
                table: "Users",
                columns: new[] { "TenantId", "Role", "Status", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_Users_TenantId_Status_CreatedAt",
                table: "Users",
                columns: new[] { "TenantId", "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_Status_LockedAt",
                table: "Tenants",
                columns: new[] { "Status", "LockedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_Status_PlanExpiresAt",
                table: "Tenants",
                columns: new[] { "Status", "PlanExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_Status_PlanType_TrialEndsAt",
                table: "Tenants",
                columns: new[] { "Status", "PlanType", "TrialEndsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantInvitations_TenantId_CreatedAt",
                table: "TenantInvitations",
                columns: new[] { "TenantId", "CreatedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_FamilyId_RevokedAt",
                table: "RefreshTokens",
                columns: new[] { "FamilyId", "RevokedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_TenantId_Active_Partial",
                table: "RefreshTokens",
                column: "TenantId",
                filter: "\"RevokedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Questions_TenantId_CreatedAt_Active_Partial",
                table: "Questions",
                columns: new[] { "TenantId", "CreatedAt", "Id" },
                descending: new[] { false, true, true },
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Questions_TenantId_DeletedAt_Trash_Partial",
                table: "Questions",
                columns: new[] { "TenantId", "DeletedAt" },
                descending: new[] { false, true },
                filter: "\"IsDeleted\" = true");

            migrationBuilder.CreateIndex(
                name: "IX_Questions_TenantId_SubjectId_TopicId_Type",
                table: "Questions",
                columns: new[] { "TenantId", "SubjectId", "TopicId", "Type" });

            migrationBuilder.CreateIndex(
                name: "IX_ProgressGrades_TenantId_StudentId_GradedAt_Id",
                table: "ProgressGrades",
                columns: new[] { "TenantId", "StudentId", "GradedAt", "Id" },
                descending: new[] { false, false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformSubscriptionInvoices_Status_CreatedAt",
                table: "PlatformSubscriptionInvoices",
                columns: new[] { "Status", "CreatedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_Pending_Type_OccurredAt_Partial",
                table: "OutboxMessages",
                columns: new[] { "Type", "OccurredAt", "Id" },
                filter: "\"ProcessedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_TenantId_OccurredAt_Id",
                table: "LedgerEntries",
                columns: new[] { "TenantId", "OccurredAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_TenantId_Type_OccurredAt",
                table: "LedgerEntries",
                columns: new[] { "TenantId", "Type", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_TenantId_ClassGroupId",
                table: "Invoices",
                columns: new[] { "TenantId", "ClassGroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_TenantId_CreatedAt_Id",
                table: "Invoices",
                columns: new[] { "TenantId", "CreatedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_GradeAppeals_TenantId_StudentId_CreatedAt",
                table: "GradeAppeals",
                columns: new[] { "TenantId", "StudentId", "CreatedAt" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Exams_TenantId_AssignedClassGroupId",
                table: "Exams",
                columns: new[] { "TenantId", "AssignedClassGroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_Exams_TenantId_CreatedAt_Id",
                table: "Exams",
                columns: new[] { "TenantId", "CreatedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_Exams_TenantId_DeletedAt_Trash_Partial",
                table: "Exams",
                columns: new[] { "TenantId", "DeletedAt" },
                descending: new[] { false, true },
                filter: "\"IsDeleted\" = true");

            migrationBuilder.CreateIndex(
                name: "IX_Exams_TenantId_IsPublished_CreatedAt_Id",
                table: "Exams",
                columns: new[] { "TenantId", "IsPublished", "CreatedAt", "Id" },
                descending: new[] { false, false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_ExamAttempts_InProgress_ExpiresAt_Partial",
                table: "ExamAttempts",
                columns: new[] { "Status", "ExpiresAt", "Id" },
                filter: "\"Status\" = 'InProgress'");

            migrationBuilder.CreateIndex(
                name: "IX_ExamAttempts_TenantId_Flagged_Partial",
                table: "ExamAttempts",
                columns: new[] { "TenantId", "SuspicionScore", "ExamId" },
                descending: new[] { false, true, false },
                filter: "\"FlaggedForReview\" = true OR \"SuspiciousEventCount\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_ExamAttempts_TenantId_StudentId_Status_SubmittedAt_Id",
                table: "ExamAttempts",
                columns: new[] { "TenantId", "StudentId", "Status", "SubmittedAt", "Id" },
                descending: new[] { false, false, false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_TenantId_ClassGroupId_Status",
                table: "Enrollments",
                columns: new[] { "TenantId", "ClassGroupId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Courses_TenantId_DeletedAt_Trash_Partial",
                table: "Courses",
                columns: new[] { "TenantId", "DeletedAt" },
                descending: new[] { false, true },
                filter: "\"IsDeleted\" = true");

            migrationBuilder.CreateIndex(
                name: "IX_ClassSessions_TenantId_StartsAt_EndsAt",
                table: "ClassSessions",
                columns: new[] { "TenantId", "StartsAt", "EndsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ClassJoinCodes_TenantId_ClassGroupId_CreatedAt",
                table: "ClassJoinCodes",
                columns: new[] { "TenantId", "ClassGroupId", "CreatedAt" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_ClassGroups_TenantId_CourseId",
                table: "ClassGroups",
                columns: new[] { "TenantId", "CourseId" });

            migrationBuilder.CreateIndex(
                name: "IX_ClassGroups_TenantId_DeletedAt_Trash_Partial",
                table: "ClassGroups",
                columns: new[] { "TenantId", "DeletedAt" },
                descending: new[] { false, true },
                filter: "\"IsDeleted\" = true");

            migrationBuilder.CreateIndex(
                name: "IX_ClassGroups_TenantId_StartDate",
                table: "ClassGroups",
                columns: new[] { "TenantId", "StartDate" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_OccurredAt_Id",
                table: "AuditLogs",
                columns: new[] { "OccurredAt", "Id" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_TenantId_Action_OccurredAt_Id",
                table: "AuditLogs",
                columns: new[] { "TenantId", "Action", "OccurredAt", "Id" },
                descending: new[] { false, false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_TenantId_UserId_OccurredAt_Id",
                table: "AuditLogs",
                columns: new[] { "TenantId", "UserId", "OccurredAt", "Id" },
                descending: new[] { false, false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_AttemptAnswers_TenantId_ManualGrading_Partial",
                table: "AttemptAnswers",
                columns: new[] { "TenantId", "RequiresManualGrading" },
                filter: "\"RequiresManualGrading\" = true OR \"ManuallyGradedAt\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_TenantId_CreatedAt_Id",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_TenantId_DeletedAt_Trash_Partial",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_TenantId_Role_Status_IsActive",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_TenantId_Status_CreatedAt",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Tenants_Status_LockedAt",
                table: "Tenants");

            migrationBuilder.DropIndex(
                name: "IX_Tenants_Status_PlanExpiresAt",
                table: "Tenants");

            migrationBuilder.DropIndex(
                name: "IX_Tenants_Status_PlanType_TrialEndsAt",
                table: "Tenants");

            migrationBuilder.DropIndex(
                name: "IX_TenantInvitations_TenantId_CreatedAt",
                table: "TenantInvitations");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_FamilyId_RevokedAt",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_TenantId_Active_Partial",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_Questions_TenantId_CreatedAt_Active_Partial",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_Questions_TenantId_DeletedAt_Trash_Partial",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_Questions_TenantId_SubjectId_TopicId_Type",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_ProgressGrades_TenantId_StudentId_GradedAt_Id",
                table: "ProgressGrades");

            migrationBuilder.DropIndex(
                name: "IX_PlatformSubscriptionInvoices_Status_CreatedAt",
                table: "PlatformSubscriptionInvoices");

            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_Pending_Type_OccurredAt_Partial",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_LedgerEntries_TenantId_OccurredAt_Id",
                table: "LedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_LedgerEntries_TenantId_Type_OccurredAt",
                table: "LedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_TenantId_ClassGroupId",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_TenantId_CreatedAt_Id",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_GradeAppeals_TenantId_StudentId_CreatedAt",
                table: "GradeAppeals");

            migrationBuilder.DropIndex(
                name: "IX_Exams_TenantId_AssignedClassGroupId",
                table: "Exams");

            migrationBuilder.DropIndex(
                name: "IX_Exams_TenantId_CreatedAt_Id",
                table: "Exams");

            migrationBuilder.DropIndex(
                name: "IX_Exams_TenantId_DeletedAt_Trash_Partial",
                table: "Exams");

            migrationBuilder.DropIndex(
                name: "IX_Exams_TenantId_IsPublished_CreatedAt_Id",
                table: "Exams");

            migrationBuilder.DropIndex(
                name: "IX_ExamAttempts_InProgress_ExpiresAt_Partial",
                table: "ExamAttempts");

            migrationBuilder.DropIndex(
                name: "IX_ExamAttempts_TenantId_Flagged_Partial",
                table: "ExamAttempts");

            migrationBuilder.DropIndex(
                name: "IX_ExamAttempts_TenantId_StudentId_Status_SubmittedAt_Id",
                table: "ExamAttempts");

            migrationBuilder.DropIndex(
                name: "IX_Enrollments_TenantId_ClassGroupId_Status",
                table: "Enrollments");

            migrationBuilder.DropIndex(
                name: "IX_Courses_TenantId_DeletedAt_Trash_Partial",
                table: "Courses");

            migrationBuilder.DropIndex(
                name: "IX_ClassSessions_TenantId_StartsAt_EndsAt",
                table: "ClassSessions");

            migrationBuilder.DropIndex(
                name: "IX_ClassJoinCodes_TenantId_ClassGroupId_CreatedAt",
                table: "ClassJoinCodes");

            migrationBuilder.DropIndex(
                name: "IX_ClassGroups_TenantId_CourseId",
                table: "ClassGroups");

            migrationBuilder.DropIndex(
                name: "IX_ClassGroups_TenantId_DeletedAt_Trash_Partial",
                table: "ClassGroups");

            migrationBuilder.DropIndex(
                name: "IX_ClassGroups_TenantId_StartDate",
                table: "ClassGroups");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_OccurredAt_Id",
                table: "AuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_TenantId_Action_OccurredAt_Id",
                table: "AuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_TenantId_UserId_OccurredAt_Id",
                table: "AuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AttemptAnswers_TenantId_ManualGrading_Partial",
                table: "AttemptAnswers");
        }
    }
}
