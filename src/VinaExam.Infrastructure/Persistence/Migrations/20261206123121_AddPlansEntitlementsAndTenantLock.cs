using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlansEntitlementsAndTenantLock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LockReason",
                table: "Tenants",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LockedAt",
                table: "Tenants",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PlanExpiresAt",
                table: "Tenants",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PlanId",
                table: "Tenants",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PreventAutoPurge",
                table: "Tenants",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "TrialRemindersSentMask",
                table: "Tenants",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "Plans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PlanType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    MonthlyPriceVnd = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    YearlyPriceVnd = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    MonthlyPriceUsd = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    YearlyPriceUsd = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TrialDays = table.Column<int>(type: "integer", nullable: false),
                    MaxUsers = table.Column<int>(type: "integer", nullable: false),
                    MaxStorageBytes = table.Column<long>(type: "bigint", nullable: false),
                    AiMonthlyRequests = table.Column<int>(type: "integer", nullable: false),
                    FeaturesCsv = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    IsPopular = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Plans", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Plans_Code",
                table: "Plans",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Plans_DisplayOrder",
                table: "Plans",
                column: "DisplayOrder");

            // Seed default Free / Pro / Max plan catalog idempotently for both dev and prod databases.
            migrationBuilder.Sql("""
                INSERT INTO "Plans"
                    ("Id", "Code", "Name", "PlanType", "MonthlyPriceVnd", "YearlyPriceVnd", "MonthlyPriceUsd", "YearlyPriceUsd", "TrialDays", "MaxUsers", "MaxStorageBytes", "AiMonthlyRequests", "FeaturesCsv", "IsPopular", "IsActive", "DisplayOrder", "CreatedAt")
                VALUES
                    ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1', 'free', 'Free', 'Trial', 0.00, 0.00, 0.00, 0.00, 7, 50, 536870912, 0, 'exam.core,lms.core,billing.vietqr,import.csv,reports.csv', FALSE, TRUE, 1, NOW()),
                    ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2', 'pro', 'Pro', 'Standard', 499000.00, 4790000.00, 19.00, 182.00, 7, 500, 10737418240, 0, 'exam.core,lms.core,billing.vietqr,billing.sepay,import.csv,reports.csv,branding.whitelabel,certificates.pdf,analytics.item_analysis', TRUE, TRUE, 2, NOW()),
                    ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa3', 'max', 'Max', 'Enterprise', 1290000.00, 12384000.00, 49.00, 470.00, 7, 5000, 107374182400, 500, 'exam.core,lms.core,billing.vietqr,billing.sepay,import.csv,reports.csv,branding.whitelabel,certificates.pdf,analytics.item_analysis,ai.question_gen,ai.essay_assist,ai.study_plan,support.priority', FALSE, TRUE, 3, NOW())
                ON CONFLICT ("Id") DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Plans");

            migrationBuilder.DropColumn(
                name: "LockReason",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "LockedAt",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "PlanExpiresAt",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "PlanId",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "PreventAutoPurge",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "TrialRemindersSentMask",
                table: "Tenants");
        }
    }
}
