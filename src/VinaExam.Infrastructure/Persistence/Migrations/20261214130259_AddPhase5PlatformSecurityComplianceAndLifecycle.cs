using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase5PlatformSecurityComplianceAndLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowPlatformSupportAccess",
                table: "Tenants",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DataExportedBeforePurgeAt",
                table: "Tenants",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "LegalHold",
                table: "Tenants",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LegalHoldApprovedBy",
                table: "Tenants",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegalHoldReason",
                table: "Tenants",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LegalHoldSetAt",
                table: "Tenants",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LegalDocumentVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Summary = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    EffectiveAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RequiresReconsent = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedByEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegalDocumentVersions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PlatformAuditChainEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SequenceNumber = table.Column<long>(type: "bigint", nullable: false),
                    Action = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ActorEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    EntityName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EntityId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PayloadSummary = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    PreviousHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    EntryHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformAuditChainEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PlatformSecurityResolutions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AuditLogId = table.Column<Guid>(type: "uuid", nullable: false),
                    ResolutionNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    ResolvedByEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformSecurityResolutions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SupportAccessSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ImpersonatorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ImpersonatorEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    TargetTenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetTenantSlug = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TargetAdminUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetAdminEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    TicketCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsReadOnly = table.Column<bool>(type: "boolean", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RevokedReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupportAccessSessions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TenantLegalConsents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    AcceptedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    AcceptedByEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    AcceptedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    IpAddress = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantLegalConsents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LegalDocumentVersions_DocType_Version",
                table: "LegalDocumentVersions",
                columns: new[] { "DocType", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformAuditChainEntries_SequenceNumber",
                table: "PlatformAuditChainEntries",
                column: "SequenceNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformSecurityResolutions_AuditLogId",
                table: "PlatformSecurityResolutions",
                column: "AuditLogId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupportAccessSessions_StartedAt",
                table: "SupportAccessSessions",
                column: "StartedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SupportAccessSessions_TargetTenantId_RevokedAt_ExpiresAt",
                table: "SupportAccessSessions",
                columns: new[] { "TargetTenantId", "RevokedAt", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantLegalConsents_TenantId_DocumentVersionId",
                table: "TenantLegalConsents",
                columns: new[] { "TenantId", "DocumentVersionId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LegalDocumentVersions");

            migrationBuilder.DropTable(
                name: "PlatformAuditChainEntries");

            migrationBuilder.DropTable(
                name: "PlatformSecurityResolutions");

            migrationBuilder.DropTable(
                name: "SupportAccessSessions");

            migrationBuilder.DropTable(
                name: "TenantLegalConsents");

            migrationBuilder.DropColumn(
                name: "AllowPlatformSupportAccess",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "DataExportedBeforePurgeAt",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "LegalHold",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "LegalHoldApprovedBy",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "LegalHoldReason",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "LegalHoldSetAt",
                table: "Tenants");
        }
    }
}
