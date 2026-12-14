START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214090454_AddPhase3PlatformPlansCouponsAndWebhooks') THEN
    CREATE TABLE "PlatformCoupons" (
        "Id" uuid NOT NULL,
        "Code" character varying(40) NOT NULL,
        "Name" character varying(200) NOT NULL,
        "DiscountType" character varying(24) NOT NULL,
        "DiscountValue" numeric(14,2) NOT NULL,
        "MaxDiscountVnd" numeric(14,0),
        "ApplicablePlanCodesCsv" character varying(200),
        "ApplicableBillingCycle" character varying(24),
        "ValidFrom" timestamp with time zone,
        "ValidUntil" timestamp with time zone,
        "MaxRedemptions" integer,
        "MaxRedemptionsPerTenant" integer NOT NULL,
        "RedemptionCount" integer NOT NULL,
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_PlatformCoupons" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214090454_AddPhase3PlatformPlansCouponsAndWebhooks') THEN
    CREATE TABLE "PlatformInvoiceAdjustments" (
        "Id" uuid NOT NULL,
        "InvoiceId" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "AdjustmentType" character varying(24) NOT NULL,
        "AmountVnd" numeric(14,0) NOT NULL,
        "Reason" character varying(500) NOT NULL,
        "ReferenceCode" character varying(100),
        "CreatedByUserId" uuid,
        "CreatedByEmail" character varying(256) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_PlatformInvoiceAdjustments" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_PlatformInvoiceAdjustments_PlatformSubscriptionInvoices_Inv~" FOREIGN KEY ("InvoiceId") REFERENCES "PlatformSubscriptionInvoices" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214090454_AddPhase3PlatformPlansCouponsAndWebhooks') THEN
    CREATE TABLE "PlatformWebhookEvents" (
        "Id" uuid NOT NULL,
        "Provider" character varying(32) NOT NULL,
        "ExternalTransactionId" character varying(128) NOT NULL,
        "TransferAmount" numeric(14,0) NOT NULL,
        "MaskedAccountNumber" character varying(32),
        "Content" character varying(500) NOT NULL,
        "Gateway" character varying(64),
        "TransactionDate" timestamp with time zone,
        "Outcome" character varying(32) NOT NULL,
        "MatchedInvoiceId" uuid,
        "MatchedInvoiceCode" character varying(40),
        "Message" character varying(500) NOT NULL,
        "ReceivedAt" timestamp with time zone NOT NULL,
        "ReconciledByEmail" character varying(256),
        "ReconciledAt" timestamp with time zone,
        CONSTRAINT "PK_PlatformWebhookEvents" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214090454_AddPhase3PlatformPlansCouponsAndWebhooks') THEN
    CREATE TABLE "TenantEntitlementOverrides" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "OverrideType" character varying(32) NOT NULL,
        "FeatureKey" character varying(64),
        "NumericValue" bigint,
        "Reason" character varying(500) NOT NULL,
        "ExpiresAt" timestamp with time zone,
        "IsActive" boolean NOT NULL,
        "CreatedByUserId" uuid,
        "CreatedByEmail" character varying(256) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "RevokedAt" timestamp with time zone,
        CONSTRAINT "PK_TenantEntitlementOverrides" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_TenantEntitlementOverrides_Tenants_TenantId" FOREIGN KEY ("TenantId") REFERENCES "Tenants" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214090454_AddPhase3PlatformPlansCouponsAndWebhooks') THEN
    CREATE TABLE "PlatformCouponRedemptions" (
        "Id" uuid NOT NULL,
        "CouponId" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "InvoiceId" uuid NOT NULL,
        "DiscountAmountVnd" numeric(14,0) NOT NULL,
        "RedeemedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_PlatformCouponRedemptions" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_PlatformCouponRedemptions_PlatformCoupons_CouponId" FOREIGN KEY ("CouponId") REFERENCES "PlatformCoupons" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214090454_AddPhase3PlatformPlansCouponsAndWebhooks') THEN
    CREATE INDEX "IX_PlatformCouponRedemptions_CouponId_TenantId" ON "PlatformCouponRedemptions" ("CouponId", "TenantId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214090454_AddPhase3PlatformPlansCouponsAndWebhooks') THEN
    CREATE INDEX "IX_PlatformCouponRedemptions_InvoiceId" ON "PlatformCouponRedemptions" ("InvoiceId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214090454_AddPhase3PlatformPlansCouponsAndWebhooks') THEN
    CREATE UNIQUE INDEX "IX_PlatformCoupons_Code" ON "PlatformCoupons" ("Code");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214090454_AddPhase3PlatformPlansCouponsAndWebhooks') THEN
    CREATE INDEX "IX_PlatformCoupons_IsActive_ValidUntil" ON "PlatformCoupons" ("IsActive", "ValidUntil");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214090454_AddPhase3PlatformPlansCouponsAndWebhooks') THEN
    CREATE INDEX "IX_PlatformInvoiceAdjustments_InvoiceId_CreatedAt" ON "PlatformInvoiceAdjustments" ("InvoiceId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214090454_AddPhase3PlatformPlansCouponsAndWebhooks') THEN
    CREATE INDEX "IX_PlatformInvoiceAdjustments_TenantId" ON "PlatformInvoiceAdjustments" ("TenantId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214090454_AddPhase3PlatformPlansCouponsAndWebhooks') THEN
    CREATE INDEX "IX_PlatformWebhookEvents_ExternalTransactionId" ON "PlatformWebhookEvents" ("ExternalTransactionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214090454_AddPhase3PlatformPlansCouponsAndWebhooks') THEN
    CREATE INDEX "IX_PlatformWebhookEvents_Outcome_ReceivedAt" ON "PlatformWebhookEvents" ("Outcome", "ReceivedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214090454_AddPhase3PlatformPlansCouponsAndWebhooks') THEN
    CREATE INDEX "IX_TenantEntitlementOverrides_TenantId_IsActive_ExpiresAt" ON "TenantEntitlementOverrides" ("TenantId", "IsActive", "ExpiresAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214090454_AddPhase3PlatformPlansCouponsAndWebhooks') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261214090454_AddPhase3PlatformPlansCouponsAndWebhooks', '8.0.11');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214094157_AddPhase4PlatformOperationsAndSettings') THEN
    CREATE TABLE "PlatformAnnouncements" (
        "Id" uuid NOT NULL,
        "Title" character varying(200) NOT NULL,
        "Body" character varying(4000) NOT NULL,
        "Severity" character varying(24) NOT NULL,
        "TargetScope" character varying(24) NOT NULL,
        "TargetValue" character varying(120),
        "SendEmail" boolean NOT NULL,
        "IsDismissible" boolean NOT NULL,
        "StartsAt" timestamp with time zone NOT NULL,
        "ExpiresAt" timestamp with time zone,
        "IsActive" boolean NOT NULL,
        "RecipientsNotifiedCount" integer NOT NULL,
        "CreatedByEmail" character varying(256) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_PlatformAnnouncements" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214094157_AddPhase4PlatformOperationsAndSettings') THEN
    CREATE TABLE "PlatformMaintenanceWindows" (
        "Id" uuid NOT NULL,
        "Scope" character varying(24) NOT NULL,
        "TenantId" uuid,
        "Message" character varying(1000) NOT NULL,
        "StartsAt" timestamp with time zone NOT NULL,
        "EstimatedEndsAt" timestamp with time zone,
        "IsActive" boolean NOT NULL,
        "CreatedByEmail" character varying(256) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "EndedAt" timestamp with time zone,
        CONSTRAINT "PK_PlatformMaintenanceWindows" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214094157_AddPhase4PlatformOperationsAndSettings') THEN
    CREATE TABLE "PlatformSettings" (
        "Id" uuid NOT NULL,
        "Key" character varying(100) NOT NULL,
        "Value" character varying(4000) NOT NULL,
        "ValueType" character varying(32) NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "UpdatedByEmail" character varying(256) NOT NULL,
        CONSTRAINT "PK_PlatformSettings" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214094157_AddPhase4PlatformOperationsAndSettings') THEN
    CREATE INDEX "IX_PlatformAnnouncements_IsActive_StartsAt_ExpiresAt" ON "PlatformAnnouncements" ("IsActive", "StartsAt", "ExpiresAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214094157_AddPhase4PlatformOperationsAndSettings') THEN
    CREATE INDEX "IX_PlatformMaintenanceWindows_IsActive_Scope_TenantId" ON "PlatformMaintenanceWindows" ("IsActive", "Scope", "TenantId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214094157_AddPhase4PlatformOperationsAndSettings') THEN
    CREATE UNIQUE INDEX "IX_PlatformSettings_Key" ON "PlatformSettings" ("Key");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214094157_AddPhase4PlatformOperationsAndSettings') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261214094157_AddPhase4PlatformOperationsAndSettings', '8.0.11');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    ALTER TABLE "Tenants" ADD "AllowPlatformSupportAccess" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    ALTER TABLE "Tenants" ADD "DataExportedBeforePurgeAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    ALTER TABLE "Tenants" ADD "LegalHold" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    ALTER TABLE "Tenants" ADD "LegalHoldApprovedBy" character varying(256);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    ALTER TABLE "Tenants" ADD "LegalHoldReason" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    ALTER TABLE "Tenants" ADD "LegalHoldSetAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    CREATE TABLE "LegalDocumentVersions" (
        "Id" uuid NOT NULL,
        "DocType" character varying(32) NOT NULL,
        "Version" character varying(32) NOT NULL,
        "Summary" character varying(1000) NOT NULL,
        "EffectiveAt" timestamp with time zone NOT NULL,
        "RequiresReconsent" boolean NOT NULL,
        "IsActive" boolean NOT NULL,
        "CreatedByEmail" character varying(256) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_LegalDocumentVersions" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    CREATE TABLE "PlatformAuditChainEntries" (
        "Id" uuid NOT NULL,
        "SequenceNumber" bigint NOT NULL,
        "Action" character varying(100) NOT NULL,
        "ActorEmail" character varying(256) NOT NULL,
        "EntityName" character varying(100) NOT NULL,
        "EntityId" character varying(100) NOT NULL,
        "PayloadSummary" character varying(1000) NOT NULL,
        "PreviousHash" character varying(64) NOT NULL,
        "EntryHash" character varying(64) NOT NULL,
        "OccurredAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_PlatformAuditChainEntries" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    CREATE TABLE "PlatformSecurityResolutions" (
        "Id" uuid NOT NULL,
        "AuditLogId" uuid NOT NULL,
        "ResolutionNote" character varying(1000) NOT NULL,
        "ResolvedByEmail" character varying(256) NOT NULL,
        "ResolvedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_PlatformSecurityResolutions" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    CREATE TABLE "SupportAccessSessions" (
        "Id" uuid NOT NULL,
        "ImpersonatorUserId" uuid NOT NULL,
        "ImpersonatorEmail" character varying(256) NOT NULL,
        "TargetTenantId" uuid NOT NULL,
        "TargetTenantSlug" character varying(64) NOT NULL,
        "TargetAdminUserId" uuid NOT NULL,
        "TargetAdminEmail" character varying(256) NOT NULL,
        "Reason" character varying(500) NOT NULL,
        "TicketCode" character varying(64) NOT NULL,
        "IsReadOnly" boolean NOT NULL,
        "StartedAt" timestamp with time zone NOT NULL,
        "ExpiresAt" timestamp with time zone NOT NULL,
        "RevokedAt" timestamp with time zone,
        "RevokedReason" character varying(300),
        CONSTRAINT "PK_SupportAccessSessions" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    CREATE TABLE "TenantLegalConsents" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "DocumentVersionId" uuid NOT NULL,
        "DocType" character varying(32) NOT NULL,
        "Version" character varying(32) NOT NULL,
        "AcceptedByUserId" uuid,
        "AcceptedByEmail" character varying(256) NOT NULL,
        "AcceptedAt" timestamp with time zone NOT NULL,
        "IpAddress" character varying(64),
        CONSTRAINT "PK_TenantLegalConsents" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    CREATE UNIQUE INDEX "IX_LegalDocumentVersions_DocType_Version" ON "LegalDocumentVersions" ("DocType", "Version");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    CREATE UNIQUE INDEX "IX_PlatformAuditChainEntries_SequenceNumber" ON "PlatformAuditChainEntries" ("SequenceNumber");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    CREATE UNIQUE INDEX "IX_PlatformSecurityResolutions_AuditLogId" ON "PlatformSecurityResolutions" ("AuditLogId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    CREATE INDEX "IX_SupportAccessSessions_StartedAt" ON "SupportAccessSessions" ("StartedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    CREATE INDEX "IX_SupportAccessSessions_TargetTenantId_RevokedAt_ExpiresAt" ON "SupportAccessSessions" ("TargetTenantId", "RevokedAt", "ExpiresAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    CREATE UNIQUE INDEX "IX_TenantLegalConsents_TenantId_DocumentVersionId" ON "TenantLegalConsents" ("TenantId", "DocumentVersionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261214130259_AddPhase5PlatformSecurityComplianceAndLifecycle', '8.0.11');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE TABLE "PartnerReferralCommissions" (
        "Id" uuid NOT NULL,
        "PartnerId" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "TenantSlug" character varying(120) NOT NULL,
        "InvoiceId" uuid,
        "InvoiceAmountVnd" numeric(18,2) NOT NULL,
        "CommissionRatePercent" numeric(5,2) NOT NULL,
        "CommissionAmountVnd" numeric(18,2) NOT NULL,
        "Status" character varying(24) NOT NULL,
        "Note" character varying(500),
        "CreatedAt" timestamp with time zone NOT NULL,
        "PaidAt" timestamp with time zone,
        CONSTRAINT "PK_PartnerReferralCommissions" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE TABLE "PlatformBackupRecords" (
        "Id" uuid NOT NULL,
        "Provider" character varying(80) NOT NULL,
        "Environment" character varying(40) NOT NULL,
        "Status" character varying(24) NOT NULL,
        "SizeBytes" bigint NOT NULL,
        "DurationSeconds" integer NOT NULL,
        "StorageLocation" character varying(300),
        "ChecksumSha256" character varying(128),
        "ErrorMessage" character varying(1000),
        "RecordedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_PlatformBackupRecords" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE TABLE "PlatformPartners" (
        "Id" uuid NOT NULL,
        "Code" character varying(40) NOT NULL,
        "Name" character varying(160) NOT NULL,
        "ContactEmail" character varying(200) NOT NULL,
        "CommissionPercent" numeric(5,2) NOT NULL,
        "IsActive" boolean NOT NULL,
        "Notes" character varying(1000),
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_PlatformPartners" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE TABLE "PlatformRestoreDrillLogs" (
        "Id" uuid NOT NULL,
        "BackupRecordId" uuid,
        "PerformedByEmail" character varying(200) NOT NULL,
        "TargetEnvironment" character varying(64) NOT NULL,
        "ActualRtoSeconds" integer NOT NULL,
        "Passed" boolean NOT NULL,
        "Notes" character varying(2000) NOT NULL,
        "PerformedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_PlatformRestoreDrillLogs" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE TABLE "PlatformStatusIncidents" (
        "Id" uuid NOT NULL,
        "Title" character varying(240) NOT NULL,
        "Component" character varying(64) NOT NULL,
        "Severity" character varying(24) NOT NULL,
        "State" character varying(24) NOT NULL,
        "Message" character varying(2000) NOT NULL,
        "IsPublic" boolean NOT NULL,
        "CreatedByEmail" character varying(200) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "ResolvedAt" timestamp with time zone,
        CONSTRAINT "PK_PlatformStatusIncidents" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE TABLE "PlatformSupportTicketMessages" (
        "Id" uuid NOT NULL,
        "TicketId" uuid NOT NULL,
        "AuthorEmail" character varying(200) NOT NULL,
        "IsPlatformStaff" boolean NOT NULL,
        "IsInternalNote" boolean NOT NULL,
        "Body" character varying(4000) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_PlatformSupportTicketMessages" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE TABLE "PlatformSupportTickets" (
        "Id" uuid NOT NULL,
        "TicketCode" character varying(32) NOT NULL,
        "TenantId" uuid NOT NULL,
        "TenantSlug" character varying(120) NOT NULL,
        "Subject" character varying(240) NOT NULL,
        "Category" character varying(64) NOT NULL,
        "Priority" character varying(24) NOT NULL,
        "Status" character varying(32) NOT NULL,
        "ReporterEmail" character varying(200) NOT NULL,
        "AssignedToEmail" character varying(200),
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "ResolvedAt" timestamp with time zone,
        CONSTRAINT "PK_PlatformSupportTickets" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE TABLE "TenantCustomDomains" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "Hostname" character varying(253) NOT NULL,
        "VerificationToken" character varying(120) NOT NULL,
        "Status" character varying(32) NOT NULL,
        "TlsMode" character varying(64) NOT NULL,
        "LastCheckedAt" timestamp with time zone,
        "VerifiedAt" timestamp with time zone,
        "FailureReason" character varying(500),
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_TenantCustomDomains" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE INDEX "IX_PartnerReferralCommissions_PartnerId_CreatedAt" ON "PartnerReferralCommissions" ("PartnerId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE INDEX "IX_PartnerReferralCommissions_TenantId" ON "PartnerReferralCommissions" ("TenantId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE INDEX "IX_PlatformBackupRecords_RecordedAt" ON "PlatformBackupRecords" ("RecordedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE UNIQUE INDEX "IX_PlatformPartners_Code" ON "PlatformPartners" ("Code");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE INDEX "IX_PlatformRestoreDrillLogs_PerformedAt" ON "PlatformRestoreDrillLogs" ("PerformedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE INDEX "IX_PlatformStatusIncidents_IsPublic_CreatedAt" ON "PlatformStatusIncidents" ("IsPublic", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE INDEX "IX_PlatformSupportTicketMessages_TicketId_CreatedAt" ON "PlatformSupportTicketMessages" ("TicketId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE INDEX "IX_PlatformSupportTickets_Status_UpdatedAt" ON "PlatformSupportTickets" ("Status", "UpdatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE INDEX "IX_PlatformSupportTickets_TenantId" ON "PlatformSupportTickets" ("TenantId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE UNIQUE INDEX "IX_PlatformSupportTickets_TicketCode" ON "PlatformSupportTickets" ("TicketCode");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE UNIQUE INDEX "IX_TenantCustomDomains_Hostname" ON "TenantCustomDomains" ("Hostname");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    CREATE INDEX "IX_TenantCustomDomains_TenantId" ON "TenantCustomDomains" ("TenantId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261214132100_AddPhase6PlatformGrowthSupportDomainsAndStatus', '8.0.11');
    END IF;
END $EF$;
COMMIT;

