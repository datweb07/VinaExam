import { BookOpen, Calendar, Home, MessageSquare, Receipt } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { NavLink } from 'react-router-dom';
import { useLocale } from '../../i18n/useLocale';
import { cn } from '../../lib/cn';
import type { ParentNavBadgesDto } from '../../lib/types';

interface ParentBottomNavProps {
  badges?: ParentNavBadgesDto;
}

export function ParentBottomNav({ badges }: ParentBottomNavProps) {
  const { t } = useTranslation();
  const { to } = useLocale();

  const items = [
    {
      id: 'home',
      label: t('nav.parent.overview'),
      to: to('/parent'),
      icon: <Home className="h-5 w-5" />,
      end: true,
      badge: 0,
    },
    {
      id: 'schedule',
      label: t('nav.parent.schedule'),
      to: to('/parent/schedule'),
      icon: <Calendar className="h-5 w-5" />,
      badge: 0,
    },
    {
      id: 'learning',
      label: t('nav.parent.learning'),
      to: to('/parent/learning'),
      icon: <BookOpen className="h-5 w-5" />,
      badge: 0,
    },
    {
      id: 'contact',
      label: t('nav.parent.contactBook'),
      to: to('/parent/contact-book'),
      icon: <MessageSquare className="h-5 w-5" />,
      badge: (badges?.unacknowledgedContactBookCount ?? 0) + (badges?.unreadMessagesCount ?? 0),
    },
    {
      id: 'invoices',
      label: t('nav.parent.invoices'),
      to: to('/parent/invoices'),
      icon: <Receipt className="h-5 w-5" />,
      badge: badges?.unpaidInvoicesCount ?? 0,
    },
  ];

  return (
    <nav
      aria-label={t('nav.parent.mobileNavAria')}
      className="fixed inset-x-0 bottom-0 z-30 border-t border-border-subtle bg-surface/95 backdrop-blur lg:hidden"
    >
      <div className="grid grid-cols-5">
        {items.map((item) => (
          <NavLink
            key={item.id}
            to={item.to}
            end={item.end}
            className={({ isActive }) =>
              cn(
                'relative flex flex-col items-center justify-center gap-0.5 py-2 text-[11px] font-medium transition-colors',
                isActive ? 'text-accent' : 'text-ink-muted hover:text-ink'
              )
            }
          >
            <span className="relative">
              {item.icon}
              {item.badge > 0 && (
                <span className="absolute -right-2 -top-1 flex h-4 min-w-[16px] items-center justify-center rounded-full bg-danger px-1 text-[10px] font-bold text-danger-fg">
                  {item.badge > 9 ? '9+' : item.badge}
                </span>
              )}
            </span>
            <span className="max-w-full truncate px-1">{item.label}</span>
          </NavLink>
        ))}
      </div>
    </nav>
  );
}
