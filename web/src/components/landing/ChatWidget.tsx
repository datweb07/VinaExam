import axios from 'axios';
import { ExternalLink, Mail, Minus, RotateCcw, Send } from 'lucide-react';
import { Fragment, useEffect, useRef, useState, type KeyboardEvent, type ReactNode } from 'react';
import { LANDING_FACTS } from '../../config/landingFacts';
import { publicActionsConfig } from '../../config/publicActions';
import { api } from '../../lib/api';
import { cn } from '../../lib/cn';
import { Button, IconButton } from '../ui';

const SESSION_STORAGE_KEY = 'vinaexam_public_chat_messages_v1';
const MAX_SESSION_MESSAGES = 20;
const MAX_HISTORY_TO_API = 8;
const MAX_INPUT_CHARS = 500;

interface ChatMessage {
  id: string;
  role: 'user' | 'assistant';
  content: string;
  suggestHumanContact?: boolean;
}

interface ChatWidgetProps {
  isEn: boolean;
  locale: 'vi' | 'en';
  onClose: () => void;
  onOpenContact: (prefill: string) => void;
}

function loadSavedMessages(): ChatMessage[] {
  try {
    const raw = sessionStorage.getItem(SESSION_STORAGE_KEY);
    if (!raw) return [];
    const parsed = JSON.parse(raw) as unknown;
    if (!Array.isArray(parsed)) return [];
    return parsed
      .filter(
        (m): m is ChatMessage =>
          Boolean(m) &&
          typeof m === 'object' &&
          ((m as ChatMessage).role === 'user' || (m as ChatMessage).role === 'assistant') &&
          typeof (m as ChatMessage).content === 'string'
      )
      .slice(-MAX_SESSION_MESSAGES);
  } catch {
    return [];
  }
}

function saveMessages(messages: ChatMessage[]): void {
  try {
    sessionStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify(messages.slice(-MAX_SESSION_MESSAGES)));
  } catch {
    // Ignore storage failures in private browsing.
  }
}

/**
 * Lightweight, safe markdown renderer (paragraphs, bullet lists, **bold**, and [text](url) links).
 * Renders pure React elements — never uses dangerouslySetInnerHTML.
 */
function renderInline(text: string): ReactNode[] {
  const tokens: ReactNode[] = [];
  const pattern = /(\*\*[^*]+\*\*|\[[^\]]+\]\((https?:\/\/[^\s)]+|\/[^\s)]*)\))/g;
  let lastIndex = 0;
  let match: RegExpExecArray | null;
  let key = 0;

  while ((match = pattern.exec(text)) !== null) {
    if (match.index > lastIndex) {
      tokens.push(<Fragment key={key++}>{text.slice(lastIndex, match.index)}</Fragment>);
    }
    const token = match[0];
    if (token.startsWith('**') && token.endsWith('**')) {
      tokens.push(
        <strong key={key++} className="font-semibold text-fg">
          {token.slice(2, -2)}
        </strong>
      );
    } else {
      const linkMatch = token.match(/^\[([^\]]+)\]\(([^)]+)\)$/);
      if (linkMatch) {
        const [, label, href] = linkMatch;
        const isExternal = /^https?:\/\//i.test(href);
        tokens.push(
          <a
            key={key++}
            href={href}
            target={isExternal ? '_blank' : undefined}
            rel={isExternal ? 'noopener noreferrer' : undefined}
            className="underline text-accent hover:text-accent-hover"
          >
            {label}
          </a>
        );
      } else {
        tokens.push(<Fragment key={key++}>{token}</Fragment>);
      }
    }
    lastIndex = pattern.lastIndex;
  }

  if (lastIndex < text.length) {
    tokens.push(<Fragment key={key++}>{text.slice(lastIndex)}</Fragment>);
  }

  return tokens;
}

function renderSafeMarkdown(content: string): ReactNode {
  const blocks = content.trim().split(/\n{2,}/);
  return (
    <div className="space-y-2">
      {blocks.map((block, idx) => {
        const lines = block.split('\n').map((l) => l.trim()).filter(Boolean);
        const isBulletList = lines.length > 0 && lines.every((l) => /^[-*•]\s+/.test(l));
        if (isBulletList) {
          return (
            <ul key={idx} className="list-disc pl-4 space-y-1">
              {lines.map((line, li) => (
                <li key={li}>{renderInline(line.replace(/^[-*•]\s+/, ''))}</li>
              ))}
            </ul>
          );
        }
        return (
          <p key={idx} className="leading-relaxed whitespace-pre-line">
            {renderInline(block)}
          </p>
        );
      })}
    </div>
  );
}

export default function ChatWidget({ isEn, locale, onClose, onOpenContact }: ChatWidgetProps) {
  const [messages, setMessages] = useState<ChatMessage[]>(() => loadSavedMessages());
  const [input, setInput] = useState('');
  const [loading, setLoading] = useState(false);
  const [serviceUnavailable, setServiceUnavailable] = useState(false);

  const listEndRef = useRef<HTMLDivElement | null>(null);
  const inputRef = useRef<HTMLTextAreaElement | null>(null);

  useEffect(() => {
    saveMessages(messages);
  }, [messages]);

  useEffect(() => {
    listEndRef.current?.scrollIntoView({ behavior: 'smooth' });
  }, [messages, loading]);

  useEffect(() => {
    const onKeyDown = (e: globalThis.KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [onClose]);

  const quickPrompts = isEn
    ? [
        {
          label: `How does the ${LANDING_FACTS.trialDays}-day free trial work?`,
          staticAnswer: `Every approved center gets ${LANDING_FACTS.trialDays} days of full access to Exams, Classes, and Tuition tools with no credit card required.`,
        },
        {
          label: 'Plans and pricing',
          staticAnswer: 'VinaExam offers 3 tiers: Free (7-day trial, up to 50 users), Pro (up to 500 users), and Max (up to 5,000 users with AI teaching tools). Yearly billing saves 20%.',
        },
        {
          label: 'How does VietQR payment work?',
          staticAnswer: 'Select a plan in Admin billing to get a VietQR code and transfer reference. Bank transfers in VND are matched automatically with no stored card.',
        },
        {
          label: 'Speak with a consultant',
          staticAnswer: 'You can reach our team directly via Zalo or the Contact Form below during business hours.',
        },
      ]
    : [
        {
          label: `Dùng thử ${LANDING_FACTS.trialDays} ngày hoạt động thế nào?`,
          staticAnswer: `Mỗi trung tâm được duyệt sẽ nhận ${LANDING_FACTS.trialDays} ngày dùng đầy đủ tính năng thi trực tuyến, quản lý lớp học và học phí mà không cần thẻ thanh toán.`,
        },
        {
          label: 'Các gói và giá',
          staticAnswer: 'VinaExam có 3 gói: Free (dùng thử 7 ngày, tối đa 50 tài khoản), Pro (tối đa 500 tài khoản) và Max (tối đa 5.000 tài khoản kèm trợ lý AI). Thanh toán năm tiết kiệm 20%.',
        },
        {
          label: 'Thanh toán VietQR ra sao?',
          staticAnswer: 'Quản trị viên chọn gói trong mục Thanh toán để nhận mã VietQR và nội dung chuyển khoản riêng. Giao dịch VND được đối soát tự động, không lưu thẻ.',
        },
        {
          label: 'Gặp người tư vấn',
          staticAnswer: 'Bạn có thể nhắn trực tiếp qua Zalo hoặc gửi Form liên hệ bên dưới để đội ngũ tư vấn phản hồi trong giờ làm việc.',
        },
      ];

  const handleReset = () => {
    setMessages([]);
    setServiceUnavailable(false);
    setInput('');
    saveMessages([]);
    inputRef.current?.focus();
  };

  const getLastUserText = (): string => {
    for (let i = messages.length - 1; i >= 0; i--) {
      if (messages[i].role === 'user') return messages[i].content;
    }
    return '';
  };

  const appendAssistant = (content: string, suggestHumanContact = false) => {
    const nextMsg: ChatMessage = {
      id: `a-${Date.now()}`,
      role: 'assistant',
      content,
      suggestHumanContact,
    };
    setMessages((prev) => [...prev, nextMsg].slice(-MAX_SESSION_MESSAGES));
  };

  const sendMessage = async (rawText: string) => {
    const trimmed = rawText.trim().slice(0, MAX_INPUT_CHARS);
    if (!trimmed || loading) return;

    const userMsg: ChatMessage = {
      id: `u-${Date.now()}`,
      role: 'user',
      content: trimmed,
    };

    const nextHistory = [...messages, userMsg].slice(-MAX_SESSION_MESSAGES);
    setMessages(nextHistory);
    setInput('');

    // If the user explicitly clicked "Speak with a consultant", answer immediately with escalation actions.
    if (trimmed === quickPrompts[3].label) {
      appendAssistant(quickPrompts[3].staticAnswer, true);
      return;
    }

    // If AI service is currently unavailable, answer matching static FAQ prompts gracefully.
    if (serviceUnavailable) {
      const matchedFaq = quickPrompts.find((q) => q.label === trimmed);
      appendAssistant(
        matchedFaq
          ? matchedFaq.staticAnswer
          : isEn
            ? 'The AI assistant is temporarily unavailable. You can check the quick FAQs above or contact our team via Zalo or the Contact Form.'
            : 'Trợ lý AI hiện tạm gián đoạn. Bạn có thể xem nhanh các câu hỏi gợi ý hoặc liên hệ trực tiếp qua Zalo / Form bên dưới.',
        true
      );
      return;
    }

    setLoading(true);
    try {
      const payloadMessages = nextHistory.slice(-MAX_HISTORY_TO_API).map((m) => ({
        role: m.role,
        content: m.content,
      }));

      const res = await api.post<{ reply: string; suggestHumanContact: boolean }>(
        '/public/assistant/chat',
        {
          messages: payloadMessages,
          locale,
        }
      );

      appendAssistant(res.data.reply, res.data.suggestHumanContact);
    } catch (err) {
      const status = axios.isAxiosError(err) ? err.response?.status : undefined;
      if (status === 429) {
        appendAssistant(
          isEn
            ? 'You are sending messages a bit too quickly. Please try again in a few minutes.'
            : 'Bạn gửi hơi nhanh, thử lại sau ít phút.',
          true
        );
      } else {
        setServiceUnavailable(true);
        const matchedFaq = quickPrompts.find((q) => q.label === trimmed);
        appendAssistant(
          matchedFaq
            ? matchedFaq.staticAnswer
            : isEn
              ? 'The AI assistant is temporarily unavailable right now. You can use the quick FAQ topics below or reach our team via Zalo / Contact Form.'
              : 'Trợ lý AI tạm thời chưa kết nối được. Bạn vẫn có thể bấm các câu hỏi nhanh bên dưới hoặc liên hệ qua Zalo / Form.',
          true
        );
      }
    } finally {
      setLoading(false);
    }
  };

  const handleKeyDown = (e: KeyboardEvent<HTMLTextAreaElement>) => {
    if (e.key === 'Enter' && !e.shiftKey) {
      e.preventDefault();
      void sendMessage(input);
    }
  };

  const showQuickPrompts = messages.length === 0 || serviceUnavailable;
  const reachedSessionCap = messages.length >= MAX_SESSION_MESSAGES;

  return (
    <section
      role="dialog"
      aria-label={isEn ? 'VinaExam Assistant' : 'Trợ lý VinaExam'}
      className={cn(
        'fixed z-40 flex flex-col border border-border bg-bg shadow-dialog overflow-hidden',
        // Mobile: bottom sheet (~85% height)
        'inset-x-0 bottom-0 h-[85dvh] rounded-t-card',
        // Desktop: 380x560 anchored bottom-right
        'sm:inset-x-auto sm:right-6 sm:bottom-24 sm:h-[560px] sm:w-[380px] sm:rounded-card'
      )}
    >
      {/* Header */}
      <div className="flex items-start justify-between gap-3 border-b border-border bg-surface px-4 py-3">
        <div className="min-w-0">
          <h2 className="text-ds-sm font-semibold text-fg">
            {isEn ? 'VinaExam Assistant' : 'Trợ lý VinaExam'}
          </h2>
          <p className="text-[11px] text-fg-secondary truncate">
            {isEn
              ? 'Answers about features, plans, and free trial'
              : 'Trả lời về tính năng, gói dịch vụ, cách dùng thử'}
          </p>
        </div>
        <div className="flex items-center gap-1 shrink-0">
          <IconButton
            aria-label={isEn ? 'Reset conversation' : 'Làm mới hội thoại'}
            size="sm"
            onClick={handleReset}
          >
            <RotateCcw className="h-3.5 w-3.5" aria-hidden="true" />
          </IconButton>
          <IconButton
            aria-label={isEn ? 'Minimize chat' : 'Thu nhỏ khung chat'}
            size="sm"
            onClick={onClose}
          >
            <Minus className="h-4 w-4" aria-hidden="true" />
          </IconButton>
        </div>
      </div>

      {/* Messages area */}
      <div
        aria-live="polite"
        className="flex-1 overflow-y-auto px-4 py-4 space-y-3 text-ds-xs"
      >
        {/* Welcome bubble */}
        <div className="max-w-[88%] rounded-card border border-border bg-surface px-3.5 py-2.5 text-fg leading-relaxed">
          {isEn
            ? 'Hello! I can help with VinaExam features, plans, 7-day free trial, and VietQR billing. What would you like to know?'
            : 'Xin chào! Tôi có thể hỗ trợ về tính năng, bảng giá, dùng thử 7 ngày và thanh toán VietQR của VinaExam. Bạn cần tìm hiểu nội dung nào?'}
        </div>

        {/* Conversation history */}
        {messages.map((msg) => (
          <div
            key={msg.id}
            className={cn(
              'flex flex-col gap-2',
              msg.role === 'user' ? 'items-end' : 'items-start'
            )}
          >
            <div
              className={cn(
                'max-w-[88%] rounded-card px-3.5 py-2.5',
                msg.role === 'user'
                  ? 'bg-primary text-primary-fg'
                  : 'border border-border bg-surface text-fg'
              )}
            >
              {msg.role === 'assistant' ? (
                renderSafeMarkdown(msg.content)
              ) : (
                <p className="leading-relaxed whitespace-pre-line">{msg.content}</p>
              )}
            </div>

            {msg.role === 'assistant' && msg.suggestHumanContact && (
              <div className="flex flex-wrap items-center gap-2">
                {publicActionsConfig.zaloUrl && (
                  <a
                    href={publicActionsConfig.zaloUrl}
                    target="_blank"
                    rel="noopener noreferrer"
                  >
                    <Button
                      size="sm"
                      variant="secondary"
                      rightIcon={<ExternalLink className="h-3 w-3" />}
                    >
                      {isEn ? 'Chat on Zalo' : 'Nhắn Zalo'}
                    </Button>
                  </a>
                )}
                <Button
                  size="sm"
                  variant="secondary"
                  leftIcon={<Mail className="h-3 w-3" />}
                  onClick={() => onOpenContact(getLastUserText())}
                >
                  {isEn ? 'Contact form' : 'Gửi form liên hệ'}
                </Button>
              </div>
            )}
          </div>
        ))}

        {/* Typing indicator (3 subtle dots) */}
        {loading && (
          <div
            aria-label={isEn ? 'Assistant is replying' : 'Trợ lý đang trả lời'}
            className="inline-flex items-center gap-1.5 rounded-card border border-border bg-surface px-3.5 py-2.5"
          >
            <span className="h-1.5 w-1.5 rounded-full bg-fg-secondary animate-bounce [animation-delay:-0.2s]" />
            <span className="h-1.5 w-1.5 rounded-full bg-fg-secondary animate-bounce [animation-delay:-0.1s]" />
            <span className="h-1.5 w-1.5 rounded-full bg-fg-secondary animate-bounce" />
          </div>
        )}

        {/* Quick prompt chips */}
        {showQuickPrompts && !loading && (
          <div className="flex flex-wrap gap-1.5 pt-1">
            {quickPrompts.map((q) => (
              <button
                key={q.label}
                type="button"
                onClick={() => void sendMessage(q.label)}
                className="rounded-pill border border-border bg-bg px-3 py-1.5 text-left text-ds-xs text-fg hover:border-accent hover:bg-surface transition-colors"
              >
                {q.label}
              </button>
            ))}
          </div>
        )}

        <div ref={listEndRef} />
      </div>

      {/* Input & Disclaimer Footer */}
      <div className="border-t border-border bg-bg px-3.5 py-2.5 space-y-2">
        {reachedSessionCap ? (
          <div className="flex items-center justify-between gap-2 text-ds-xs text-fg-secondary">
            <span>
              {isEn
                ? 'Session limit reached (20 messages).'
                : 'Đã đạt giới hạn 20 tin nhắn trong phiên này.'}
            </span>
            <Button size="sm" variant="secondary" onClick={handleReset}>
              {isEn ? 'New chat' : 'Hội thoại mới'}
            </Button>
          </div>
        ) : (
          <div className="flex items-end gap-2">
            <div className="relative flex-1">
              <label htmlFor="public-chat-input" className="sr-only">
                {isEn ? 'Type your question' : 'Nhập câu hỏi của bạn'}
              </label>
              <textarea
                ref={inputRef}
                id="public-chat-input"
                rows={1}
                maxLength={MAX_INPUT_CHARS}
                value={input}
                onChange={(e) => setInput(e.target.value)}
                onKeyDown={handleKeyDown}
                placeholder={
                  isEn ? 'Ask about VinaExam...' : 'Hỏi về tính năng, bảng giá...'
                }
                className="max-h-24 w-full resize-none rounded-control border border-border-strong bg-bg px-3 py-2 text-ds-xs text-fg placeholder:text-fg-disabled"
              />
            </div>
            <IconButton
              aria-label={isEn ? 'Send message' : 'Gửi tin nhắn'}
              variant="bordered"
              size="md"
              disabled={loading || !input.trim()}
              onClick={() => void sendMessage(input)}
              className="shrink-0 bg-primary text-primary-fg border-transparent hover:bg-primary-hover hover:text-primary-fg"
            >
              <Send className="h-4 w-4" aria-hidden="true" />
            </IconButton>
          </div>
        )}

        <div className="flex items-center justify-between gap-2 text-[10px] text-fg-secondary leading-snug">
          <span>
            {isEn
              ? 'AI may make mistakes. Do not enter passwords or payment info.'
              : 'Trợ lý AI có thể nhầm. Vui lòng không nhập mật khẩu hay thông tin thanh toán.'}
          </span>
          {!reachedSessionCap && (
            <span className="shrink-0 tabular-nums">
              {input.length}/{MAX_INPUT_CHARS}
            </span>
          )}
        </div>
      </div>
    </section>
  );
}
