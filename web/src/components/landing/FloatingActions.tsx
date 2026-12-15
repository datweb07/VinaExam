import { ArrowUp, Mail, MessageCircle } from 'lucide-react';
import { lazy, Suspense, useCallback, useEffect, useRef, useState } from 'react';
import { legalEntity } from '../../config/legalEntity';
import { publicActionsConfig, trackPublicEvent } from '../../config/publicActions';
import { cn } from '../../lib/cn';
import { Tooltip } from '../ui';

const loadContactDialog = () => import('./ContactDialog');
const loadChatWidget = () => import('./ChatWidget');

const ContactDialog = lazy(loadContactDialog);
const ChatWidget = lazy(loadChatWidget);

const CHAT_SEEN_KEY = 'vinaexam_public_chat_seen';

interface FloatingActionsProps {
  isEn: boolean;
  locale: 'vi' | 'en';
  to: (path: string) => string;
}

type ActivePanel = 'none' | 'chat' | 'contact';

function readChatSeen(): boolean {
  try {
    return sessionStorage.getItem(CHAT_SEEN_KEY) === '1';
  } catch {
    return true;
  }
}

function markChatSeen(): void {
  try {
    sessionStorage.setItem(CHAT_SEEN_KEY, '1');
  } catch {
    // Ignore storage errors in restricted browsing modes.
  }
}

/** Monochrome Zalo speech-bubble icon rendered in currentColor (never brand blue). */
function ZaloMonoIcon({ className }: { className?: string }) {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      className={className}
    >
      <path d="M12 3C6.9 3 3 6.5 3 11c0 2.1.9 4.1 2.4 5.5L4.5 21l4.8-1.5c.9.3 1.8.5 2.7.5 5.1 0 9-3.5 9-8s-3.9-9-9-9Z" />
      <path d="M8.8 9h6.4l-6.4 6h6.4" />
    </svg>
  );
}

export function FloatingActions({ isEn, locale, to }: FloatingActionsProps) {
  const [activePanel, setActivePanel] = useState<ActivePanel>('none');
  const [contactPrefill, setContactPrefill] = useState<string>('');
  const [entered, setEntered] = useState(false);
  const [showBackToTop, setShowBackToTop] = useState(false);
  const [scrollProgress, setScrollProgress] = useState(0);
  const [chatHasUnreadDot, setChatHasUnreadDot] = useState<boolean>(() => !readChatSeen());

  const rafRef = useRef<number | null>(null);
  const contactTriggerRef = useRef<HTMLButtonElement | null>(null);

  // Subtle delayed entrance (~900ms) so LCP is never blocked.
  useEffect(() => {
    const prefersReduced = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
    if (prefersReduced) {
      setEntered(true);
      return;
    }
    const timer = window.setTimeout(() => setEntered(true), 900);
    return () => window.clearTimeout(timer);
  }, []);

  // Passive scroll listener throttled with requestAnimationFrame.
  useEffect(() => {
    const updateScroll = () => {
      rafRef.current = null;
      const y = window.scrollY;
      const docHeight = document.documentElement.scrollHeight - window.innerHeight;
      const pct = docHeight > 0 ? Math.min(1, Math.max(0, y / docHeight)) : 0;
      setShowBackToTop((prev) => (prev !== (y > 480) ? y > 480 : prev));
      setScrollProgress((prev) => (Math.abs(prev - pct) >= 0.01 ? pct : prev));
    };

    const onScroll = () => {
      if (rafRef.current === null) {
        rafRef.current = window.requestAnimationFrame(updateScroll);
      }
    };

    updateScroll();
    window.addEventListener('scroll', onScroll, { passive: true });
    return () => {
      window.removeEventListener('scroll', onScroll);
      if (rafRef.current !== null) {
        window.cancelAnimationFrame(rafRef.current);
      }
    };
  }, []);

  const handleBackToTop = useCallback(() => {
    const prefersReduced = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
    window.scrollTo({ top: 0, behavior: prefersReduced ? 'auto' : 'smooth' });
    // Return keyboard focus to top of page once scrolled.
    const focusTarget = document.getElementById('top-anchor') ?? document.body;
    if (focusTarget === document.body && !document.body.hasAttribute('tabindex')) {
      document.body.setAttribute('tabindex', '-1');
    }
    focusTarget.focus({ preventScroll: true });
  }, []);

  const openChat = useCallback(() => {
    markChatSeen();
    setChatHasUnreadDot(false);
    setActivePanel((prev) => (prev === 'chat' ? 'none' : 'chat'));
  }, []);

  const openContact = useCallback((prefill = '') => {
    setContactPrefill(prefill);
    setActivePanel('contact');
  }, []);

  useEffect(() => {
    const onContactRequest = () => openContact();
    window.addEventListener('vinaexam:open-contact', onContactRequest);
    return () => window.removeEventListener('vinaexam:open-contact', onContactRequest);
  }, [openContact]);

  const closeContact = useCallback((open: boolean) => {
    if (!open) {
      setActivePanel('none');
      window.setTimeout(() => contactTriggerRef.current?.focus(), 0);
    }
  }, []);

  // SVG progress ring geometry (radius 20 -> circumference ~125.66)
  const ringCircumference = 2 * Math.PI * 20;
  const ringDashOffset = ringCircumference * (1 - scrollProgress);

  const hasZalo = Boolean(publicActionsConfig.zaloUrl);
  const hideClusterOnMobileChat = activePanel === 'chat';

  return (
    <>
      <div
        role="region"
        aria-label={isEn ? 'Quick actions' : 'Thao tác nhanh'}
        style={{
          bottom: 'calc(1rem + env(safe-area-inset-bottom, 0px))',
        }}
        className={cn(
          'fixed right-4 sm:right-6 z-30 flex flex-col items-end gap-2.5 sm:gap-3',
          hideClusterOnMobileChat && 'hidden sm:flex'
        )}
      >
        {/* 1. Back to top (only visible when scrollY > 480px) */}
        <div
          className={cn(
            'transition-all duration-200',
            showBackToTop
              ? 'opacity-100 scale-100 pointer-events-auto'
              : 'opacity-0 scale-90 pointer-events-none h-0 overflow-hidden'
          )}
        >
          <Tooltip content={isEn ? 'Back to top' : 'Lên đầu trang'} side="left">
            <button
              type="button"
              onClick={handleBackToTop}
              aria-label={isEn ? 'Back to top' : 'Lên đầu trang'}
              tabIndex={showBackToTop ? 0 : -1}
              className="relative flex h-11 w-11 items-center justify-center rounded-full border border-border bg-surface text-fg shadow-popover transition-transform duration-200 hover:-translate-y-0.5 hover:bg-surface-hover"
            >
              <svg
                viewBox="0 0 44 44"
                aria-hidden="true"
                className="pointer-events-none absolute inset-0 h-full w-full -rotate-90"
              >
                <circle
                  cx="22"
                  cy="22"
                  r="20"
                  fill="none"
                  stroke="var(--accent)"
                  strokeWidth="2"
                  strokeOpacity="0.4"
                  strokeDasharray={ringCircumference}
                  strokeDashoffset={ringDashOffset}
                  strokeLinecap="round"
                />
              </svg>
              <ArrowUp className="h-4 w-4" aria-hidden="true" />
            </button>
          </Tooltip>
        </div>

        {/* 2. Contact Form (Web3Forms) */}
        <div
          className={cn(
            'transition-all duration-300',
            entered ? 'opacity-100 translate-y-0' : 'opacity-0 translate-y-3 pointer-events-none'
          )}
          style={{ transitionDelay: entered ? '0ms' : '0ms' }}
        >
          <Tooltip content={isEn ? 'Send a message' : 'Gửi form liên hệ'} side="left">
            <button
              ref={contactTriggerRef}
              type="button"
              onClick={() => openContact('')}
              onMouseEnter={() => void loadContactDialog()}
              onFocus={() => void loadContactDialog()}
              aria-label={isEn ? 'Open contact form' : 'Mở form liên hệ'}
              aria-expanded={activePanel === 'contact'}
              className="flex h-11 w-11 items-center justify-center rounded-full border border-border bg-surface text-fg shadow-popover transition-transform duration-200 hover:-translate-y-0.5 hover:bg-surface-hover"
            >
              <Mail className="h-4 w-4" aria-hidden="true" />
            </button>
          </Tooltip>
        </div>

        {/* 3. Zalo (hidden when VITE_ZALO_URL is empty) */}
        {hasZalo && (
          <div
            className={cn(
              'transition-all duration-300',
              entered ? 'opacity-100 translate-y-0' : 'opacity-0 translate-y-3 pointer-events-none'
            )}
            style={{ transitionDelay: entered ? '60ms' : '0ms' }}
          >
            <Tooltip
              side="left"
              content={
                <div className="text-left leading-snug">
                  <p className="font-medium">{isEn ? 'Chat on Zalo' : 'Nhắn Zalo tư vấn'}</p>
                  <p className="text-[11px] opacity-80">{legalEntity.supportHours}</p>
                </div>
              }
            >
              <a
                href={publicActionsConfig.zaloUrl}
                target="_blank"
                rel="noopener noreferrer"
                onClick={() => trackPublicEvent('contact_zalo_click')}
                aria-label={isEn ? 'Chat via Zalo' : 'Chat qua Zalo'}
                title={isEn ? 'Chat via Zalo' : 'Chat qua Zalo'}
                className="flex h-11 w-11 items-center justify-center rounded-full border border-border bg-surface text-fg shadow-popover transition-transform duration-200 hover:-translate-y-0.5 hover:bg-surface-hover"
              >
                <ZaloMonoIcon className="h-5 w-5" />
              </a>
            </Tooltip>
          </div>
        )}

        {/* 4. AI Chatbot (56px primary ink button, bottom of stack) */}
        <div
          className={cn(
            'transition-all duration-300',
            entered ? 'opacity-100 translate-y-0' : 'opacity-0 translate-y-3 pointer-events-none'
          )}
          style={{ transitionDelay: entered ? '120ms' : '0ms' }}
        >
          <Tooltip content={isEn ? 'VinaExam Assistant' : 'Trợ lý VinaExam'} side="left">
            <button
              type="button"
              onClick={openChat}
              onMouseEnter={() => void loadChatWidget()}
              onFocus={() => void loadChatWidget()}
              aria-label={isEn ? 'Open VinaExam AI assistant' : 'Mở trợ lý AI VinaExam'}
              aria-expanded={activePanel === 'chat'}
              className="relative flex h-14 w-14 items-center justify-center rounded-full bg-primary text-primary-fg shadow-popover transition-transform duration-200 hover:-translate-y-0.5 hover:bg-primary-hover"
            >
              <MessageCircle className="h-6 w-6" aria-hidden="true" />
              {chatHasUnreadDot && (
                <span
                  aria-hidden="true"
                  className="absolute top-1 right-1 h-2.5 w-2.5 rounded-full border-2 border-bg bg-accent-solid"
                />
              )}
            </button>
          </Tooltip>
        </div>
      </div>

      {/* Lazy-loaded Contact Form Dialog */}
      {activePanel === 'contact' && (
        <Suspense fallback={null}>
          <ContactDialog
            open
            onOpenChange={closeContact}
            isEn={isEn}
            locale={locale}
            to={to}
            initialMessage={contactPrefill}
          />
        </Suspense>
      )}

      {/* Lazy-loaded Public AI Chat Widget */}
      {activePanel === 'chat' && (
        <Suspense fallback={null}>
          <ChatWidget
            isEn={isEn}
            locale={locale}
            onClose={() => setActivePanel('none')}
            onOpenContact={(prefill) => openContact(prefill)}
          />
        </Suspense>
      )}
    </>
  );
}
