using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase22ExamDayOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ResultsPublishedAt",
                table: "Exams",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ResultsPublishedByUserId",
                table: "Exams",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ActiveSessionToken",
                table: "ExamAttempts",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IncidentNotes",
                table: "ExamAttempts",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastClientIp",
                table: "ExamAttempts",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastHeartbeatAt",
                table: "ExamAttempts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastUserAgent",
                table: "ExamAttempts",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ScoreAdjustmentDelta",
                table: "ExamAttempts",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "ScoreAdjustmentReason",
                table: "ExamAttempts",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerificationCode",
                table: "ExamAttempts",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AttemptInterventions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExamId = table.Column<Guid>(type: "uuid", nullable: false),
                    AttemptId = table.Column<Guid>(type: "uuid", nullable: true),
                    TargetStudentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Action = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    DeltaMinutes = table.Column<int>(type: "integer", nullable: true),
                    ScoreDelta = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    PerformedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    PerformedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttemptInterventions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExamAttempts_VerificationCode_Unique",
                table: "ExamAttempts",
                column: "VerificationCode",
                unique: true,
                filter: "\"VerificationCode\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AttemptInterventions_TenantId_AttemptId_PerformedAt",
                table: "AttemptInterventions",
                columns: new[] { "TenantId", "AttemptId", "PerformedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AttemptInterventions_TenantId_ExamId_PerformedAt",
                table: "AttemptInterventions",
                columns: new[] { "TenantId", "ExamId", "PerformedAt" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_AttemptInterventions_TenantId_IdempotencyKey_Unique",
                table: "AttemptInterventions",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true,
                filter: "\"IdempotencyKey\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AttemptInterventions");

            migrationBuilder.DropIndex(
                name: "IX_ExamAttempts_VerificationCode_Unique",
                table: "ExamAttempts");

            migrationBuilder.DropColumn(
                name: "ResultsPublishedAt",
                table: "Exams");

            migrationBuilder.DropColumn(
                name: "ResultsPublishedByUserId",
                table: "Exams");

            migrationBuilder.DropColumn(
                name: "ActiveSessionToken",
                table: "ExamAttempts");

            migrationBuilder.DropColumn(
                name: "IncidentNotes",
                table: "ExamAttempts");

            migrationBuilder.DropColumn(
                name: "LastClientIp",
                table: "ExamAttempts");

            migrationBuilder.DropColumn(
                name: "LastHeartbeatAt",
                table: "ExamAttempts");

            migrationBuilder.DropColumn(
                name: "LastUserAgent",
                table: "ExamAttempts");

            migrationBuilder.DropColumn(
                name: "ScoreAdjustmentDelta",
                table: "ExamAttempts");

            migrationBuilder.DropColumn(
                name: "ScoreAdjustmentReason",
                table: "ExamAttempts");

            migrationBuilder.DropColumn(
                name: "VerificationCode",
                table: "ExamAttempts");
        }
    }
}
