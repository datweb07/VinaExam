using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCourseContentAndFileLibrary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "LearningMaterialId",
                table: "StudentMaterialProgresses",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "ContentItemId",
                table: "StudentMaterialProgresses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SubmissionCount",
                table: "AssignmentSubmissions",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "IsSuperseded",
                table: "AssignmentSubmissionAttachments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "AllowedFileExtensions",
                table: "Assignments",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AllowedSubmissionKinds",
                table: "Assignments",
                type: "integer",
                nullable: false,
                defaultValue: 7);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CutoffAt",
                table: "Assignments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDraft",
                table: "Assignments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "MaxFiles",
                table: "Assignments",
                type: "integer",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<int>(
                name: "MaxSubmissions",
                table: "Assignments",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "OnlyForOverrides",
                table: "Assignments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "OpensAt",
                table: "Assignments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AssignmentOverrides",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: true),
                    StudyGroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    DueAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CutoffAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ExtraSubmissions = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssignmentOverrides", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssignmentOverrides_Assignments_AssignmentId",
                        column: x => x.AssignmentId,
                        principalTable: "Assignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AssignmentSubmissionVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    VersionNumber = table.Column<int>(type: "integer", nullable: false),
                    TextContent = table.Column<string>(type: "text", nullable: true),
                    FileUrl = table.Column<string>(type: "text", nullable: true),
                    FilesJson = table.Column<string>(type: "jsonb", nullable: false),
                    IsLate = table.Column<bool>(type: "boolean", nullable: false),
                    SubmittedByStudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssignmentSubmissionVersions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ClassContentLayouts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    AppliedTemplateId = table.Column<Guid>(type: "uuid", nullable: true),
                    AppliedTemplateVersion = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassContentLayouts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ClassContentSections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false),
                    AvailableFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LessonPlanItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    TemplateKey = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassContentSections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClassContentSections_ClassGroups_ClassGroupId",
                        column: x => x.ClassGroupId,
                        principalTable: "ClassGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CourseContentTemplates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CourseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    SnapshotJson = table.Column<string>(type: "jsonb", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CourseContentTemplates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CourseContentTemplates_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FileAssets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    UploadedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    FileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256Hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    StorageKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FileAssets", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StudentCoursePreferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsPinned = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false),
                    LastOpenedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentCoursePreferences", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SubmissionComments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    AuthorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Body = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubmissionComments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SubmissionComments_Assignments_AssignmentId",
                        column: x => x.AssignmentId,
                        principalTable: "Assignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ClassContentItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    SectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ReferenceId = table.Column<Guid>(type: "uuid", nullable: true),
                    Title = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    Body = table.Column<string>(type: "text", nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    Indent = table.Column<int>(type: "integer", nullable: false),
                    Visibility = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    AvailableFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AvailableUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletionRule = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CompletionMinScore = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    RestrictedToStudyGroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    TemplateKey = table.Column<Guid>(type: "uuid", nullable: true),
                    TemplateHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ArchivedReferenceOnRemoval = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassContentItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClassContentItems_ClassContentSections_SectionId",
                        column: x => x.SectionId,
                        principalTable: "ClassContentSections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FileAssetUsages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    FileAssetId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FileAssetUsages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FileAssetUsages_FileAssets_FileAssetId",
                        column: x => x.FileAssetId,
                        principalTable: "FileAssets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ContentItemPrerequisites",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequiredItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequiredSectionId = table.Column<Guid>(type: "uuid", nullable: true),
                    MinScore = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentItemPrerequisites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContentItemPrerequisites_ClassContentItems_ItemId",
                        column: x => x.ItemId,
                        principalTable: "ClassContentItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudentMaterialProgresses_TenantId_StudentId_ContentItemId",
                table: "StudentMaterialProgresses",
                columns: new[] { "TenantId", "StudentId", "ContentItemId" },
                unique: true,
                filter: "\"ContentItemId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentOverrides_AssignmentId",
                table: "AssignmentOverrides",
                column: "AssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentOverrides_TenantId_AssignmentId_StudentId",
                table: "AssignmentOverrides",
                columns: new[] { "TenantId", "AssignmentId", "StudentId" },
                unique: true,
                filter: "\"StudentId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentOverrides_TenantId_AssignmentId_StudyGroupId",
                table: "AssignmentOverrides",
                columns: new[] { "TenantId", "AssignmentId", "StudyGroupId" },
                unique: true,
                filter: "\"StudyGroupId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentSubmissionVersions_TenantId_AssignmentId_StudentI~",
                table: "AssignmentSubmissionVersions",
                columns: new[] { "TenantId", "AssignmentId", "StudentId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassContentItems_ReferenceId",
                table: "ClassContentItems",
                column: "ReferenceId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassContentItems_SectionId",
                table: "ClassContentItems",
                column: "SectionId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassContentItems_TenantId_ClassGroupId_SectionId_SortOrder",
                table: "ClassContentItems",
                columns: new[] { "TenantId", "ClassGroupId", "SectionId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_ClassContentItems_TenantId_ClassGroupId_Type_ReferenceId",
                table: "ClassContentItems",
                columns: new[] { "TenantId", "ClassGroupId", "Type", "ReferenceId" },
                unique: true,
                filter: "\"ReferenceId\" IS NOT NULL AND NOT \"IsDeleted\"");

            migrationBuilder.CreateIndex(
                name: "IX_ClassContentLayouts_TenantId_ClassGroupId",
                table: "ClassContentLayouts",
                columns: new[] { "TenantId", "ClassGroupId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassContentSections_ClassGroupId",
                table: "ClassContentSections",
                column: "ClassGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassContentSections_TenantId_ClassGroupId_SortOrder",
                table: "ClassContentSections",
                columns: new[] { "TenantId", "ClassGroupId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_ContentItemPrerequisites_ItemId",
                table: "ContentItemPrerequisites",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ContentItemPrerequisites_TenantId_ClassGroupId",
                table: "ContentItemPrerequisites",
                columns: new[] { "TenantId", "ClassGroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_CourseContentTemplates_CourseId",
                table: "CourseContentTemplates",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseContentTemplates_TenantId_CourseId",
                table: "CourseContentTemplates",
                columns: new[] { "TenantId", "CourseId" },
                unique: true,
                filter: "NOT \"IsDeleted\"");

            migrationBuilder.CreateIndex(
                name: "IX_FileAssets_TenantId_UploadedByUserId_CreatedAt",
                table: "FileAssets",
                columns: new[] { "TenantId", "UploadedByUserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_FileAssetUsages_FileAssetId_OwnerType_OwnerId",
                table: "FileAssetUsages",
                columns: new[] { "FileAssetId", "OwnerType", "OwnerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FileAssetUsages_TenantId_OwnerType_OwnerId",
                table: "FileAssetUsages",
                columns: new[] { "TenantId", "OwnerType", "OwnerId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentCoursePreferences_TenantId_StudentId_ClassGroupId",
                table: "StudentCoursePreferences",
                columns: new[] { "TenantId", "StudentId", "ClassGroupId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionComments_AssignmentId",
                table: "SubmissionComments",
                column: "AssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionComments_TenantId_AssignmentId_StudentId_CreatedAt",
                table: "SubmissionComments",
                columns: new[] { "TenantId", "AssignmentId", "StudentId", "CreatedAt" });

            // The counter was never increased by uploads before, so start it from the files that really exist.
            migrationBuilder.Sql("""
                UPDATE "Tenants" AS t
                SET "StorageUsedBytes" = f.total
                FROM (SELECT "TenantId", SUM("SizeBytes")::bigint AS total
                      FROM "AssignmentSubmissionAttachments" GROUP BY "TenantId") AS f
                WHERE f."TenantId" = t."Id" AND t."StorageUsedBytes" < f.total;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssignmentOverrides");

            migrationBuilder.DropTable(
                name: "AssignmentSubmissionVersions");

            migrationBuilder.DropTable(
                name: "ClassContentLayouts");

            migrationBuilder.DropTable(
                name: "ContentItemPrerequisites");

            migrationBuilder.DropTable(
                name: "CourseContentTemplates");

            migrationBuilder.DropTable(
                name: "FileAssetUsages");

            migrationBuilder.DropTable(
                name: "StudentCoursePreferences");

            migrationBuilder.DropTable(
                name: "SubmissionComments");

            migrationBuilder.DropTable(
                name: "ClassContentItems");

            migrationBuilder.DropTable(
                name: "FileAssets");

            migrationBuilder.DropTable(
                name: "ClassContentSections");

            migrationBuilder.DropIndex(
                name: "IX_StudentMaterialProgresses_TenantId_StudentId_ContentItemId",
                table: "StudentMaterialProgresses");

            migrationBuilder.DropColumn(
                name: "ContentItemId",
                table: "StudentMaterialProgresses");

            migrationBuilder.DropColumn(
                name: "SubmissionCount",
                table: "AssignmentSubmissions");

            migrationBuilder.DropColumn(
                name: "IsSuperseded",
                table: "AssignmentSubmissionAttachments");

            migrationBuilder.DropColumn(
                name: "AllowedFileExtensions",
                table: "Assignments");

            migrationBuilder.DropColumn(
                name: "AllowedSubmissionKinds",
                table: "Assignments");

            migrationBuilder.DropColumn(
                name: "CutoffAt",
                table: "Assignments");

            migrationBuilder.DropColumn(
                name: "IsDraft",
                table: "Assignments");

            migrationBuilder.DropColumn(
                name: "MaxFiles",
                table: "Assignments");

            migrationBuilder.DropColumn(
                name: "MaxSubmissions",
                table: "Assignments");

            migrationBuilder.DropColumn(
                name: "OnlyForOverrides",
                table: "Assignments");

            migrationBuilder.DropColumn(
                name: "OpensAt",
                table: "Assignments");

            migrationBuilder.AlterColumn<Guid>(
                name: "LearningMaterialId",
                table: "StudentMaterialProgresses",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
