import { api } from '../../../lib/api';

export interface PlatformTenantSummary {
  id: string;
  name: string;
  slug: string;
  status: 'Active' | 'Suspended' | 'Locked';
  contactEmail?: string | null;
  contactPhone?: string | null;
  timezone: string;
  defaultLocale: string;
  maxUsers: number;
  maxStorageBytes: number;
  storageUsedBytes: number;
  userCount: number;
  examCount: number;
  createdAt: string;
  planType?: 'Trial' | 'Standard' | 'Enterprise';
  trialEndsAt?: string | null;
  planCode?: string;
  planName?: string;
  planExpiresAt?: string | null;
  preventAutoPurge?: boolean;
  lockedAt?: string | null;
  lockReason?: string | null;
  lastActivityAt?: string | null;
  tags?: string[];
  customerSuccessOwner?: string | null;
}

export interface CatalogPlan {
  id: string;
  code: string;
  name: string;
  planType: 'Trial' | 'Standard' | 'Enterprise';
  monthlyPriceVnd: number;
  yearlyPriceVnd: number;
  trialDays: number;
  maxUsers: number;
  maxStorageBytes: number;
  aiMonthlyRequests: number;
  features: string[];
  isPopular: boolean;
}

export interface TenantSignupItem {
  id: string;
  referenceCode: string;
  centerName: string;
  organizationType: string;
  expectedStudents: number;
  province: string;
  website?: string | null;
  desiredSlug: string;
  representativeName: string;
  representativeEmail: string;
  representativePhone: string;
  notes?: string | null;
  status: string;
  approvedTenantId?: string | null;
  approvedPlanType?: string | null;
  rejectionReason?: string | null;
  createdAt: string;
  duplicateWarnings: string[];
}

export interface CreateTenantResult {
  tenant: PlatformTenantSummary;
  initialAdminInviteLink?: string | null;
}

export interface PlatformSubscriptionInvoiceItem {
  id: string;
  tenantId: string;
  tenantName?: string | null;
  tenantSlug?: string | null;
  invoiceCode: string;
  planId: string;
  planCode: string;
  planName: string;
  billingCycle: string;
  amountVnd: number;
  paidAmountVnd: number;
  remainingAmountVnd: number;
  status: 'Pending' | 'PartiallyPaid' | 'Paid' | 'Expired' | 'Cancelled' | string;
  qrImageUrl?: string;
  bankCode?: string;
  accountNumber?: string;
  accountName?: string;
  expiresAt: string;
  paidAt?: string | null;
  externalTransactionId?: string | null;
  paymentGateway?: string | null;
  notes?: string | null;
  createdAt: string;
}

export function formatStorageBytes(bytes: number): string {
  if (bytes >= 1024 * 1024 * 1024) {
    return `${(bytes / (1024 * 1024 * 1024)).toFixed(2)} GB`;
  }
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

export function formatVnd(amount: number): string {
  return `${new Intl.NumberFormat('vi-VN').format(amount)} ₫`;
}

export function formatShortDate(iso?: string | null, locale = 'vi'): string {
  if (!iso) return '-';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '-';
  return d.toLocaleDateString(locale === 'en' ? 'en-US' : 'vi-VN');
}

export function formatDateTime(iso?: string | null, locale = 'vi'): string {
  if (!iso) return '-';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '-';
  return d.toLocaleString(locale === 'en' ? 'en-US' : 'vi-VN');
}

export function computeScheduledPurgeDate(lockedAt?: string | null, retentionDays = 30): Date | null {
  if (!lockedAt) return null;
  const base = new Date(lockedAt);
  if (Number.isNaN(base.getTime())) return null;
  return new Date(base.getTime() + retentionDays * 24 * 60 * 60 * 1000);
}

export function formatJsonPretty(raw?: string | null): string {
  if (!raw) return '-';
  try {
    return JSON.stringify(JSON.parse(raw), null, 2);
  } catch {
    return raw;
  }
}

export async function downloadPlatformCsv(endpoint: string, fallbackFileName: string): Promise<void> {
  const res = await api.get<Blob>(endpoint, { responseType: 'blob' });
  const blobUrl = URL.createObjectURL(res.data);
  const a = document.createElement('a');
  a.href = blobUrl;
  a.download = fallbackFileName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(blobUrl);
}
