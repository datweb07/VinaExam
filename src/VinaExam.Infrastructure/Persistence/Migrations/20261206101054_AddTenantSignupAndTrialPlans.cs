using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantSignupAndTrialPlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OrganizationType",
                table: "Tenants",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlanType",
                table: "Tenants",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "Standard");

            migrationBuilder.AddColumn<string>(
                name: "Province",
                table: "Tenants",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "TrialEndsAt",
                table: "Tenants",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "TrialReminderSentAt",
                table: "Tenants",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Website",
                table: "Tenants",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TenantSignupRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReferenceCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CenterName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    OrganizationType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ExpectedStudents = table.Column<int>(type: "integer", nullable: false),
                    Province = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Website = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    DesiredSlug = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RepresentativeName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RepresentativeEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    RepresentativePhone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    PreferredLocale = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    TermsVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    TermsAcceptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    VerificationTokenHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    VerificationTokenExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    VerificationResendCount = table.Column<int>(type: "integer", nullable: false),
                    LastVerificationSentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ApprovedTenantId = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedPlanType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    RejectionReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ReviewedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantSignupRequests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TenantSignupStatusHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SignupRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    FromStatus = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ToStatus = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ChangedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantSignupStatusHistories", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenantSignupRequests_DesiredSlug",
                table: "TenantSignupRequests",
                column: "DesiredSlug");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSignupRequests_NormalizedEmail",
                table: "TenantSignupRequests",
                column: "NormalizedEmail");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSignupRequests_ReferenceCode",
                table: "TenantSignupRequests",
                column: "ReferenceCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantSignupRequests_Status_CreatedAt",
                table: "TenantSignupRequests",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantSignupRequests_VerificationTokenHash",
                table: "TenantSignupRequests",
                column: "VerificationTokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantSignupStatusHistories_SignupRequestId_OccurredAt",
                table: "TenantSignupStatusHistories",
                columns: new[] { "SignupRequestId", "OccurredAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TenantSignupRequests");

            migrationBuilder.DropTable(
                name: "TenantSignupStatusHistories");

            migrationBuilder.DropColumn(
                name: "OrganizationType",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "PlanType",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "Province",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "TrialEndsAt",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "TrialReminderSentAt",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "Website",
                table: "Tenants");
        }
    }
}
