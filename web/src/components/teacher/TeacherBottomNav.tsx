import { BookOpen, ClipboardCheck, ClipboardEdit, LayoutDashboard, Menu } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { NavLink } from 'react-router-dom';
import { useLocale } from '../../i18n/useLocale';
import { cn } from '../../lib/cn';

interface TeacherBottomNavProps {
  gradingQueueCount: number;
  moreBadgeCount: number;
  onOpenMore: () => void;
}

export function TeacherBottomNav({
  gradingQueueCount,
  moreBadgeCount,
  onOpenMore,
}: TeacherBottomNavProps) {
  const { t } = useTranslation();
  const { to } = useLocale();

  const items = [
    {
      id: 'today',
      label: t('nav.teacherBottom.today'),
      to: to('/teacher'),
      icon: LayoutDashboard,
      end: true,
      badge: 0,
    },
    {
      id: 'classes',
      label: t('nav.teacherBottom.classes'),
      to: to('/classes/workspace'),
      icon: BookOpen,
      end: false,
      badge: 0,
    },
    {
      id: 'grading',
      label: t('nav.teacherBottom.grading'),
      to: to('/teacher/grading'),
      icon: ClipboardEdit,
      end: false,
      badge: gradingQueueCount,
    },
    {
      id: 'exams',
      label: t('nav.teacherBottom.exams'),
      to: to('/teacher/exams'),
      icon: ClipboardCheck,
      end: false,
      badge: 0,
    },
  ];

  return (
    <nav
      aria-label={t('nav.teacherMobileNavigation')}
      className="fixed inset-x-0 bottom-0 z-30 border-t border-border bg-bg/95 backdrop-blur-sm lg:hidden print:hidden pb-[env(safe-area-inset-bottom)]"
    >
      <div className="grid grid-cols-5 h-16">
        {items.map((item) => {
          const Icon = item.icon;
          return (
            <NavLink
              key={item.id}
              to={item.to}
              end={item.end}
              className={({ isActive }) =>
                cn(
                  'relative flex flex-col items-center justify-center gap-0.5 px-1 text-[11px] font-medium transition-colors',
                  isActive ? 'text-accent font-semibold' : 'text-fg-secondary hover:text-fg'
                )
              }
            >
              <span className="relative">
                <Icon className="h-5 w-5" aria-hidden="true" />
                {item.badge > 0 && (
                  <span className="absolute -right-2 -top-1 flex h-4 min-w-[16px] items-center justify-center rounded-full bg-danger px-1 text-[10px] font-bold text-danger-fg tabular-nums">
                    {item.badge > 9 ? '9+' : item.badge}
                  </span>
                )}
              </span>
              <span className="truncate max-w-full">{item.label}</span>
            </NavLink>
          );
        })}

        <button
          type="button"
          onClick={onOpenMore}
          aria-label={t('nav.teacherBottom.more')}
          className="relative flex flex-col items-center justify-center gap-0.5 px-1 text-[11px] font-medium text-fg-secondary hover:text-fg transition-colors"
        >
          <span className="relative">
            <Menu className="h-5 w-5" aria-hidden="true" />
            {moreBadgeCount > 0 && (
              <span className="absolute -right-2 -top-1 flex h-4 min-w-[16px] items-center justify-center rounded-full bg-danger px-1 text-[10px] font-bold text-danger-fg tabular-nums">
                {moreBadgeCount > 9 ? '9+' : moreBadgeCount}
              </span>
            )}
          </span>
          <span className="truncate max-w-full">{t('nav.teacherBottom.more')}</span>
        </button>
      </div>
    </nav>
  );
}
