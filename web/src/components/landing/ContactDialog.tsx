import { AlertCircle, CheckCircle2, ExternalLink } from 'lucide-react';
import { useEffect, useRef, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { legalEntity } from '../../config/legalEntity';
import { publicActionsConfig, trackPublicEvent } from '../../config/publicActions';
import { cn } from '../../lib/cn';
import { Button, Dialog } from '../ui';

const COOLDOWN_KEY = 'vinaexam_contact_last_submit';
const COOLDOWN_MS = 60_000;
const MIN_OPEN_MS = 3_000;

let warnedMissingKey = false;

interface ContactDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  isEn: boolean;
  locale: 'vi' | 'en';
  to: (path: string) => string;
  initialMessage?: string;
}

type TopicValue = 'trial' | 'pricing' | 'support' | 'partnership';
type SubmitState = 'idle' | 'submitting' | 'success' | 'error';

interface FieldErrors {
  name?: string;
  contact?: string;
  email?: string;
  phone?: string;
  message?: string;
  consent?: string;
}

function isValidEmail(value: string): boolean {
  return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value);
}

function isValidVnPhone(value: string): boolean {
  const cleaned = value.replace(/[\s.-]/g, '');
  return /^(0\d{9}|\+84\d{9})$/.test(cleaned);
}

function readCooldownRemainingSec(): number {
  try {
    const raw = localStorage.getItem(COOLDOWN_KEY);
    if (!raw) return 0;
    const diff = Date.now() - Number(raw);
    if (!Number.isFinite(diff) || diff >= COOLDOWN_MS) return 0;
    return Math.ceil((COOLDOWN_MS - diff) / 1000);
  } catch {
    return 0;
  }
}

function writeCooldownNow(): void {
  try {
    localStorage.setItem(COOLDOWN_KEY, String(Date.now()));
  } catch {
    // Ignore storage errors in restricted browsing modes.
  }
}

export default function ContactDialog({
  open,
  onOpenChange,
  isEn,
  locale,
  to,
  initialMessage = '',
}: ContactDialogProps) {
  const openedAtRef = useRef<number>(Date.now());
  const nameRef = useRef<HTMLInputElement | null>(null);
  const emailRef = useRef<HTMLInputElement | null>(null);
  const phoneRef = useRef<HTMLInputElement | null>(null);
  const messageRef = useRef<HTMLTextAreaElement | null>(null);
  const consentRef = useRef<HTMLInputElement | null>(null);

  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('');
  const [organization, setOrganization] = useState('');
  const [topic, setTopic] = useState<TopicValue>('trial');
  const [message, setMessage] = useState(initialMessage);
  const [consent, setConsent] = useState(false);
  const [botcheck, setBotcheck] = useState(false);

  const [errors, setErrors] = useState<FieldErrors>({});
  const [status, setStatus] = useState<SubmitState>('idle');
  const [serverError, setServerError] = useState<string>('');
  const [suggestAltChannels, setSuggestAltChannels] = useState(false);

  useEffect(() => {
    if (open) {
      openedAtRef.current = Date.now();
      if (initialMessage) {
        setMessage(initialMessage.slice(0, 1000));
      }
    }
  }, [open, initialMessage]);

  const topics: Array<{ value: TopicValue; labelVi: string; labelEn: string }> = [
    { value: 'trial', labelVi: 'Dùng thử & tư vấn', labelEn: 'Free trial & consultation' },
    { value: 'pricing', labelVi: 'Báo giá', labelEn: 'Pricing & plans' },
    { value: 'support', labelVi: 'Hỗ trợ kỹ thuật', labelEn: 'Technical support' },
    { value: 'partnership', labelVi: 'Hợp tác khác', labelEn: 'Partnership & other' },
  ];

  const validate = (): FieldErrors => {
    const next: FieldErrors = {};
    const trimmedName = name.trim();
    const trimmedEmail = email.trim();
    const trimmedPhone = phone.trim();
    const trimmedMessage = message.trim();

    if (trimmedName.length < 2 || trimmedName.length > 80) {
      next.name = isEn
        ? 'Please enter your name (2–80 characters).'
        : 'Vui lòng nhập họ và tên (2–80 ký tự).';
    }

    if (!trimmedEmail && !trimmedPhone) {
      next.contact = isEn
        ? 'Please provide either an email address or a phone number.'
        : 'Vui lòng nhập ít nhất Email hoặc Số điện thoại.';
    } else {
      if (trimmedEmail && !isValidEmail(trimmedEmail)) {
        next.email = isEn ? 'Invalid email address.' : 'Địa chỉ email không hợp lệ.';
      }
      if (trimmedPhone && !isValidVnPhone(trimmedPhone)) {
        next.phone = isEn
          ? 'Enter a valid 10-digit Vietnam phone number (starting with 0 or +84).'
          : 'Nhập số điện thoại Việt Nam hợp lệ (10 số, bắt đầu bằng 0 hoặc +84).';
      }
    }

    if (trimmedMessage.length < 10 || trimmedMessage.length > 1000) {
      next.message = isEn
        ? 'Please write between 10 and 1,000 characters.'
        : 'Nội dung cần từ 10 đến 1.000 ký tự.';
    }

    if (!consent) {
      next.consent = isEn
        ? 'Please agree to personal data processing before submitting.'
        : 'Vui lòng đồng ý xử lý dữ liệu cá nhân trước khi gửi.';
    }

    return next;
  };

  const focusFirstError = (fieldErrors: FieldErrors) => {
    if (fieldErrors.name) nameRef.current?.focus();
    else if (fieldErrors.email || fieldErrors.contact) emailRef.current?.focus();
    else if (fieldErrors.phone) phoneRef.current?.focus();
    else if (fieldErrors.message) messageRef.current?.focus();
    else if (fieldErrors.consent) consentRef.current?.focus();
  };

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (status === 'submitting') return;

    // Honeypot triggered -> silently ignore.
    if (botcheck) {
      setStatus('success');
      return;
    }

    const fieldErrors = validate();
    setErrors(fieldErrors);
    if (Object.keys(fieldErrors).length > 0) {
      focusFirstError(fieldErrors);
      return;
    }

    // Anti-spam: minimum open time
    if (Date.now() - openedAtRef.current < MIN_OPEN_MS) {
      setStatus('error');
      setSuggestAltChannels(false);
      setServerError(
        isEn
          ? 'Please take a moment before submitting your request.'
          : 'Vui lòng đợi vài giây rồi bấm gửi lại.'
      );
      return;
    }

    // Anti-spam: 60s cooldown
    const remainingSec = readCooldownRemainingSec();
    if (remainingSec > 0) {
      setStatus('error');
      setSuggestAltChannels(false);
      setServerError(
        isEn
          ? `You just sent a message. Please wait ${remainingSec} seconds before sending another.`
          : `Bạn vừa gửi liên hệ. Vui lòng đợi ${remainingSec} giây trước khi gửi tiếp.`
      );
      return;
    }

    const accessKey = publicActionsConfig.web3FormsAccessKey;
    if (!accessKey) {
      if (import.meta.env.DEV && !warnedMissingKey) {
        warnedMissingKey = true;
        console.warn('[VinaExam] VITE_WEB3FORMS_ACCESS_KEY is not configured in web/.env.');
      }
      setStatus('error');
      setSuggestAltChannels(true);
      setServerError(
        isEn
          ? 'The contact form is temporarily unavailable. Please reach us via Zalo or email below.'
          : 'Biểu mẫu liên hệ hiện chưa sẵn sàng. Bạn có thể nhắn qua Zalo hoặc email bên dưới.'
      );
      return;
    }

    setStatus('submitting');
    setServerError('');
    setSuggestAltChannels(false);

    const topicItem = topics.find((t) => t.value === topic) ?? topics[0];
    const topicLabel = isEn ? topicItem.labelEn : topicItem.labelVi;

    try {
      const response = await fetch('https://api.web3forms.com/submit', {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          Accept: 'application/json',
        },
        body: JSON.stringify({
          access_key: accessKey,
          subject: `[VinaExam] Liên hệ mới - ${topicLabel} - ${name.trim()}`,
          from_name: 'VinaExam Landing',
          name: name.trim(),
          email: email.trim() || undefined,
          phone: phone.trim() || undefined,
          organization: organization.trim() || undefined,
          topic: topicLabel,
          message: message.trim(),
          page_url: window.location.href,
          locale,
          botcheck: false,
        }),
      });

      if (response.status === 429) {
        setStatus('error');
        setSuggestAltChannels(true);
        setServerError(
          isEn
            ? 'The form service is temporarily busy. Please contact us via Zalo or email.'
            : 'Hệ thống tiếp nhận đang bận hoặc đạt giới hạn tạm thời. Vui lòng liên hệ qua Zalo hoặc email.'
        );
        return;
      }

      const data = (await response.json().catch(() => null)) as { success?: boolean } | null;
      if (!response.ok || !data?.success) {
        setStatus('error');
        setSuggestAltChannels(true);
        setServerError(
          isEn
            ? 'Could not send your message right now. Please try again or reach us via Zalo/email.'
            : 'Chưa gửi được thông tin lúc này. Bạn hãy thử lại hoặc liên hệ qua Zalo/email.'
        );
        return;
      }

      writeCooldownNow();
      trackPublicEvent('contact_form_submit');
      setStatus('success');
    } catch {
      setStatus('error');
      setSuggestAltChannels(true);
      setServerError(
        isEn
          ? 'Network error while sending. Your message is kept below so you can retry.'
          : 'Lỗi kết nối mạng khi gửi. Nội dung của bạn vẫn được giữ nguyên để thử lại.'
      );
    }
  };

  return (
    <Dialog
      open={open}
      onOpenChange={onOpenChange}
      size="md"
      title={isEn ? 'Contact VinaExam' : 'Liên hệ tư vấn VinaExam'}
      description={
        status === 'success'
          ? undefined
          : isEn
            ? `Send us a question — we reply during business hours (${legalEntity.supportHours}).`
            : `Để lại thông tin, đội ngũ VinaExam phản hồi trong giờ làm việc (${legalEntity.supportHours}).`
      }
    >
      <div aria-live="polite">
        {status === 'success' ? (
          <div className="space-y-5 py-2">
            <div className="flex items-start gap-3 rounded-card border border-success bg-success-bg p-4 text-success">
              <CheckCircle2 className="h-5 w-5 shrink-0 mt-0.5" aria-hidden="true" />
              <div className="space-y-1">
                <p className="text-ds-sm font-semibold">
                  {isEn ? 'Message received' : 'Đã nhận thông tin'}
                </p>
                <p className="text-ds-xs text-fg leading-relaxed">
                  {isEn
                    ? 'Thank you for reaching out. We will respond during business hours.'
                    : 'Đã nhận thông tin, chúng tôi phản hồi trong giờ làm việc.'}
                </p>
              </div>
            </div>

            <div className="flex flex-wrap items-center justify-end gap-2">
              {publicActionsConfig.zaloUrl && (
                <a
                  href={publicActionsConfig.zaloUrl}
                  target="_blank"
                  rel="noopener noreferrer"
                >
                  <Button variant="secondary" rightIcon={<ExternalLink className="h-3.5 w-3.5" />}>
                    {isEn ? 'Chat on Zalo' : 'Nhắn Zalo'}
                  </Button>
                </a>
              )}
              <Button variant="primary" onClick={() => onOpenChange(false)}>
                {isEn ? 'Close' : 'Đóng'}
              </Button>
            </div>
          </div>
        ) : (
          <form onSubmit={handleSubmit} noValidate className="space-y-4">
            {/* Web3Forms honeypot field */}
            <input
              type="checkbox"
              name="botcheck"
              checked={botcheck}
              onChange={(e) => setBotcheck(e.target.checked)}
              className="hidden"
              tabIndex={-1}
              autoComplete="off"
              aria-hidden="true"
            />

            {status === 'error' && serverError && (
              <div
                role="alert"
                className="rounded-control border border-danger bg-danger-bg p-3 text-ds-xs text-danger space-y-2"
              >
                <div className="flex items-start gap-2">
                  <AlertCircle className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
                  <p className="text-fg leading-relaxed">{serverError}</p>
                </div>
                {suggestAltChannels && (
                  <div className="flex flex-wrap items-center gap-3 pl-6 text-ds-xs">
                    <a
                      href={`mailto:${legalEntity.email}`}
                      className="font-medium text-accent hover:underline"
                    >
                      {legalEntity.email}
                    </a>
                    {publicActionsConfig.zaloUrl && (
                      <a
                        href={publicActionsConfig.zaloUrl}
                        target="_blank"
                        rel="noopener noreferrer"
                        className="font-medium text-accent hover:underline"
                      >
                        {isEn ? 'Chat on Zalo' : 'Nhắn Zalo'}
                      </a>
                    )}
                  </div>
                )}
              </div>
            )}

            {/* Full Name */}
            <div className="space-y-1">
              <label htmlFor="contact-name" className="block text-ds-xs font-medium text-fg">
                {isEn ? 'Full name' : 'Họ và tên'} <span className="text-danger">*</span>
              </label>
              <input
                ref={nameRef}
                id="contact-name"
                type="text"
                required
                maxLength={80}
                value={name}
                onChange={(e) => setName(e.target.value)}
                aria-invalid={Boolean(errors.name)}
                aria-describedby={errors.name ? 'contact-name-error' : undefined}
                placeholder={isEn ? 'Nguyen Van A' : 'Nguyễn Văn A'}
                className={cn(
                  'h-10 w-full rounded-control border bg-bg px-3 text-ds-sm text-fg placeholder:text-fg-disabled',
                  errors.name ? 'border-danger' : 'border-border-strong'
                )}
              />
              {errors.name && (
                <p id="contact-name-error" className="text-ds-xs text-danger">
                  {errors.name}
                </p>
              )}
            </div>

            {/* Email + Phone (at least one required) */}
            <div className="grid gap-3 sm:grid-cols-2">
              <div className="space-y-1">
                <label htmlFor="contact-email" className="block text-ds-xs font-medium text-fg">
                  Email <span className="text-fg-secondary font-normal">({isEn ? 'or Phone' : 'hoặc SĐT'})</span>
                </label>
                <input
                  ref={emailRef}
                  id="contact-email"
                  type="email"
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  aria-invalid={Boolean(errors.email || errors.contact)}
                  aria-describedby={
                    errors.email ? 'contact-email-error' : errors.contact ? 'contact-either-error' : undefined
                  }
                  placeholder="name@center.edu.vn"
                  className={cn(
                    'h-10 w-full rounded-control border bg-bg px-3 text-ds-sm text-fg placeholder:text-fg-disabled',
                    errors.email || errors.contact ? 'border-danger' : 'border-border-strong'
                  )}
                />
                {errors.email && (
                  <p id="contact-email-error" className="text-ds-xs text-danger">
                    {errors.email}
                  </p>
                )}
              </div>

              <div className="space-y-1">
                <label htmlFor="contact-phone" className="block text-ds-xs font-medium text-fg">
                  {isEn ? 'Phone number' : 'Số điện thoại'}
                </label>
                <input
                  ref={phoneRef}
                  id="contact-phone"
                  type="tel"
                  inputMode="tel"
                  value={phone}
                  onChange={(e) => setPhone(e.target.value)}
                  aria-invalid={Boolean(errors.phone || errors.contact)}
                  aria-describedby={
                    errors.phone ? 'contact-phone-error' : errors.contact ? 'contact-either-error' : undefined
                  }
                  placeholder="0901234567"
                  className={cn(
                    'h-10 w-full rounded-control border bg-bg px-3 text-ds-sm text-fg placeholder:text-fg-disabled',
                    errors.phone || errors.contact ? 'border-danger' : 'border-border-strong'
                  )}
                />
                {errors.phone && (
                  <p id="contact-phone-error" className="text-ds-xs text-danger">
                    {errors.phone}
                  </p>
                )}
              </div>
            </div>
            {errors.contact && (
              <p id="contact-either-error" className="-mt-2 text-ds-xs text-danger">
                {errors.contact}
              </p>
            )}

            {/* Organization + Topic */}
            <div className="grid gap-3 sm:grid-cols-2">
              <div className="space-y-1">
                <label htmlFor="contact-org" className="block text-ds-xs font-medium text-fg">
                  {isEn ? 'Center / School' : 'Tên trung tâm / đơn vị'}{' '}
                  <span className="text-fg-secondary font-normal">({isEn ? 'optional' : 'tuỳ chọn'})</span>
                </label>
                <input
                  id="contact-org"
                  type="text"
                  maxLength={120}
                  value={organization}
                  onChange={(e) => setOrganization(e.target.value)}
                  placeholder={isEn ? 'Minh Khai Academy' : 'Trung tâm Anh ngữ Minh Khai'}
                  className="h-10 w-full rounded-control border border-border-strong bg-bg px-3 text-ds-sm text-fg placeholder:text-fg-disabled"
                />
              </div>

              <div className="space-y-1">
                <label htmlFor="contact-topic" className="block text-ds-xs font-medium text-fg">
                  {isEn ? 'How can we help?' : 'Bạn cần gì?'}
                </label>
                <select
                  id="contact-topic"
                  value={topic}
                  onChange={(e) => setTopic(e.target.value as TopicValue)}
                  className="h-10 w-full rounded-control border border-border-strong bg-bg px-3 text-ds-sm text-fg"
                >
                  {topics.map((t) => (
                    <option key={t.value} value={t.value}>
                      {isEn ? t.labelEn : t.labelVi}
                    </option>
                  ))}
                </select>
              </div>
            </div>

            {/* Message */}
            <div className="space-y-1">
              <div className="flex items-center justify-between gap-2">
                <label htmlFor="contact-message" className="block text-ds-xs font-medium text-fg">
                  {isEn ? 'Message' : 'Nội dung'} <span className="text-danger">*</span>
                </label>
                <span className="text-[11px] text-fg-secondary tabular-nums">
                  {message.length}/1000
                </span>
              </div>
              <textarea
                ref={messageRef}
                id="contact-message"
                rows={4}
                required
                maxLength={1000}
                value={message}
                onChange={(e) => setMessage(e.target.value)}
                aria-invalid={Boolean(errors.message)}
                aria-describedby={errors.message ? 'contact-message-error' : undefined}
                placeholder={
                  isEn
                    ? 'Tell us about your center size, exam needs, or questions...'
                    : 'Chia sẻ quy mô lớp học, nhu cầu thi trực tuyến hoặc câu hỏi của bạn...'
                }
                className={cn(
                  'w-full rounded-control border bg-bg px-3 py-2 text-ds-sm text-fg placeholder:text-fg-disabled resize-y',
                  errors.message ? 'border-danger' : 'border-border-strong'
                )}
              />
              {errors.message && (
                <p id="contact-message-error" className="text-ds-xs text-danger">
                  {errors.message}
                </p>
              )}
            </div>

            {/* Personal Data Consent (Decree 13/2023/NĐ-CP) */}
            <div className="space-y-1">
              <label className="flex items-start gap-2.5 text-ds-xs text-fg-secondary cursor-pointer">
                <input
                  ref={consentRef}
                  type="checkbox"
                  checked={consent}
                  onChange={(e) => setConsent(e.target.checked)}
                  aria-invalid={Boolean(errors.consent)}
                  aria-describedby={errors.consent ? 'contact-consent-error' : undefined}
                  className="mt-0.5 h-4 w-4 rounded border-border-strong accent-[var(--accent)]"
                />
                <span className="leading-relaxed">
                  {isEn ? (
                    <>
                      I agree to the processing of my personal data for consultation in accordance with the{' '}
                      <Link
                        to={to('/privacy')}
                        onClick={() => onOpenChange(false)}
                        className="font-medium text-accent hover:underline"
                      >
                        Privacy Policy
                      </Link>
                      .
                    </>
                  ) : (
                    <>
                      Tôi đồng ý cho VinaExam xử lý dữ liệu cá nhân để phản hồi yêu cầu theo{' '}
                      <Link
                        to={to('/privacy')}
                        onClick={() => onOpenChange(false)}
                        className="font-medium text-accent hover:underline"
                      >
                        Chính sách bảo mật
                      </Link>{' '}
                      (Nghị định 13/2023/NĐ-CP).
                    </>
                  )}
                </span>
              </label>
              {errors.consent && (
                <p id="contact-consent-error" className="text-ds-xs text-danger">
                  {errors.consent}
                </p>
              )}
            </div>

            <div className="flex items-center justify-end gap-2 pt-2">
              <Button
                variant="secondary"
                onClick={() => onOpenChange(false)}
                disabled={status === 'submitting'}
              >
                {isEn ? 'Cancel' : 'Hủy'}
              </Button>
              <Button
                type="submit"
                variant="primary"
                loading={status === 'submitting'}
                disabled={status === 'submitting'}
              >
                {status === 'error'
                  ? isEn
                    ? 'Try again'
                    : 'Thử lại'
                  : isEn
                    ? 'Send message'
                    : 'Gửi liên hệ'}
              </Button>
            </div>
          </form>
        )}
      </div>
    </Dialog>
  );
}
