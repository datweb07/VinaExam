using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTermsPlacementAndExamSections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "GradeCategoryId",
                table: "ProgressGrades",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SectionOrder",
                table: "ExamMatrixRules",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AcademicTermId",
                table: "ClassGroups",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SectionOrder",
                table: "AttemptQuestions",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AcademicTerms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    SchoolYear = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AcademicTerms", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DemoDataItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    EntityName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DemoDataItems", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExamFixedQuestions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExamId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Points = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    SectionOrder = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamFixedQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExamFixedQuestions_Exams_ExamId",
                        column: x => x.ExamId,
                        principalTable: "Exams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ExamFixedQuestions_Questions_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "Questions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExamSections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExamId = table.Column<Guid>(type: "uuid", nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Instructions = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamSections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExamSections_Exams_ExamId",
                        column: x => x.ExamId,
                        principalTable: "Exams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GradeCategories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Weight = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    DropLowest = table.Column<int>(type: "integer", nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GradeCategories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GradeCategories_ClassGroups_ClassGroupId",
                        column: x => x.ClassGroupId,
                        principalTable: "ClassGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlacementBands",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExamId = table.Column<Guid>(type: "uuid", nullable: false),
                    MinPercent = table.Column<int>(type: "integer", nullable: false),
                    CourseId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlacementBands", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlacementBands_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlacementBands_Exams_ExamId",
                        column: x => x.ExamId,
                        principalTable: "Exams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlacementTests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExamId = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeadlineAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PaperJson = table.Column<string>(type: "text", nullable: true),
                    AnswersJson = table.Column<string>(type: "text", nullable: true),
                    Score = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    MaxScore = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    HasUngradedAnswers = table.Column<bool>(type: "boolean", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlacementTests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlacementTests_AdmissionLeads_LeadId",
                        column: x => x.LeadId,
                        principalTable: "AdmissionLeads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlacementTests_Exams_ExamId",
                        column: x => x.ExamId,
                        principalTable: "Exams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgressGrades_GradeCategoryId",
                table: "ProgressGrades",
                column: "GradeCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassGroups_AcademicTermId",
                table: "ClassGroups",
                column: "AcademicTermId");

            migrationBuilder.CreateIndex(
                name: "IX_AcademicTerms_TenantId_SchoolYear_Name",
                table: "AcademicTerms",
                columns: new[] { "TenantId", "SchoolYear", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DemoDataItems_TenantId_EntityId",
                table: "DemoDataItems",
                columns: new[] { "TenantId", "EntityId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamFixedQuestions_ExamId",
                table: "ExamFixedQuestions",
                column: "ExamId");

            migrationBuilder.CreateIndex(
                name: "IX_ExamFixedQuestions_QuestionId",
                table: "ExamFixedQuestions",
                column: "QuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_ExamFixedQuestions_TenantId_ExamId",
                table: "ExamFixedQuestions",
                columns: new[] { "TenantId", "ExamId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamFixedQuestions_TenantId_QuestionId",
                table: "ExamFixedQuestions",
                columns: new[] { "TenantId", "QuestionId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamSections_ExamId",
                table: "ExamSections",
                column: "ExamId");

            migrationBuilder.CreateIndex(
                name: "IX_ExamSections_TenantId_ExamId",
                table: "ExamSections",
                columns: new[] { "TenantId", "ExamId" });

            migrationBuilder.CreateIndex(
                name: "IX_GradeCategories_ClassGroupId",
                table: "GradeCategories",
                column: "ClassGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_GradeCategories_TenantId_ClassGroupId",
                table: "GradeCategories",
                columns: new[] { "TenantId", "ClassGroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlacementBands_CourseId",
                table: "PlacementBands",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_PlacementBands_ExamId",
                table: "PlacementBands",
                column: "ExamId");

            migrationBuilder.CreateIndex(
                name: "IX_PlacementBands_TenantId_ExamId_MinPercent",
                table: "PlacementBands",
                columns: new[] { "TenantId", "ExamId", "MinPercent" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlacementTests_ExamId",
                table: "PlacementTests",
                column: "ExamId");

            migrationBuilder.CreateIndex(
                name: "IX_PlacementTests_LeadId",
                table: "PlacementTests",
                column: "LeadId");

            migrationBuilder.CreateIndex(
                name: "IX_PlacementTests_TenantId_LeadId",
                table: "PlacementTests",
                columns: new[] { "TenantId", "LeadId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlacementTests_TenantId_TokenHash",
                table: "PlacementTests",
                columns: new[] { "TenantId", "TokenHash" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ClassGroups_AcademicTerms_AcademicTermId",
                table: "ClassGroups",
                column: "AcademicTermId",
                principalTable: "AcademicTerms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProgressGrades_GradeCategories_GradeCategoryId",
                table: "ProgressGrades",
                column: "GradeCategoryId",
                principalTable: "GradeCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ClassGroups_AcademicTerms_AcademicTermId",
                table: "ClassGroups");

            migrationBuilder.DropForeignKey(
                name: "FK_ProgressGrades_GradeCategories_GradeCategoryId",
                table: "ProgressGrades");

            migrationBuilder.DropTable(
                name: "AcademicTerms");

            migrationBuilder.DropTable(
                name: "DemoDataItems");

            migrationBuilder.DropTable(
                name: "ExamFixedQuestions");

            migrationBuilder.DropTable(
                name: "ExamSections");

            migrationBuilder.DropTable(
                name: "GradeCategories");

            migrationBuilder.DropTable(
                name: "PlacementBands");

            migrationBuilder.DropTable(
                name: "PlacementTests");

            migrationBuilder.DropIndex(
                name: "IX_ProgressGrades_GradeCategoryId",
                table: "ProgressGrades");

            migrationBuilder.DropIndex(
                name: "IX_ClassGroups_AcademicTermId",
                table: "ClassGroups");

            migrationBuilder.DropColumn(
                name: "GradeCategoryId",
                table: "ProgressGrades");

            migrationBuilder.DropColumn(
                name: "SectionOrder",
                table: "ExamMatrixRules");

            migrationBuilder.DropColumn(
                name: "AcademicTermId",
                table: "ClassGroups");

            migrationBuilder.DropColumn(
                name: "SectionOrder",
                table: "AttemptQuestions");
        }
    }
}
