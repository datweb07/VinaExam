using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VinaExam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase3PlatformPlansCouponsAndWebhooks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlatformCoupons",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    DiscountType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    DiscountValue = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    MaxDiscountVnd = table.Column<decimal>(type: "numeric(14,0)", precision: 14, scale: 0, nullable: true),
                    ApplicablePlanCodesCsv = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ApplicableBillingCycle = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    ValidFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ValidUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    MaxRedemptions = table.Column<int>(type: "integer", nullable: true),
                    MaxRedemptionsPerTenant = table.Column<int>(type: "integer", nullable: false),
                    RedemptionCount = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformCoupons", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PlatformInvoiceAdjustments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdjustmentType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    AmountVnd = table.Column<decimal>(type: "numeric(14,0)", precision: 14, scale: 0, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ReferenceCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedByEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformInvoiceAdjustments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlatformInvoiceAdjustments_PlatformSubscriptionInvoices_Inv~",
                        column: x => x.InvoiceId,
                        principalTable: "PlatformSubscriptionInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlatformWebhookEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ExternalTransactionId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    TransferAmount = table.Column<decimal>(type: "numeric(14,0)", precision: 14, scale: 0, nullable: false),
                    MaskedAccountNumber = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Content = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Gateway = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    TransactionDate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Outcome = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    MatchedInvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    MatchedInvoiceCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReconciledByEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    ReconciledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformWebhookEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TenantEntitlementOverrides",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    OverrideType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    FeatureKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    NumericValue = table.Column<long>(type: "bigint", nullable: true),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedByEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantEntitlementOverrides", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantEntitlementOverrides_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlatformCouponRedemptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CouponId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    DiscountAmountVnd = table.Column<decimal>(type: "numeric(14,0)", precision: 14, scale: 0, nullable: false),
                    RedeemedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformCouponRedemptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlatformCouponRedemptions_PlatformCoupons_CouponId",
                        column: x => x.CouponId,
                        principalTable: "PlatformCoupons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCouponRedemptions_CouponId_TenantId",
                table: "PlatformCouponRedemptions",
                columns: new[] { "CouponId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCouponRedemptions_InvoiceId",
                table: "PlatformCouponRedemptions",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCoupons_Code",
                table: "PlatformCoupons",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCoupons_IsActive_ValidUntil",
                table: "PlatformCoupons",
                columns: new[] { "IsActive", "ValidUntil" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformInvoiceAdjustments_InvoiceId_CreatedAt",
                table: "PlatformInvoiceAdjustments",
                columns: new[] { "InvoiceId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformInvoiceAdjustments_TenantId",
                table: "PlatformInvoiceAdjustments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformWebhookEvents_ExternalTransactionId",
                table: "PlatformWebhookEvents",
                column: "ExternalTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformWebhookEvents_Outcome_ReceivedAt",
                table: "PlatformWebhookEvents",
                columns: new[] { "Outcome", "ReceivedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantEntitlementOverrides_TenantId_IsActive_ExpiresAt",
                table: "TenantEntitlementOverrides",
                columns: new[] { "TenantId", "IsActive", "ExpiresAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlatformCouponRedemptions");

            migrationBuilder.DropTable(
                name: "PlatformInvoiceAdjustments");

            migrationBuilder.DropTable(
                name: "PlatformWebhookEvents");

            migrationBuilder.DropTable(
                name: "TenantEntitlementOverrides");

            migrationBuilder.DropTable(
                name: "PlatformCoupons");
        }
    }
}
