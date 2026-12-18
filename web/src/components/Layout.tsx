import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Activity,
  AlertTriangle,
  Award,
  BarChart3,
  Bell,
  BookOpen,
  BookText,
  Building2,
  CalendarCheck,
  CalendarClock,
  CalendarDays,
  CheckSquare,
  ChevronLeft,
  ChevronRight,
  ClipboardCheck,
  ClipboardEdit,
  ClipboardList,
  Clock,
  CreditCard,
  Database,
  Download,
  FileQuestion,
  FileText,
  FolderOpen,
  Globe,
  Handshake,
  Inbox,
  KeyRound,
  LayoutDashboard,
  Lock,
  LogOut,
  Megaphone,
  Menu,
  MessageSquare,
  Moon,
  Palette,
  Receipt,
  Search,
  Settings,
  Shield,
  ShieldAlert,
  ShieldCheck,
  HelpCircle,
  Sparkles,
  Sun,
  Tag,
  Target,
  Trash2,
  TrendingUp,
  UserCheck,
  UserCog,
  User as UserIcon,
  Users,
  Wallet,
  Wrench,
} from 'lucide-react';
import { FormEvent, useEffect, useMemo, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, NavLink, Outlet, useNavigate } from 'react-router-dom';
import { MaintenanceBanner } from './MaintenanceBanner';
import { useLocale } from '../i18n/useLocale';
import { api } from '../lib/api';
import { useAuth } from '../lib/auth';
import { cn } from '../lib/cn';
import { applyTenantAccentColor } from '../lib/tenantBranding';
import { useTheme } from '../lib/theme';
import type { NotificationFeedResponse, ParentNavBadgesDto, UserRole } from '../lib/types';
import { AdminSidebarNav, type AdminNavGroup } from './admin/AdminSidebarNav';
import { ParentBottomNav } from './parent/ParentBottomNav';
import { ParentChildProvider } from './parent/ParentChildContext';
import { ParentSidebarNav, type ParentNavGroup } from './parent/ParentSidebarNav';
import { PlatformGlobalSearch } from './platform/PlatformGlobalSearch';
import { StudentGlobalSearch } from './student/StudentGlobalSearch';
import { PlatformSidebarNav, type PlatformNavGroup } from './platform/PlatformSidebarNav';
import { StudentBottomNav } from './student/StudentBottomNav';
import { StudentSidebarNav, type StudentNavGroup } from './student/StudentSidebarNav';
import { TeacherBottomNav } from './teacher/TeacherBottomNav';
import { TeacherSidebarNav, type TeacherNavGroup } from './teacher/TeacherSidebarNav';
import { NotificationDrawer } from './NotificationDrawer';
import { Avatar, Drawer, DropdownMenu, IconButton, Tooltip, useToast } from './ui';
import { defaultRouteForRole } from './RoleGuard';

interface NavItem {
  label: string;
  to: string;
  icon: ReactNode;
  end?: boolean;
}

const SIDEBAR_WIDTH_SESSION_KEY = 'vinaexam_sidebar_width';
const SIDEBAR_COLLAPSED_WIDTH = 68;
const SIDEBAR_DEFAULT_WIDTH = 256;
const SIDEBAR_MIN_EXPANDED_WIDTH = 176;
const SIDEBAR_SNAP_COLLAPSE_THRESHOLD = 130;
const SIDEBAR_MAX_WIDTH = 380;

function getInitialSidebarWidth(): number {
  try {
    const raw = sessionStorage.getItem(SIDEBAR_WIDTH_SESSION_KEY);
    if (!raw) return SIDEBAR_DEFAULT_WIDTH;
    const parsed = Number(raw);
    if (!Number.isFinite(parsed)) return SIDEBAR_DEFAULT_WIDTH;
    if (parsed <= SIDEBAR_SNAP_COLLAPSE_THRESHOLD) return SIDEBAR_COLLAPSED_WIDTH;
    return Math.min(SIDEBAR_MAX_WIDTH, Math.max(SIDEBAR_MIN_EXPANDED_WIDTH, Math.round(parsed)));
  } catch {
    return SIDEBAR_DEFAULT_WIDTH;
  }
}

export function Layout() {
  const { user, logout } = useAuth();
  const { t } = useTranslation();
  const { locale, to, switchLocale } = useLocale();
  const { resolvedTheme, toggleTheme } = useTheme();
  const { toast } = useToast();
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  const [sidebarWidth, setSidebarWidth] = useState<number>(getInitialSidebarWidth);
  const [lastExpandedWidth, setLastExpandedWidth] = useState<number>(() => {
    const initial = getInitialSidebarWidth();
    return initial > SIDEBAR_COLLAPSED_WIDTH ? initial : SIDEBAR_DEFAULT_WIDTH;
  });
  const [isResizing, setIsResizing] = useState(false);
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const [notifDrawerOpen, setNotifDrawerOpen] = useState(false);
  const [searchQuery, setSearchQuery] = useState('');

  const isSidebarCompact = sidebarWidth <= SIDEBAR_COLLAPSED_WIDTH;

  useEffect(() => {
    try {
      sessionStorage.setItem(SIDEBAR_WIDTH_SESSION_KEY, String(sidebarWidth));
    } catch {
      // Ignore storage errors.
    }
    if (sidebarWidth > SIDEBAR_COLLAPSED_WIDTH) {
      setLastExpandedWidth(sidebarWidth);
    }
  }, [sidebarWidth]);

  useEffect(() => {
    if (!isResizing) return;

    function handleMouseMove(e: MouseEvent) {
      const nextX = e.clientX;
      if (nextX < SIDEBAR_SNAP_COLLAPSE_THRESHOLD) {
        setSidebarWidth(SIDEBAR_COLLAPSED_WIDTH);
      } else {
        const clamped = Math.min(SIDEBAR_MAX_WIDTH, Math.max(SIDEBAR_MIN_EXPANDED_WIDTH, Math.round(nextX)));
        setSidebarWidth(clamped);
      }
    }

    function handleMouseUp() {
      setIsResizing(false);
    }

    document.body.style.cursor = 'col-resize';
    document.body.style.userSelect = 'none';
    window.addEventListener('mousemove', handleMouseMove);
    window.addEventListener('mouseup', handleMouseUp);

    return () => {
      document.body.style.cursor = '';
      document.body.style.userSelect = '';
      window.removeEventListener('mousemove', handleMouseMove);
      window.removeEventListener('mouseup', handleMouseUp);
    };
  }, [isResizing]);

  const notifQuery = useQuery({
    queryKey: ['my-notifications'],
    queryFn: async () => (await api.get<NotificationFeedResponse>('/notifications?page=1&pageSize=30')).data,
    enabled: Boolean(user),
    refetchInterval: 30000,
  });

  const pendingApprovalsQuery = useQuery({
    queryKey: ['admin-pending-approvals-count'],
    queryFn: async () => (await api.get<{ pendingCount: number }>('/registration/pending')).data,
    enabled: user?.role === 'Admin',
    refetchInterval: 60000,
  });
  const pendingCount = pendingApprovalsQuery.data?.pendingCount ?? 0;

  const pendingRefundsQuery = useQuery({
    queryKey: ['admin-pending-refunds-count'],
    queryFn: async () => (await api.get<Array<{ id: string }>>('/invoices/refund-requests?status=Pending')).data,
    enabled: user?.role === 'Admin',
    refetchInterval: 60000,
  });
  const pendingRefundCount = pendingRefundsQuery.data?.length ?? 0;

  const overdueInvoicesQuery = useQuery({
    queryKey: ['admin-overdue-invoices-count'],
    queryFn: async () => (await api.get<{ totalCount: number }>('/invoices?status=Overdue&page=1&pageSize=1')).data,
    enabled: user?.role === 'Admin',
    refetchInterval: 60000,
  });
  const overdueInvoiceCount = overdueInvoicesQuery.data?.totalCount ?? 0;

  const platformBadgesQuery = useQuery({
    queryKey: ['platform-nav-badges'],
    queryFn: async () =>
      (
        await api.get<{
          pendingSignupsCount: number;
          pendingInvoicesCount: number;
          purgeQueueCount: number;
          systemAlertsCount: number;
          failedEmailsCount: number;
          staleWorkersCount: number;
        }>('/platform/nav-badges')
      ).data,
    enabled: user?.role === 'SuperAdmin',
    refetchInterval: 60000,
  });
  const platformBadges = platformBadgesQuery.data;

  const studentBadgesQuery = useQuery({
    queryKey: ['student-nav-badges'],
    queryFn: async () =>
      (
        await api.get<{
          upcomingAssignmentsCount: number;
          upcomingExamsCount: number;
          unpaidInvoicesCount: number;
          unreadNotificationsCount: number;
        }>('/students/me/nav-badges')
      ).data,
    enabled: user?.role === 'Student',
    refetchInterval: 60000,
  });
  const studentBadges = studentBadgesQuery.data;

  const teacherBadgesQuery = useQuery({
    queryKey: ['teacher-nav-badges'],
    queryFn: async () =>
      (
        await api.get<{
          pendingGradingCount: number;
          pendingAppealsCount: number;
          flaggedAttemptsCount: number;
          pendingLeaveRequestsCount: number;
          openQuestionIssuesCount: number;
        }>('/teachers/me/nav-badges')
      ).data,
    enabled: user?.role === 'Teacher',
    refetchInterval: 60000,
  });
  const teacherBadges = teacherBadgesQuery.data;

  const parentBadgesQuery = useQuery({
    queryKey: ['parent-nav-badges', user?.id],
    queryFn: async () => (await api.get<ParentNavBadgesDto>('/parents/me/nav-badges')).data,
    enabled: user?.role === 'Parent',
    refetchInterval: 60000,
  });
  const parentBadges = parentBadgesQuery.data;

  const tenantBrandQuery = useQuery({
    queryKey: ['public-tenant', user?.tenantSlug ?? 'default'],
    queryFn: async () =>
      (await api.get<{ name: string; logoUrl?: string | null; accentColor?: string | null }>(
        `/tenants/public/${user?.tenantSlug || 'default'}`
      )).data,
    enabled: Boolean(user) && user?.role !== 'SuperAdmin',
  });

  const entitlementsQuery = useQuery({
    queryKey: ['tenant-entitlements', user?.tenantSlug ?? 'default'],
    queryFn: async () =>
      (await api.get<{
        tenantStatus: 'Active' | 'Suspended' | 'Locked';
        lockReason?: string | null;
        lockedAt?: string | null;
        planCode: string;
        planName: string;
        planType: 'Trial' | 'Standard' | 'Enterprise';
        trialEndsAt?: string | null;
        planExpiresAt?: string | null;
        daysRemaining?: number | null;
        features?: string[];
      }>('/tenants/entitlements')).data,
    enabled: Boolean(user) && user?.role !== 'SuperAdmin',
    staleTime: 60_000,
  });
  const entitlements = entitlementsQuery.data;

  useEffect(() => {
    applyTenantAccentColor(tenantBrandQuery.data?.accentColor);
  }, [tenantBrandQuery.data?.accentColor]);

  const markReadMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/notifications/${id}/read`);
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['my-notifications'] }),
  });

  const markAllReadMutation = useMutation({
    mutationFn: async () => {
      await api.post('/notifications/read-all');
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['my-notifications'] }),
  });

  function toggleSidebarCompact() {
    if (isSidebarCompact) {
      setSidebarWidth(lastExpandedWidth || SIDEBAR_DEFAULT_WIDTH);
    } else {
      setSidebarWidth(SIDEBAR_COLLAPSED_WIDTH);
    }
  }

  async function handleLogout() {
    await logout();
    toast({ tone: 'info', title: t('auth.signedOut') });
    navigate(to('/login'), { replace: true });
  }

  function handleGlobalSearch(e: FormEvent) {
    e.preventDefault();
    const q = searchQuery.trim();
    if (!q || !user) return;
    if (user.role === 'Student') {
      navigate(`${to('/student/exams')}?q=${encodeURIComponent(q)}`);
    } else if (user.role === 'Teacher') {
      navigate(`${to('/teacher/questions')}?q=${encodeURIComponent(q)}`);
    } else if (user.role === 'Admin') {
      navigate(`${to('/admin/invoices')}?q=${encodeURIComponent(q)}`);
    }
  }

  const adminNavGroups = useMemo<AdminNavGroup[]>(() => {
    if (user?.role !== 'Admin') return [];
    const features = new Set((entitlements?.features ?? []).map((f) => f.toLowerCase()));
    const hasAi = features.size === 0 || features.has('ai.question_gen');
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
  }, [entitlements?.features, overdueInvoiceCount, pendingCount, pendingRefundCount, t, to, user?.role]);

  const platformNavGroups = useMemo<PlatformNavGroup[]>(() => {
    if (user?.role !== 'SuperAdmin') return [];
    const pendingSignups = platformBadges?.pendingSignupsCount ?? 0;
    const pendingInvoices = platformBadges?.pendingInvoicesCount ?? 0;
    const purgeQueue = platformBadges?.purgeQueueCount ?? 0;
    const systemAlerts = platformBadges?.systemAlertsCount ?? 0;

    return [
      {
        id: 'platform-overview',
        label: t('nav.platformGroups.overview'),
        items: [
          {
            id: 'platform-dashboard',
            label: t('nav.platform.dashboard'),
            to: to('/platform'),
            icon: <LayoutDashboard className="h-4 w-4" />,
            end: true,
          },
        ],
      },
      {
        id: 'platform-customers',
        label: t('nav.platformGroups.customers'),
        items: [
          {
            id: 'platform-tenants',
            label: t('nav.platform.tenants'),
            to: to('/platform/tenants'),
            icon: <Building2 className="h-4 w-4" />,
          },
          {
            id: 'platform-signups',
            label: t('nav.platform.signups'),
            to: to('/platform/signups'),
            icon: <UserCheck className="h-4 w-4" />,
            badgeCount: pendingSignups,
            badgeTone: 'danger',
            badgeTitle: t('nav.platformBadges.pendingSignups', { count: pendingSignups }),
          },
          {
            id: 'platform-support',
            label: t('nav.platform.support'),
            to: to('/platform/support'),
            icon: <Inbox className="h-4 w-4" />,
          },
        ],
      },
      {
        id: 'platform-revenue',
        label: t('nav.platformGroups.revenue'),
        items: [
          {
            id: 'platform-billing',
            label: t('nav.platform.billing'),
            to: to('/platform/billing'),
            icon: <Receipt className="h-4 w-4" />,
            badgeCount: pendingInvoices,
            badgeTone: 'warning',
            badgeTitle: t('nav.platformBadges.pendingInvoices', { count: pendingInvoices }),
          },
          {
            id: 'platform-plans',
            label: t('nav.platform.plans'),
            to: to('/platform/plans'),
            icon: <CreditCard className="h-4 w-4" />,
          },
          {
            id: 'platform-coupons',
            label: t('nav.platform.coupons'),
            to: to('/platform/coupons'),
            icon: <Tag className="h-4 w-4" />,
          },
          {
            id: 'platform-partners',
            label: t('nav.platform.partners'),
            to: to('/platform/partners'),
            icon: <Handshake className="h-4 w-4" />,
          },
        ],
      },
      {
        id: 'platform-operations',
        label: t('nav.platformGroups.operations'),
        items: [
          {
            id: 'platform-system',
            label: t('nav.platform.system'),
            to: to('/platform/system'),
            icon: <Activity className="h-4 w-4" />,
            badgeCount: systemAlerts,
            badgeTone: 'danger',
            badgeTitle: t('nav.platformBadges.systemAlerts', { count: systemAlerts }),
          },
          {
            id: 'platform-ai',
            label: t('nav.platform.ai'),
            to: to('/platform/ai'),
            icon: <Sparkles className="h-4 w-4" />,
          },
          {
            id: 'platform-announcements',
            label: t('nav.platform.announcements'),
            to: to('/platform/announcements'),
            icon: <Megaphone className="h-4 w-4" />,
          },
          {
            id: 'platform-data-queue',
            label: t('nav.platform.dataQueue'),
            to: to('/platform/data-queue'),
            icon: <Database className="h-4 w-4" />,
            badgeCount: purgeQueue,
            badgeTone: 'warning',
            badgeTitle: t('nav.platformBadges.purgeQueue', { count: purgeQueue }),
          },
          {
            id: 'platform-domains',
            label: t('nav.platform.domains'),
            to: to('/platform/domains'),
            icon: <Globe className="h-4 w-4" />,
          },
        ],
      },
      {
        id: 'platform-security',
        label: t('nav.platformGroups.security'),
        items: [
          {
            id: 'platform-admins',
            label: t('nav.platform.admins'),
            to: to('/platform/admins'),
            icon: <UserCog className="h-4 w-4" />,
          },
          {
            id: 'platform-security-center',
            label: t('nav.platform.security'),
            to: to('/platform/security'),
            icon: <ShieldAlert className="h-4 w-4" />,
          },
          {
            id: 'platform-legal',
            label: t('nav.platform.legal'),
            to: to('/platform/legal'),
            icon: <FileText className="h-4 w-4" />,
          },
          {
            id: 'platform-audit-logs',
            label: t('nav.platform.auditLogs'),
            to: to('/platform/audit-logs'),
            icon: <ShieldCheck className="h-4 w-4" />,
          },
        ],
      },
      {
        id: 'platform-config',
        label: t('nav.platformGroups.config'),
        items: [
          {
            id: 'platform-settings',
            label: t('nav.platform.settings'),
            to: to('/platform/settings'),
            icon: <Settings className="h-4 w-4" />,
          },
        ],
      },
    ];
  }, [
    platformBadges?.pendingInvoicesCount,
    platformBadges?.pendingSignupsCount,
    platformBadges?.purgeQueueCount,
    platformBadges?.systemAlertsCount,
    t,
    to,
    user?.role,
  ]);

  const studentNavGroups = useMemo<StudentNavGroup[]>(() => {
    if (user?.role !== 'Student') return [];
    const features = new Set((entitlements?.features ?? []).map((f) => f.toLowerCase()));
    const hasAiStudyPlan = features.size === 0 || features.has('ai.study_plan');
    const upcomingAssignments = studentBadges?.upcomingAssignmentsCount ?? 0;
    const upcomingExams = studentBadges?.upcomingExamsCount ?? 0;
    const unpaidInvoices = studentBadges?.unpaidInvoicesCount ?? 0;
    const unreadNotifications = notifQuery.data?.unreadCount ?? studentBadges?.unreadNotificationsCount ?? 0;

    return [
      {
        id: 'student-overview',
        label: t('nav.studentGroups.overview'),
        items: [
          {
            id: 'student-dashboard',
            label: t('nav.dashboard'),
            to: to('/student'),
            icon: <LayoutDashboard className="h-4 w-4" />,
            end: true,
          },
        ],
      },
      {
        id: 'student-learning',
        label: t('nav.studentGroups.learning'),
        items: [
          {
            id: 'student-classes',
            label: t('nav.student.classes'),
            to: to('/classes/workspace'),
            icon: <BookOpen className="h-4 w-4" />,
          },
          {
            id: 'student-schedule',
            label: t('nav.student.schedule'),
            to: to('/student/schedule'),
            icon: <CalendarClock className="h-4 w-4" />,
          },
          {
            id: 'student-assignments',
            label: t('nav.student.assignments'),
            to: to('/student/assignments'),
            icon: <ClipboardList className="h-4 w-4" />,
            badgeCount: upcomingAssignments,
            badgeTone: 'warning',
            badgeTitle: t('nav.studentBadges.upcomingAssignments', { count: upcomingAssignments }),
          },
          {
            id: 'student-materials',
            label: t('nav.student.materials'),
            to: to('/student/materials'),
            icon: <FolderOpen className="h-4 w-4" />,
          },
        ],
      },
      {
        id: 'student-exams',
        label: t('nav.studentGroups.exams'),
        items: [
          {
            id: 'student-exams-list',
            label: t('nav.student.exams'),
            to: to('/student/exams'),
            icon: <ClipboardCheck className="h-4 w-4" />,
            badgeCount: upcomingExams,
            badgeTone: 'accent',
            badgeTitle: t('nav.studentBadges.upcomingExams', { count: upcomingExams }),
          },
          {
            id: 'student-results',
            label: t('nav.student.results'),
            to: to('/student/results'),
            icon: <TrendingUp className="h-4 w-4" />,
          },
          {
            id: 'student-practice',
            label: t('nav.student.practice'),
            to: to('/student/practice'),
            icon: <Target className="h-4 w-4" />,
          },
          {
            id: 'student-certificates',
            label: t('nav.student.certificates'),
            to: to('/student/certificates'),
            icon: <Award className="h-4 w-4" />,
          },
        ],
      },
      {
        id: 'student-tuition',
        label: t('nav.studentGroups.tuition'),
        items: [
          {
            id: 'student-invoices',
            label: t('nav.studentInvoices'),
            to: to('/student/invoices'),
            icon: <Receipt className="h-4 w-4" />,
            badgeCount: unpaidInvoices,
            badgeTone: 'danger',
            badgeTitle: t('nav.studentBadges.unpaidInvoices', { count: unpaidInvoices }),
          },
        ],
      },
      {
        id: 'student-support',
        label: t('nav.studentGroups.support'),
        items: [
          {
            id: 'student-notifications',
            label: t('nav.student.notifications'),
            to: to('/student/notifications'),
            icon: <Bell className="h-4 w-4" />,
            badgeCount: unreadNotifications,
            badgeTone: 'danger',
            badgeTitle: t('nav.studentBadges.unreadNotifications', { count: unreadNotifications }),
          },
          {
            id: 'student-ai',
            label: t('nav.student.aiAssistant'),
            to: to('/ai'),
            icon: <Sparkles className="h-4 w-4" />,
            locked: !hasAiStudyPlan,
            lockedTooltip: t('nav.student.aiMaxOnlyTooltip'),
          },
          {
            id: 'student-help',
            label: t('nav.student.help'),
            to: to('/student/help'),
            icon: <HelpCircle className="h-4 w-4" />,
          },
        ],
      },
      {
        id: 'student-account',
        label: t('nav.studentGroups.account'),
        items: [
          {
            id: 'student-profile',
            label: t('nav.profile'),
            to: to('/profile'),
            icon: <UserIcon className="h-4 w-4" />,
          },
          ...(import.meta.env.DEV
            ? [
                {
                  id: 'student-design-system',
                  label: t('nav.designSystem'),
                  to: to('/design-system'),
                  icon: <Palette className="h-4 w-4" />,
                },
              ]
            : []),
        ],
      },
    ];
  }, [
    entitlements?.features,
    notifQuery.data?.unreadCount,
    studentBadges?.unpaidInvoicesCount,
    studentBadges?.unreadNotificationsCount,
    studentBadges?.upcomingAssignmentsCount,
    studentBadges?.upcomingExamsCount,
    t,
    to,
    user?.role,
  ]);

  const teacherNavGroups = useMemo<TeacherNavGroup[]>(() => {
    if (user?.role !== 'Teacher') return [];
    const features = new Set((entitlements?.features ?? []).map((f) => f.toLowerCase()));
    const hasAi = features.size === 0 || features.has('ai.question_gen') || features.has('ai.essay_assist');
    const gradingTotal =
      (teacherBadges?.pendingGradingCount ?? 0) +
      (teacherBadges?.pendingAppealsCount ?? 0) +
      (teacherBadges?.flaggedAttemptsCount ?? 0);
    const pendingLeaves = teacherBadges?.pendingLeaveRequestsCount ?? 0;
    const openQuestionIssues = teacherBadges?.openQuestionIssuesCount ?? 0;

    return [
      {
        id: 'overview',
        label: t('nav.teacherGroups.overview'),
        items: [
          {
            id: 'teacher-dashboard',
            label: t('nav.teacher.overview'),
            to: to('/teacher'),
            icon: <LayoutDashboard className="h-4 w-4" />,
            end: true,
          },
        ],
      },
      {
        id: 'my-classes',
        label: t('nav.teacherGroups.myClasses'),
        items: [
          {
            id: 'teacher-classes',
            label: t('nav.teacher.classes'),
            to: to('/classes/workspace'),
            icon: <BookOpen className="h-4 w-4" />,
          },
          {
            id: 'teacher-schedule',
            label: t('nav.teacher.schedule'),
            to: to('/teacher/schedule'),
            icon: <CalendarClock className="h-4 w-4" />,
          },
          {
            id: 'teacher-attendance',
            label: t('nav.teacher.attendance'),
            to: to('/teacher/attendance'),
            icon: <CheckSquare className="h-4 w-4" />,
          },
          {
            id: 'teacher-gradebook',
            label: t('nav.teacher.gradebook'),
            to: to('/teacher/gradebook'),
            icon: <ClipboardList className="h-4 w-4" />,
          },
          {
            id: 'teacher-assignments',
            label: t('nav.teacher.assignments'),
            to: to('/teacher/assignments'),
            icon: <FileText className="h-4 w-4" />,
          },
          {
            id: 'teacher-logbook',
            label: t('nav.teacher.logbook'),
            to: to('/teacher/logbook'),
            icon: <BookText className="h-4 w-4" />,
          },
        ],
      },
      {
        id: 'exams',
        label: t('nav.teacherGroups.exams'),
        items: [
          {
            id: 'teacher-questions',
            label: t('nav.teacher.questions'),
            to: to('/teacher/questions'),
            icon: <FileQuestion className="h-4 w-4" />,
            badgeCount: openQuestionIssues,
            badgeTone: 'warning',
            badgeTitle: t('nav.teacherBadges.openQuestionIssues', { count: openQuestionIssues }),
          },
          {
            id: 'teacher-exams',
            label: t('nav.teacher.exams'),
            to: to('/teacher/exams'),
            icon: <ClipboardCheck className="h-4 w-4" />,
          },
          {
            id: 'teacher-grading',
            label: t('nav.teacher.grading'),
            to: to('/teacher/grading'),
            icon: <ClipboardEdit className="h-4 w-4" />,
            badgeCount: gradingTotal,
            badgeTone: 'danger',
            badgeTitle: t('nav.teacherBadges.gradingQueue', {
              grading: teacherBadges?.pendingGradingCount ?? 0,
              appeals: teacherBadges?.pendingAppealsCount ?? 0,
              flagged: teacherBadges?.flaggedAttemptsCount ?? 0,
            }),
          },
        ],
      },
      {
        id: 'students',
        label: t('nav.teacherGroups.students'),
        items: [
          {
            id: 'teacher-students',
            label: t('nav.teacher.students'),
            to: to('/teacher/students'),
            icon: <Users className="h-4 w-4" />,
          },
          {
            id: 'teacher-at-risk',
            label: t('nav.teacher.atRisk'),
            to: to('/teacher/at-risk'),
            icon: <AlertTriangle className="h-4 w-4" />,
          },
          {
            id: 'teacher-communications',
            label: t('nav.teacher.communications'),
            to: to('/teacher/communications'),
            icon: <MessageSquare className="h-4 w-4" />,
            badgeCount: pendingLeaves,
            badgeTone: 'warning',
            badgeTitle: t('nav.teacherBadges.pendingLeaves', { count: pendingLeaves }),
          },
        ],
      },
      {
        id: 'reports',
        label: t('nav.teacherGroups.reports'),
        items: [
          {
            id: 'teacher-analytics',
            label: t('nav.teacher.analytics'),
            to: to('/teacher/analytics'),
            icon: <BarChart3 className="h-4 w-4" />,
          },
        ],
      },
      {
        id: 'tools',
        label: t('nav.teacherGroups.tools'),
        items: [
          {
            id: 'teacher-advanced',
            label: t('nav.teacher.advanced'),
            to: to('/teacher/advanced'),
            icon: <Wrench className="h-4 w-4" />,
          },
          {
            id: 'teacher-ai',
            label: t('nav.teacher.aiAssistant'),
            to: to('/ai'),
            icon: <Sparkles className="h-4 w-4" />,
            locked: !hasAi,
            lockedTooltip: t('nav.teacher.aiMaxOnlyTooltip'),
          },
          {
            id: 'teacher-profile',
            label: t('nav.teacher.profile'),
            to: to('/profile'),
            icon: <UserIcon className="h-4 w-4" />,
          },
          ...(import.meta.env.DEV
            ? [
                {
                  id: 'teacher-design-system',
                  label: t('nav.designSystem'),
                  to: to('/design-system'),
                  icon: <Palette className="h-4 w-4" />,
                },
              ]
            : []),
        ],
      },
    ];
  }, [
    entitlements?.features,
    t,
    teacherBadges?.flaggedAttemptsCount,
    teacherBadges?.openQuestionIssuesCount,
    teacherBadges?.pendingAppealsCount,
    teacherBadges?.pendingGradingCount,
    teacherBadges?.pendingLeaveRequestsCount,
    to,
    user?.role,
  ]);

  const parentNavGroups = useMemo<ParentNavGroup[]>(() => {
    if (user?.role !== 'Parent') return [];
    return [
      {
        id: 'parent-family',
        label: t('nav.parent.groupFamily'),
        items: [
          {
            id: 'parent-overview',
            label: t('nav.parent.overview'),
            to: to('/parent'),
            icon: <LayoutDashboard className="h-4 w-4" />,
            end: true,
          },
          {
            id: 'parent-children',
            label: t('nav.parent.children'),
            to: to('/parent/children'),
            icon: <Users className="h-4 w-4" />,
          },
          {
            id: 'parent-schedule',
            label: t('nav.parent.schedule'),
            to: to('/parent/schedule'),
            icon: <CalendarDays className="h-4 w-4" />,
          },
          {
            id: 'parent-attendance',
            label: t('nav.parent.attendance'),
            to: to('/parent/attendance'),
            icon: <UserCheck className="h-4 w-4" />,
          },
          {
            id: 'parent-leave-requests',
            label: t('nav.parent.leaveRequests'),
            to: to('/parent/leave-requests'),
            icon: <CalendarClock className="h-4 w-4" />,
            badgeCount: parentBadges?.pendingLeaveRequestsCount,
            badgeTone: 'warning',
          },
        ],
      },
      {
        id: 'parent-academics',
        label: t('nav.parent.groupAcademics'),
        items: [
          {
            id: 'parent-learning',
            label: t('nav.parent.learning'),
            to: to('/parent/learning'),
            icon: <BookOpen className="h-4 w-4" />,
          },
          {
            id: 'parent-results',
            label: t('nav.parent.results'),
            to: to('/parent/results'),
            icon: <TrendingUp className="h-4 w-4" />,
          },
          {
            id: 'parent-report-cards',
            label: t('nav.parent.reportCards'),
            to: to('/parent/report-cards'),
            icon: <Award className="h-4 w-4" />,
          },
        ],
      },
      {
        id: 'parent-communication',
        label: t('nav.parent.groupCommunication'),
        items: [
          {
            id: 'parent-contact-book',
            label: t('nav.parent.contactBook'),
            to: to('/parent/contact-book'),
            icon: <ClipboardList className="h-4 w-4" />,
            badgeCount: parentBadges?.unacknowledgedContactBookCount,
            badgeTone: 'accent',
          },
          {
            id: 'parent-messages',
            label: t('nav.parent.messages'),
            to: to('/parent/messages'),
            icon: <MessageSquare className="h-4 w-4" />,
            badgeCount: parentBadges?.unreadMessagesCount,
            badgeTone: 'accent',
          },
          {
            id: 'parent-conferences',
            label: t('nav.parent.conferences'),
            to: to('/parent/conferences'),
            icon: <CalendarCheck className="h-4 w-4" />,
            badgeCount: parentBadges?.upcomingConferencesCount,
            badgeTone: 'accent',
          },
          {
            id: 'parent-notifications',
            label: t('nav.parent.notifications'),
            to: to('/parent/notifications'),
            icon: <Bell className="h-4 w-4" />,
            badgeCount: notifQuery.data?.unreadCount ?? parentBadges?.unreadNotificationsCount,
            badgeTone: 'danger',
          },
        ],
      },
      {
        id: 'parent-account',
        label: t('nav.parent.groupAccount'),
        items: [
          {
            id: 'parent-invoices',
            label: t('nav.parent.invoices'),
            to: to('/parent/invoices'),
            icon: <Receipt className="h-4 w-4" />,
            badgeCount: parentBadges?.unpaidInvoicesCount,
            badgeTone: 'danger',
          },
          {
            id: 'parent-profile',
            label: t('nav.profile'),
            to: to('/profile'),
            icon: <UserIcon className="h-4 w-4" />,
          },
          ...(import.meta.env.DEV
            ? [
                {
                  id: 'parent-design-system',
                  label: t('nav.designSystem'),
                  to: to('/design-system'),
                  icon: <Palette className="h-4 w-4" />,
                },
              ]
            : []),
        ],
      },
    ];
  }, [
    notifQuery.data?.unreadCount,
    parentBadges?.pendingLeaveRequestsCount,
    parentBadges?.unacknowledgedContactBookCount,
    parentBadges?.unpaidInvoicesCount,
    parentBadges?.unreadMessagesCount,
    parentBadges?.unreadNotificationsCount,
    parentBadges?.upcomingConferencesCount,
    t,
    to,
    user?.role,
  ]);

  const navItems = useMemo<NavItem[]>(() => {
    if (
      !user ||
      user.role === 'Admin' ||
      user.role === 'SuperAdmin' ||
      user.role === 'Student' ||
      user.role === 'Teacher' ||
      user.role === 'Parent'
    ) {
      return [];
    }
    const role: UserRole = user.role;
    const items: NavItem[] = [];

    if (role === 'Parent') {
      items.push(
        { label: t('nav.parentChildren'), to: to('/parent'), icon: <Users className="h-4 w-4" />, end: true },
        { label: t('nav.parentInvoices'), to: to('/parent/invoices'), icon: <Receipt className="h-4 w-4" /> }
      );
    }

    items.push({ label: t('nav.profile'), to: to('/profile'), icon: <UserIcon className="h-4 w-4" /> });

    if (import.meta.env.DEV) {
      items.push({ label: t('nav.designSystem'), to: to('/design-system'), icon: <Palette className="h-4 w-4" /> });
    }

    return items;
  }, [t, to, user]);

  function renderNavList(compact: boolean, onItemClick?: () => void) {
    if (user?.role === 'SuperAdmin') {
      return (
        <div className="flex flex-col gap-3">
          <PlatformSidebarNav groups={platformNavGroups} compact={compact} onItemClick={onItemClick} />
          <div className="border-t border-border-subtle pt-2 flex flex-col gap-1">
            {[
              { label: t('nav.profile'), to: to('/profile'), icon: <UserIcon className="h-4 w-4" /> },
              ...(import.meta.env.DEV
                ? [{ label: t('nav.designSystem'), to: to('/design-system'), icon: <Palette className="h-4 w-4" /> }]
                : []),
            ].map((item) => {
              const link = (
                <NavLink
                  key={item.to}
                  to={item.to}
                  onClick={onItemClick}
                  className={({ isActive }) =>
                    cn(
                      'flex items-center gap-2.5 rounded-pill px-3 py-1.5 text-ds-sm font-medium transition-colors',
                      compact && 'justify-center px-2 py-2',
                      isActive
                        ? 'bg-accent-bg text-accent font-semibold'
                        : 'text-fg-secondary hover:bg-surface-hover hover:text-fg'
                    )
                  }
                >
                  <span className="shrink-0" aria-hidden="true">{item.icon}</span>
                  {!compact && <span className="truncate">{item.label}</span>}
                </NavLink>
              );
              return compact ? (
                <Tooltip key={item.to} content={item.label} side="right">
                  {link}
                </Tooltip>
              ) : (
                link
              );
            })}
          </div>
        </div>
      );
    }

    if (user?.role === 'Admin') {
      return (
        <div className="flex flex-col gap-3">
          <AdminSidebarNav groups={adminNavGroups} compact={compact} onItemClick={onItemClick} />
          <div className="border-t border-border-subtle pt-2 flex flex-col gap-1">
            {[
              { label: t('nav.profile'), to: to('/profile'), icon: <UserIcon className="h-4 w-4" /> },
              ...(import.meta.env.DEV
                ? [{ label: t('nav.designSystem'), to: to('/design-system'), icon: <Palette className="h-4 w-4" /> }]
                : []),
            ].map((item) => {
              const link = (
                <NavLink
                  key={item.to}
                  to={item.to}
                  onClick={onItemClick}
                  className={({ isActive }) =>
                    cn(
                      'flex items-center gap-2.5 rounded-pill px-3 py-1.5 text-ds-sm font-medium transition-colors',
                      compact && 'justify-center px-2 py-2',
                      isActive
                        ? 'bg-accent-bg text-accent font-semibold'
                        : 'text-fg-secondary hover:bg-surface-hover hover:text-fg'
                    )
                  }
                >
                  <span className="shrink-0" aria-hidden="true">{item.icon}</span>
                  {!compact && <span className="truncate">{item.label}</span>}
                </NavLink>
              );
              return compact ? (
                <Tooltip key={item.to} content={item.label} side="right">
                  {link}
                </Tooltip>
              ) : (
                link
              );
            })}
          </div>
        </div>
      );
    }

    if (user?.role === 'Student') {
      return <StudentSidebarNav groups={studentNavGroups} compact={compact} onItemClick={onItemClick} />;
    }

    if (user?.role === 'Teacher') {
      return <TeacherSidebarNav groups={teacherNavGroups} compact={compact} onItemClick={onItemClick} />;
    }

    if (user?.role === 'Parent') {
      return <ParentSidebarNav groups={parentNavGroups} compact={compact} onItemClick={onItemClick} />;
    }

    return (
      <nav aria-label="Main navigation" className="flex flex-col gap-1">
        {navItems.map((item) => {
          const link = (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.end}
              onClick={onItemClick}
              className={({ isActive }) =>
                cn(
                  'flex items-center gap-3 rounded-pill px-3 py-2 text-ds-sm font-medium transition-colors',
                  compact && 'justify-center px-2',
                  isActive
                    ? 'bg-accent-bg text-accent font-semibold'
                    : 'text-fg-secondary hover:bg-surface-hover hover:text-fg'
                )
              }
            >
              <span className="shrink-0" aria-hidden="true">{item.icon}</span>
              {!compact && <span className="truncate">{item.label}</span>}
            </NavLink>
          );

          return compact ? (
            <Tooltip key={item.to} content={item.label} side="right">
              {link}
            </Tooltip>
          ) : (
            link
          );
        })}
      </nav>
    );
  }

  return (
    <div className="h-screen overflow-hidden flex flex-col bg-bg text-fg">
      <a
        href="#main-content"
        className="sr-only focus:not-sr-only focus:fixed focus:left-4 focus:top-4 focus:z-50 focus:rounded-pill focus:bg-primary focus:px-4 focus:py-2 focus:text-ds-sm focus:text-primary-fg"
      >
        {t('app.skipToContent')}
      </a>

      {/* Minimalist Top App Bar */}
      <header className="shrink-0 z-30 h-14 border-b border-border bg-bg/95 backdrop-blur-sm">
        <div className="flex h-full items-center justify-between gap-3 px-3 sm:px-5">
          {/* Left: Menu + Logo */}
          <div className="flex items-center gap-2">
            <IconButton
              aria-label={t('common.openMenu')}
              onClick={() => setMobileMenuOpen(true)}
              className="lg:hidden"
            >
              <Menu className="h-5 w-5" aria-hidden="true" />
            </IconButton>

            <Link
              to={user ? to(defaultRouteForRole(user.role)) : to('/')}
              className="flex items-center gap-2 font-semibold text-fg tracking-tight"
            >
              {/* Previous logo kept for easy rollback: <img src="/logo/vinaexam-icon.png" alt="" aria-hidden="true" className="h-8 w-8 object-contain" /> */}
              <img src="/logo/logo-2-icon.png" alt="" aria-hidden="true" className="h-8 w-8 object-contain" />
              <span className="text-ds-base">{t('app.name')}</span>
            </Link>
          </div>

          {/* Center: Global Search */}
          {user?.role === 'SuperAdmin' ? (
            <PlatformGlobalSearch />
          ) : user?.role === 'Student' ? (
            <StudentGlobalSearch />
          ) : user?.role === 'Parent' ? (
            <div className="hidden md:flex flex-1" />
          ) : (
            <form onSubmit={handleGlobalSearch} className="hidden md:flex flex-1 max-w-md mx-4">
              <div className="relative w-full">
                <Search
                  className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-fg-secondary"
                  aria-hidden="true"
                />
                <input
                  type="search"
                  value={searchQuery}
                  onChange={(e) => setSearchQuery(e.target.value)}
                  placeholder={t('common.globalSearch')}
                  aria-label={t('common.globalSearch')}
                  className="h-9 w-full rounded-pill border border-border bg-surface pl-9 pr-4 text-ds-sm text-fg placeholder:text-fg-disabled transition-colors focus:border-accent focus:bg-bg focus:outline-none"
                />
              </div>
            </form>
          )}

          {/* Right: Language, Theme, Notifications, Avatar */}
          <div className="flex items-center gap-1 sm:gap-1.5">
            {/* Language switcher VI / EN */}
            <div
              role="group"
              aria-label={t('common.language')}
              className="inline-flex items-center rounded-pill border border-border bg-surface p-0.5 text-ds-xs"
            >
              {(['vi', 'en'] as const).map((code) => (
                <button
                  key={code}
                  type="button"
                  onClick={() => switchLocale(code)}
                  className={cn(
                    'rounded-pill px-2.5 py-1 font-medium uppercase transition-colors',
                    locale === code
                      ? 'bg-bg text-fg shadow-sm'
                      : 'text-fg-secondary hover:text-fg'
                  )}
                >
                  {code}
                </button>
              ))}
            </div>

            {/* Theme toggle */}
            <Tooltip content={resolvedTheme === 'dark' ? t('common.lightMode') : t('common.darkMode')}>
              <IconButton
                aria-label={resolvedTheme === 'dark' ? t('common.lightMode') : t('common.darkMode')}
                onClick={toggleTheme}
              >
                {resolvedTheme === 'dark' ? (
                  <Sun className="h-4 w-4" aria-hidden="true" />
                ) : (
                  <Moon className="h-4 w-4" aria-hidden="true" />
                )}
              </IconButton>
            </Tooltip>

            {/* Live Notifications Bell -> Opens Right-side Drawer (all roles) */}
            <div className="relative">
              <Tooltip content={t('common.notifications')}>
                <IconButton
                  aria-label={t('common.notifications')}
                  onClick={() => setNotifDrawerOpen(true)}
                >
                  <Bell className="h-4 w-4" aria-hidden="true" />
                </IconButton>
              </Tooltip>
              {(() => {
                const personalUnread = notifQuery.data?.unreadCount ?? 0;
                const superAlerts =
                  user?.role === 'SuperAdmin' && platformBadges
                    ? platformBadges.pendingSignupsCount +
                      platformBadges.pendingInvoicesCount +
                      platformBadges.systemAlertsCount
                    : 0;
                const totalBadge = personalUnread + superAlerts;
                if (totalBadge <= 0) return null;
                return (
                  <span className="pointer-events-none absolute right-1 top-1 flex h-4 min-w-[16px] items-center justify-center rounded-full bg-danger px-1 text-[10px] font-bold text-danger-fg">
                    {totalBadge > 9 ? '9+' : totalBadge}
                  </span>
                );
              })()}
            </div>

            <NotificationDrawer
              open={notifDrawerOpen}
              onOpenChange={setNotifDrawerOpen}
              items={notifQuery.data?.page.items ?? []}
              unreadCount={notifQuery.data?.unreadCount ?? 0}
              onMarkRead={(id) => markReadMutation.mutate(id)}
              onMarkAllRead={() => markAllReadMutation.mutate()}
              markingAllRead={markAllReadMutation.isPending}
              isSuperAdmin={user?.role === 'SuperAdmin'}
              platformBadges={platformBadges}
            />

            {/* User Avatar Menu */}
            {user && (
              <DropdownMenu
                trigger={
                  <button
                    type="button"
                    aria-label={user.fullName}
                    className="ml-1 flex items-center gap-2 rounded-pill p-0.5 pr-2 hover:bg-surface-hover transition-colors"
                  >
                    <Avatar name={user.fullName} src={user.avatarUrl} size="sm" />
                    <span className="hidden sm:block text-left leading-tight max-w-[140px]">
                      <span className="block truncate text-ds-xs font-medium text-fg">{user.fullName}</span>
                      <span className="block truncate text-[11px] text-fg-secondary">
                        {t(`roles.${user.role}`)}
                      </span>
                    </span>
                  </button>
                }
                header={
                  <div>
                    <div className="text-ds-sm font-semibold text-fg truncate">{user.fullName}</div>
                    <div className="text-ds-xs text-fg-secondary truncate">{user.email}</div>
                  </div>
                }
                items={[
                  {
                    label: t('nav.profile'),
                    icon: <UserIcon className="h-4 w-4" />,
                    onSelect: () => navigate(to('/profile')),
                  },
                  {
                    label: t('nav.signOut'),
                    icon: <LogOut className="h-4 w-4" />,
                    destructive: true,
                    separatorBefore: true,
                    onSelect: () => void handleLogout(),
                  },
                ]}
              />
            )}
          </div>
        </div>
      </header>

      {/* Body: Resizable Desktop Sidebar + Independently Scrollable Main Content */}
      <div className="relative flex flex-1 min-h-0 overflow-hidden">
        {/* Desktop Resizable Sidebar (expanded by default; drag right edge to resize or snap to icon-only) */}
        <aside
          style={{ width: `${sidebarWidth}px` }}
          className={cn(
            'relative hidden lg:flex h-full flex-col justify-between border-r border-border bg-bg p-3 shrink-0',
            !isResizing && 'transition-[width] duration-150'
          )}
        >
          <div className="flex-1 overflow-y-auto overscroll-contain pr-0.5">
            {renderNavList(isSidebarCompact)}
          </div>

          <div className="pt-3 border-t border-border-subtle flex justify-end shrink-0">
            <Tooltip
              content={isSidebarCompact ? t('common.expandSidebar') : t('common.collapseSidebar')}
              side="right"
            >
              <IconButton
                aria-label={isSidebarCompact ? t('common.expandSidebar') : t('common.collapseSidebar')}
                size="sm"
                onClick={toggleSidebarCompact}
              >
                {isSidebarCompact ? <ChevronRight className="h-4 w-4" /> : <ChevronLeft className="h-4 w-4" />}
              </IconButton>
            </Tooltip>
          </div>

          {/* Draggable resize handle on right border */}
          <div
            role="separator"
            aria-orientation="vertical"
            aria-label={locale === 'en' ? 'Resize navigation sidebar' : 'Kéo để thay đổi độ rộng thanh điều hướng'}
            aria-valuemin={SIDEBAR_COLLAPSED_WIDTH}
            aria-valuemax={SIDEBAR_MAX_WIDTH}
            aria-valuenow={sidebarWidth}
            tabIndex={0}
            onMouseDown={(e) => {
              e.preventDefault();
              setIsResizing(true);
            }}
            onDoubleClick={toggleSidebarCompact}
            onKeyDown={(e) => {
              if (e.key === 'ArrowLeft') {
                e.preventDefault();
                setSidebarWidth((w) =>
                  w - 24 < SIDEBAR_SNAP_COLLAPSE_THRESHOLD
                    ? SIDEBAR_COLLAPSED_WIDTH
                    : Math.max(SIDEBAR_MIN_EXPANDED_WIDTH, w - 24)
                );
              } else if (e.key === 'ArrowRight') {
                e.preventDefault();
                setSidebarWidth((w) =>
                  w <= SIDEBAR_COLLAPSED_WIDTH
                    ? SIDEBAR_MIN_EXPANDED_WIDTH
                    : Math.min(SIDEBAR_MAX_WIDTH, w + 24)
                );
              }
            }}
            title={
              locale === 'en'
                ? 'Drag to resize (pull left to collapse to icons, double-click to toggle)'
                : 'Kéo để đổi độ rộng (kéo sâu sang trái để thu gọn chỉ còn icon, nhấp đúp để bật/tắt)'
            }
            className={cn(
              'absolute top-0 right-0 bottom-0 w-1.5 cursor-col-resize z-20 transition-colors',
              isResizing ? 'bg-accent/60' : 'hover:bg-accent/40'
            )}
          />
        </aside>

        {/* Mobile Drawer */}
        <Drawer
          open={mobileMenuOpen}
          onOpenChange={setMobileMenuOpen}
          title={t('app.name')}
          side="left"
        >
          {renderNavList(false, () => setMobileMenuOpen(false))}
        </Drawer>

        {/* Main workspace (independently scrollable) */}
        <main id="main-content" className="flex-1 min-w-0 overflow-y-auto overscroll-contain bg-surface/40">
          <MaintenanceBanner variant="bar" userRole={user?.role} />
          {user?.role === 'Admin' && entitlements?.tenantStatus === 'Locked' && (
            <div className="border-b border-danger/30 bg-danger/10 px-4 py-3 text-ds-sm text-fg">
              <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-3 sm:px-2 lg:px-4">
                <div className="flex items-start gap-2.5">
                  <Lock className="mt-0.5 h-4 w-4 shrink-0 text-danger" aria-hidden="true" />
                  <div>
                    <p className="font-semibold text-danger">
                      {locale === 'en'
                        ? 'Workspace is temporarily locked (Admin recovery mode)'
                        : 'Không gian trung tâm đang tạm khóa (Chế độ quản trị khôi phục)'}
                    </p>
                    <p className="text-ds-xs text-fg-secondary">
                      {locale === 'en'
                        ? 'Teachers, students, and parents cannot sign in until upgraded. You can still review settings, export CSV reports, or upgrade your plan. Data is retained safely for 30 days.'
                        : 'Giáo viên, học viên và phụ huynh tạm không thể đăng nhập cho đến khi gia hạn. Bạn vẫn có thể xem cấu hình, xuất báo cáo CSV hoặc nâng cấp gói. Dữ liệu được bảo lưu an toàn trong 30 ngày.'}
                    </p>
                  </div>
                </div>
                <Link
                  to={to('/admin/billing')}
                  className="inline-flex shrink-0 items-center rounded-pill bg-danger px-3.5 py-1.5 text-ds-xs font-medium text-danger-fg hover:opacity-90 transition-opacity"
                >
                  {locale === 'en' ? 'Upgrade & Unlock' : 'Gia hạn & Mở khóa'}
                </Link>
              </div>
            </div>
          )}

          {user?.role === 'Admin' &&
            entitlements?.tenantStatus === 'Active' &&
            entitlements?.planType === 'Trial' &&
            typeof entitlements.daysRemaining === 'number' && (
              <div className="border-b border-warning/30 bg-warning/10 px-4 py-2.5 text-ds-sm text-fg">
                <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-3 sm:px-2 lg:px-4">
                  <div className="flex items-center gap-2">
                    {entitlements.daysRemaining <= 2 ? (
                      <AlertTriangle className="h-4 w-4 shrink-0 text-warning" aria-hidden="true" />
                    ) : (
                      <Clock className="h-4 w-4 shrink-0 text-warning" aria-hidden="true" />
                    )}
                    <span className="text-ds-xs sm:text-ds-sm">
                      {locale === 'en'
                        ? `${entitlements.daysRemaining} day(s) left in your ${entitlements.planName} trial.`
                        : `Còn ${entitlements.daysRemaining} ngày dùng thử gói ${entitlements.planName}.`}
                    </span>
                  </div>
                  <Link
                    to={to('/admin/billing')}
                    className="inline-flex shrink-0 items-center rounded-pill bg-accent-solid px-3 py-1 text-ds-xs font-medium text-accent-solid-fg hover:bg-accent-solid-hover transition-colors"
                  >
                    {locale === 'en' ? 'Upgrade plan' : 'Nâng cấp gói'}
                  </Link>
                </div>
              </div>
            )}

          <div
            className={cn(
              'mx-auto max-w-6xl px-4 py-6 sm:px-6 lg:px-8',
              (user?.role === 'Student' || user?.role === 'Teacher' || user?.role === 'Parent') && 'pb-24 lg:pb-8'
            )}
          >
            {user?.role === 'Parent' ? (
              <ParentChildProvider>
                <Outlet />
              </ParentChildProvider>
            ) : (
              <Outlet />
            )}
          </div>
        </main>
      </div>

      {user?.role === 'Student' && (
        <StudentBottomNav
          upcomingExamsCount={studentBadges?.upcomingExamsCount ?? 0}
          upcomingAssignmentsCount={studentBadges?.upcomingAssignmentsCount ?? 0}
          moreBadgeCount={
            (studentBadges?.unpaidInvoicesCount ?? 0) +
            (notifQuery.data?.unreadCount ?? studentBadges?.unreadNotificationsCount ?? 0)
          }
          onOpenMore={() => setMobileMenuOpen(true)}
        />
      )}

      {user?.role === 'Teacher' && (
        <TeacherBottomNav
          gradingQueueCount={
            (teacherBadges?.pendingGradingCount ?? 0) +
            (teacherBadges?.pendingAppealsCount ?? 0) +
            (teacherBadges?.flaggedAttemptsCount ?? 0)
          }
          moreBadgeCount={
            (teacherBadges?.pendingLeaveRequestsCount ?? 0) +
            (teacherBadges?.openQuestionIssuesCount ?? 0)
          }
          onOpenMore={() => setMobileMenuOpen(true)}
        />
      )}

      {user?.role === 'Parent' && <ParentBottomNav badges={parentBadges} />}
    </div>
  );
}
