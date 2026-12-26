import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Inbox, MessageSquare, Send } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Badge, Button, Card, EmptyState, Select, Skeleton, Textarea, useToast } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { formatDateTime } from '../shared/types';

type TicketStatus = 'Open' | 'InProgress' | 'WaitingCustomer' | 'Resolved' | 'Closed';
type TicketPriority = 'Low' | 'Normal' | 'High' | 'Urgent';

interface PlatformSupportTicketDto {
  id: string;
  ticketCode: string;
  tenantId: string;
  tenantSlug: string;
  subject: string;
  category: string;
  priority: TicketPriority;
  status: TicketStatus;
  reporterEmail: string;
  assignedToEmail?: string | null;
  createdAt: string;
  updatedAt: string;
  resolvedAt?: string | null;
  messageCount: number;
  firstRepliedAt?: string | null;
  replyDueAt?: string | null;
  isReplyOverdue?: boolean;
}

const TEMPLATES = ['received', 'details', 'fixed'] as const;

interface PlatformSupportTicketDetailDto {
  ticket: PlatformSupportTicketDto;
  messages: Array<{
    id: string;
    authorEmail: string;
    isPlatformStaff: boolean;
    isInternalNote: boolean;
    body: string;
    createdAt: string;
  }>;
}

export function PlatformSupportInboxPage() {
  const { t, i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [statusFilter, setStatusFilter] = useState<string>('all');
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [replyBody, setReplyBody] = useState('');
  const [isInternalNote, setIsInternalNote] = useState(false);

  const ticketsQuery = useQuery({
    queryKey: ['platform-support-tickets', statusFilter],
    queryFn: async () => {
      const qs = statusFilter === 'all' ? '' : `?status=${statusFilter}`;
      return (await api.get<PlatformSupportTicketDto[]>(`/platform/growth/tickets${qs}`)).data;
    },
  });

  const detailQuery = useQuery({
    queryKey: ['platform-support-ticket-detail', selectedId],
    queryFn: async () => (await api.get<PlatformSupportTicketDetailDto>(`/platform/growth/tickets/${selectedId}`)).data,
    enabled: Boolean(selectedId),
  });

  const replyMutation = useMutation({
    mutationFn: async () => {
      if (!selectedId) return;
      await api.post(`/platform/growth/tickets/${selectedId}/reply`, {
        body: replyBody.trim(),
        isInternalNote,
      });
    },
    onSuccess: () => {
      setReplyBody('');
      void queryClient.invalidateQueries({ queryKey: ['platform-support-ticket-detail', selectedId] });
      void queryClient.invalidateQueries({ queryKey: ['platform-support-tickets'] });
      toast({
        tone: 'success',
        title: isInternalNote
          ? isEn ? 'Internal note added.' : 'Đã thêm ghi chú nội bộ.'
          : isEn ? 'Reply sent & emailed to reporter.' : 'Đã gửi phản hồi & xếp hàng email tới khách hàng.',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const updateStatusMutation = useMutation({
    mutationFn: async ({ ticket, status }: { ticket: PlatformSupportTicketDto; status: TicketStatus }) => {
      await api.put(`/platform/growth/tickets/${ticket.id}`, {
        status,
        priority: ticket.priority,
        assignedToEmail: ticket.assignedToEmail ?? null,
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-support-ticket-detail', selectedId] });
      void queryClient.invalidateQueries({ queryKey: ['platform-support-tickets'] });
      toast({ tone: 'success', title: isEn ? 'Ticket status updated.' : 'Đã cập nhật trạng thái ticket.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  function handleReply(e: FormEvent) {
    e.preventDefault();
    if (!replyBody.trim()) return;
    replyMutation.mutate();
  }

  const tickets = ticketsQuery.data ?? [];
  const detail = detailQuery.data;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg flex items-center gap-2">
            <Inbox className="h-5 w-5 text-accent" aria-hidden="true" />
            {isEn ? 'Platform Support Inbox' : 'Hộp thư hỗ trợ khách hàng'}
          </h1>
          <p className="text-ds-sm text-fg-secondary">
            {isEn
              ? 'Built-in zero-cost support ticket desk linked to tenant profiles and impersonation ticket codes.'
              : 'Hộp thư ticket nội bộ miễn phí, liên kết trực tiếp với hồ sơ trung tâm và mã ticket hỗ trợ truy cập.'}
          </p>
        </div>
        <div className="w-48">
          <Select
            aria-label={isEn ? 'Filter ticket status' : 'Lọc trạng thái ticket'}
            value={statusFilter}
            onValueChange={setStatusFilter}
            options={[
              { value: 'all', label: isEn ? 'All statuses' : 'Tất cả trạng thái' },
              { value: 'Open', label: 'Open' },
              { value: 'InProgress', label: 'InProgress' },
              { value: 'WaitingCustomer', label: 'WaitingCustomer' },
              { value: 'Resolved', label: 'Resolved' },
              { value: 'Closed', label: 'Closed' },
            ]}
          />
        </div>
      </div>

      <div className="grid gap-4 lg:grid-cols-12">
        {/* Ticket List */}
        <Card className="lg:col-span-5 space-y-3">
          <h2 className="text-ds-sm font-semibold text-fg">
            {isEn ? `Tickets (${tickets.length})` : `Danh sách yêu cầu (${tickets.length})`}
          </h2>
          {ticketsQuery.isLoading ? (
            <Skeleton className="h-32 w-full" />
          ) : tickets.length === 0 ? (
            <EmptyState
              title={isEn ? 'Inbox is clear' : 'Không có ticket nào'}
              description={isEn ? 'Customer support tickets will appear here.' : 'Yêu cầu hỗ trợ từ trung tâm sẽ hiển thị tại đây.'}
            />
          ) : (
            <div className="divide-y divide-border max-h-[560px] overflow-y-auto">
              {tickets.map((ticket) => (
                <button
                  key={ticket.id}
                  type="button"
                  onClick={() => setSelectedId(ticket.id)}
                  className={`w-full text-left py-3 px-2 rounded-ds-sm transition-colors ${
                    selectedId === ticket.id ? 'bg-accent/10' : 'hover:bg-surface-muted/60'
                  }`}
                >
                  <div className="flex items-center justify-between gap-2">
                    <span className="font-mono text-ds-xs font-semibold text-accent">{ticket.ticketCode}</span>
                    <Badge tone={ticket.status === 'Resolved' || ticket.status === 'Closed' ? 'success' : ticket.priority === 'Urgent' ? 'danger' : 'warning'}>
                      {ticket.status}
                    </Badge>
                  </div>
                  <p className="text-ds-sm font-medium text-fg truncate mt-0.5">{ticket.subject}</p>
                  <p className="text-ds-xs text-fg-secondary mt-0.5">
                    /t/{ticket.tenantSlug} · {ticket.reporterEmail} · {ticket.messageCount} msg
                  </p>
                  {ticket.replyDueAt && (
                    <p className={`mt-0.5 text-ds-xs ${ticket.isReplyOverdue ? 'font-medium text-danger' : 'text-fg-secondary'}`}>
                      {t(ticket.isReplyOverdue ? 'support.replyLate' : 'support.replyDue', { time: formatDateTime(ticket.replyDueAt) })}
                    </p>
                  )}
                </button>
              ))}
            </div>
          )}
        </Card>

        {/* Thread Detail */}
        <Card className="lg:col-span-7 space-y-4">
          {!selectedId ? (
            <EmptyState
              title={isEn ? 'Select a ticket to view conversation' : 'Chọn một ticket để xem chi tiết'}
              description={isEn ? 'Reply directly via outbox email or leave internal notes for platform staff.' : 'Phản hồi trực tiếp qua email hoặc ghi chú nội bộ cho đội ngũ vận hành.'}
            />
          ) : detailQuery.isLoading || !detail ? (
            <Skeleton className="h-48 w-full" />
          ) : (
            <>
              <div className="flex flex-wrap items-start justify-between gap-3 border-b border-border pb-3">
                <div>
                  <div className="flex items-center gap-2">
                    <span className="font-mono text-ds-xs font-semibold text-accent">{detail.ticket.ticketCode}</span>
                    <Badge tone="neutral">{detail.ticket.category}</Badge>
                    <Badge tone={detail.ticket.priority === 'Urgent' ? 'danger' : 'info'}>{detail.ticket.priority}</Badge>
                  </div>
                  <h2 className="text-ds-base font-semibold text-fg mt-1">{detail.ticket.subject}</h2>
                  <p className="text-ds-xs text-fg-secondary">
                    <Link to={to(`/platform/tenants/${detail.ticket.tenantId}`)} className="text-accent hover:underline">
                      /t/{detail.ticket.tenantSlug}
                    </Link>{' '}
                    · {detail.ticket.reporterEmail}
                  </p>
                  {detail.ticket.firstRepliedAt && (
                    <p className="text-ds-xs text-fg-secondary">
                      {t('support.firstReply', { hours: ((Date.parse(detail.ticket.firstRepliedAt) - Date.parse(detail.ticket.createdAt)) / 3_600_000).toFixed(1) })}
                    </p>
                  )}
                </div>
                <div className="w-40">
                  <Select
                    aria-label={isEn ? 'Change ticket status' : 'Đổi trạng thái'}
                    value={detail.ticket.status}
                    onValueChange={(val) =>
                      updateStatusMutation.mutate({ ticket: detail.ticket, status: val as TicketStatus })
                    }
                    options={[
                      { value: 'Open', label: 'Open' },
                      { value: 'InProgress', label: 'InProgress' },
                      { value: 'WaitingCustomer', label: 'WaitingCustomer' },
                      { value: 'Resolved', label: 'Resolved' },
                      { value: 'Closed', label: 'Closed' },
                    ]}
                  />
                </div>
              </div>

              <div className="space-y-3 max-h-[320px] overflow-y-auto pr-1">
                {detail.messages.map((m) => (
                  <div
                    key={m.id}
                    className={`rounded-ds-md p-3 text-ds-sm border ${
                      m.isInternalNote
                        ? 'border-warning/40 bg-warning-bg/25'
                        : m.isPlatformStaff
                          ? 'border-accent/30 bg-accent/5'
                          : 'border-border bg-surface-muted/40'
                    }`}
                  >
                    <div className="flex items-center justify-between gap-2 text-ds-xs text-fg-secondary mb-1">
                      <span className="font-medium text-fg flex items-center gap-1.5">
                        <MessageSquare className="h-3.5 w-3.5" aria-hidden="true" />
                        {m.authorEmail}
                        {m.isInternalNote && <Badge tone="warning">{isEn ? 'Internal Note' : 'Nội bộ'}</Badge>}
                      </span>
                      <span>{formatDateTime(m.createdAt)}</span>
                    </div>
                    <p className="whitespace-pre-wrap text-fg">{m.body}</p>
                  </div>
                ))}
              </div>

              <form onSubmit={handleReply} className="space-y-3 border-t border-border pt-3">
                <div className="flex flex-wrap items-center gap-1.5 text-ds-xs text-fg-secondary">
                  {t('support.templates')}
                  {TEMPLATES.map((name) => (
                    <Button key={name} type="button" size="sm" variant="secondary" onClick={() => setReplyBody((body) => [body.trim(), t(`support.template.${name}.body`)].filter(Boolean).join('\n\n'))}>
                      {t(`support.template.${name}.name`)}
                    </Button>
                  ))}
                </div>
                <Textarea
                  label={isEn ? 'Reply / Note' : 'Nội dung phản hồi / ghi chú'}
                  value={replyBody}
                  onChange={(e) => setReplyBody(e.target.value)}
                  rows={3}
                  required
                />
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <label className="flex items-center gap-2 text-ds-xs text-fg cursor-pointer">
                    <input
                      type="checkbox"
                      checked={isInternalNote}
                      onChange={(e) => setIsInternalNote(e.target.checked)}
                      className="h-4 w-4 rounded border-border"
                    />
                    <span>{isEn ? 'Internal note only (do not email customer)' : 'Chỉ ghi chú nội bộ (không gửi email khách)'}</span>
                  </label>
                  <Button type="submit" size="sm" leftIcon={<Send className="h-3.5 w-3.5" />} loading={replyMutation.isPending}>
                    {isInternalNote ? (isEn ? 'Save Note' : 'Lưu ghi chú') : isEn ? 'Send Reply' : 'Gửi phản hồi'}
                  </Button>
                </div>
              </form>
            </>
          )}
        </Card>
      </div>
    </div>
  );
}
