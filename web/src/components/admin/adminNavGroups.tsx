import { AlertTriangle, BarChart3, BookOpen, BookText, Building2, CalendarClock, CalendarDays, ClipboardCheck, ClipboardEdit, CreditCard, Download, FileQuestion, KeyRound, LayoutDashboard, Megaphone, Receipt, Settings, Shield, ShieldCheck, Sparkles, Tag, Trash2, UserCheck, Users, Wallet, HeartHandshake, Inbox, LifeBuoy,
  Star,
} from 'lucide-react';
import type { TFunction } from 'i18next';
import type { AdminNavGroup } from './AdminSidebarNav';

export interface AdminNavOptions {
  t: TFunction;
  to: (path: string) => string;
  hasAi: boolean;
  pendingCount: number;
  pendingRefundCount: number;
  overdueInvoiceCount: number;
  enrollmentRequestCount: number;
}

/** The full admin menu. Delegated staff see the part of it that their permissions open. */
export function buildAdminNavGroups({ t, to, hasAi, pendingCount, pendingRefundCount, overdueInvoiceCount, enrollmentRequestCount }: AdminNavOptions): AdminNavGroup[] {
  const billingPath = to('/admin/billing');
  const upgradeTooltip = t('nav.upgradeToUnlock');

  return [
    {
      id: 'overview',
      label: t('nav.groups.overview'),
      items: [
        {
          id: 'admin-dashboard',
          label: t('nav.admin.dashboard'),
          to: to('/admin'),
          icon: <LayoutDashboard className="h-4 w-4" />,
          end: true,
        },
        {
          id: 'admin-reports',
          label: t('nav.admin.reports'),
          to: to('/admin/reports'),
          icon: <BarChart3 className="h-4 w-4" />,
        },
        {
          id: 'admin-quality',
          label: t('quality.title'),
          to: to('/admin/quality'),
          icon: <Star className="h-4 w-4" />,
        },
        {
          id: 'admin-ai',
          label: t('nav.admin.aiAssistant'),
          to: to('/ai'),
          icon: <Sparkles className="h-4 w-4" />,
          locked: !hasAi,
          lockedTo: billingPath,
          lockedTooltip: upgradeTooltip,
        },
      ],
    },
    {
      id: 'users',
      label: t('nav.groups.users'),
      items: [
        {
          id: 'admin-users',
          label: t('nav.admin.users'),
          to: to('/admin/users'),
          icon: <Users className="h-4 w-4" />,
        },
        {
          id: 'admin-approvals',
          label: t('nav.admin.approvals'),
          to: to('/admin/approvals'),
          icon: <UserCheck className="h-4 w-4" />,
          badgeCount: pendingCount,
          badgeTone: 'danger',
          badgeTitle: t('nav.pendingApprovalsBadge', { count: pendingCount }),
        },
        {
          id: 'admin-invitations',
          label: t('nav.admin.invitations'),
          to: to('/admin/invitations'),
          icon: <KeyRound className="h-4 w-4" />,
        },
        {
          id: 'admin-leads',
          label: t('nav.admin.leads'),
          to: to('/admin/leads'),
          icon: <Users className="h-4 w-4" />,
        },
        {
          id: 'admin-staff-permissions',
          label: t('nav.admin.staffPermissions'),
          to: to('/admin/staff-permissions'),
          icon: <Shield className="h-4 w-4" />,
        },
      ],
    },
    {
      id: 'academic',
      label: t('nav.groups.academic'),
      items: [
        {
          id: 'admin-classes',
          label: t('nav.admin.classes'),
          to: to('/admin/classes'),
          icon: <CalendarDays className="h-4 w-4" />,
          end: true,
        },
        {
          id: 'admin-enrollment-requests',
          label: t('center.enrollment.queueTitle'),
          to: to('/admin/enrollment-requests'),
          icon: <Inbox className="h-4 w-4" />,
          badgeCount: enrollmentRequestCount,
          badgeTone: 'warning',
          badgeTitle: t('center.enrollment.pendingBadge', { count: enrollmentRequestCount }),
        },
        {
          id: 'admin-catalog',
          label: t('nav.admin.catalog'),
          to: to('/admin/catalog'),
          icon: <Building2 className="h-4 w-4" />,
        },
        {
          id: 'admin-schedule',
          label: t('nav.admin.schedule'),
          to: to('/admin/schedule'),
          icon: <CalendarClock className="h-4 w-4" />,
        },
        {
          id: 'admin-workspace',
          label: t('nav.admin.classWorkspace'),
          to: to('/classes/workspace'),
          icon: <BookOpen className="h-4 w-4" />,
        },
        {
          id: 'admin-questions',
          label: t('nav.admin.questions'),
          to: to('/teacher/questions'),
          icon: <FileQuestion className="h-4 w-4" />,
        },
        {
          id: 'admin-exams',
          label: t('nav.admin.exams'),
          to: to('/teacher/exams'),
          icon: <ClipboardCheck className="h-4 w-4" />,
        },
        {
          id: 'admin-grading',
          label: t('nav.admin.grading'),
          to: to('/teacher/grading'),
          icon: <ClipboardEdit className="h-4 w-4" />,
        },
      ],
    },
    {
      id: 'finance',
      label: t('nav.groups.finance'),
      items: [
        {
          id: 'admin-invoices',
          label: t('nav.admin.invoices'),
          to: to('/admin/invoices'),
          icon: <Receipt className="h-4 w-4" />,
          badgeCount: pendingRefundCount,
          badgeTone: 'warning',
          badgeTitle: t('nav.pendingRefundsBadge', { count: pendingRefundCount }),
        },
        {
          id: 'admin-coupons',
          label: t('nav.admin.coupons'),
          to: to('/admin/coupons'),
          icon: <Tag className="h-4 w-4" />,
        },
        {
          id: 'admin-aging',
          label: t('nav.admin.aging'),
          to: to('/admin/aging'),
          icon: <AlertTriangle className="h-4 w-4" />,
          badgeCount: overdueInvoiceCount,
          badgeTone: 'danger',
          badgeTitle: t('nav.overdueInvoicesBadge', { count: overdueInvoiceCount }),
        },
        {
          id: 'admin-payroll',
          label: t('nav.admin.payroll'),
          to: to('/admin/payroll'),
          icon: <Wallet className="h-4 w-4" />,
        },
        {
          id: 'admin-ledger',
          label: t('nav.admin.ledger'),
          to: to('/admin/ledger'),
          icon: <BookText className="h-4 w-4" />,
        },
        {
          id: 'admin-cash-book',
          label: t('center.cash.title'),
          to: to('/admin/cash-book'),
          icon: <Wallet className="h-4 w-4" />,
        },
        {
          id: 'admin-recurring-billing',
          label: t('nav.admin.recurringBilling'),
          to: to('/admin/recurring-billing'),
          icon: <CalendarClock className="h-4 w-4" />,
        },
      ],
    },
    {
      id: 'communication',
      label: t('nav.groups.communication'),
      items: [
        {
          id: 'admin-announcements',
          label: t('nav.admin.announcements'),
          to: to('/admin/announcements'),
          icon: <Megaphone className="h-4 w-4" />,
        },
        {
          id: 'admin-parent-care',
          label: t('center.care.title'),
          to: to('/admin/parent-care'),
          icon: <HeartHandshake className="h-4 w-4" />,
        },
      ],
    },
    {
      id: 'system',
      label: t('nav.groups.system'),
      items: [
        {
          id: 'admin-settings',
          label: t('nav.admin.settings'),
          to: to('/admin/settings'),
          icon: <Settings className="h-4 w-4" />,
        },
        {
          id: 'admin-support',
          label: t('center.support.title'),
          to: to('/admin/support'),
          icon: <LifeBuoy className="h-4 w-4" />,
        },
        {
          id: 'admin-branches',
          label: t('nav.admin.branches'),
          to: to('/admin/branches'),
          icon: <Building2 className="h-4 w-4" />,
        },
        {
          id: 'admin-security',
          label: t('nav.admin.security'),
          to: to('/admin/security'),
          icon: <Shield className="h-4 w-4" />,
        },
        {
          id: 'admin-audit-logs',
          label: t('nav.admin.auditLogs'),
          to: to('/admin/audit-logs'),
          icon: <ShieldCheck className="h-4 w-4" />,
        },
        {
          id: 'admin-recycle-bin',
          label: t('nav.admin.recycleBin'),
          to: to('/admin/recycle-bin'),
          icon: <Trash2 className="h-4 w-4" />,
        },
        {
          id: 'admin-data-export',
          label: t('nav.admin.dataExport'),
          to: to('/admin/data-export'),
          icon: <Download className="h-4 w-4" />,
        },
        {
          id: 'admin-billing',
          label: t('nav.admin.billing'),
          to: billingPath,
          icon: <CreditCard className="h-4 w-4" />,
        },
      ],
    },
  ];
}
