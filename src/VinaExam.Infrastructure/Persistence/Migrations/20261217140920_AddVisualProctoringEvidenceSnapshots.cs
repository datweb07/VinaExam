using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddVisualProctoringEvidenceSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CaptureMode",
                table: "SuspiciousActivityLogs",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SnapshotDataUrl",
                table: "SuspiciousActivityLogs",
                type: "character varying(200000)",
                maxLength: 200000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequireScreenProctoring",
                table: "Exams",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ParentTeacherThreads",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParentUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    TeacherUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    LastMessageAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ParentUnreadCount = table.Column<int>(type: "integer", nullable: false),
                    TeacherUnreadCount = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ParentTeacherThreads", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ParentTeacherMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ThreadId = table.Column<Guid>(type: "uuid", nullable: false),
                    SenderUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SenderRole = table.Column<int>(type: "integer", nullable: false),
                    Body = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ParentTeacherMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ParentTeacherMessages_ParentTeacherThreads_ThreadId",
                        column: x => x.ThreadId,
                        principalTable: "ParentTeacherThreads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ParentTeacherMessages_TenantId_ThreadId_SentAt",
                table: "ParentTeacherMessages",
                columns: new[] { "TenantId", "ThreadId", "SentAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ParentTeacherMessages_ThreadId",
                table: "ParentTeacherMessages",
                column: "ThreadId");

            migrationBuilder.CreateIndex(
                name: "IX_ParentTeacherThreads_TenantId_ParentUserId_LastMessageAt",
                table: "ParentTeacherThreads",
                columns: new[] { "TenantId", "ParentUserId", "LastMessageAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ParentTeacherThreads_TenantId_StudentId",
                table: "ParentTeacherThreads",
                columns: new[] { "TenantId", "StudentId" });

            migrationBuilder.CreateIndex(
                name: "IX_ParentTeacherThreads_TenantId_TeacherUserId_LastMessageAt",
                table: "ParentTeacherThreads",
                columns: new[] { "TenantId", "TeacherUserId", "LastMessageAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ParentTeacherMessages");

            migrationBuilder.DropTable(
                name: "ParentTeacherThreads");

            migrationBuilder.DropColumn(
                name: "CaptureMode",
                table: "SuspiciousActivityLogs");

            migrationBuilder.DropColumn(
                name: "SnapshotDataUrl",
                table: "SuspiciousActivityLogs");

            migrationBuilder.DropColumn(
                name: "RequireScreenProctoring",
                table: "Exams");
        }
    }
}
