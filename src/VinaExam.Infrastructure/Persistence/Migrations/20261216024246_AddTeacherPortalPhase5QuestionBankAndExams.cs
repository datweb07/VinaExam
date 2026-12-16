using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTeacherPortalPhase5QuestionBankAndExams : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AudioUrl",
                table: "Questions",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FolderId",
                table: "Questions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxAudioPlays",
                table: "Questions",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<string>(
                name: "ShareScope",
                table: "Questions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Tenant");

            migrationBuilder.CreateTable(
                name: "QuestionFolders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    SubjectId = table.Column<Guid>(type: "uuid", nullable: true),
                    ParentFolderId = table.Column<Guid>(type: "uuid", nullable: true),
                    OwnerTeacherId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShareScope = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "Private"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuestionFolders", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Questions_TenantId_FolderId",
                table: "Questions",
                columns: new[] { "TenantId", "FolderId" });

            migrationBuilder.CreateIndex(
                name: "IX_Questions_TenantId_ShareScope",
                table: "Questions",
                columns: new[] { "TenantId", "ShareScope" });

            migrationBuilder.CreateIndex(
                name: "IX_QuestionFolders_TenantId_OwnerTeacherId",
                table: "QuestionFolders",
                columns: new[] { "TenantId", "OwnerTeacherId" });

            migrationBuilder.CreateIndex(
                name: "IX_QuestionFolders_TenantId_SubjectId",
                table: "QuestionFolders",
                columns: new[] { "TenantId", "SubjectId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QuestionFolders");

            migrationBuilder.DropIndex(
                name: "IX_Questions_TenantId_FolderId",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_Questions_TenantId_ShareScope",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "AudioUrl",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "FolderId",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "MaxAudioPlays",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "ShareScope",
                table: "Questions");
        }
    }
}
