import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  BookMarked,
  Check,
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  ClipboardEdit,
  Eye,
  EyeOff,
  FileText,
  Keyboard,
  Layers,
  List,
  Lock,
  Plus,
  Search,
  Sparkles,
  ThumbsDown,
  ThumbsUp,
} from 'lucide-react';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  CardSkeleton,
  Chip,
  EmptyState,
  ErrorState,
  Input,
  Switch,
  Textarea,
  Tooltip,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { cn } from '../../../lib/cn';
import type { ManualGradingItemDto, ManualGradingQueueResponse } from '../../../lib/types';
import {
  clearEssayDraft,
  hasEssayDraft,
  loadEssayDraft,
  saveEssayDraft,
  type AssistEssayGradingRequest,
  type CommentBankEntryDto,
  type EssayGradingAssistResultDto,
  type GradingViewMode,
  type QueueStatusFilter,
  type TenantEntitlementsDto,
} from './types';

interface EssayGradingWorkspaceProps {
  data?: ManualGradingQueueResponse;
  isLoading: boolean;
  isError: boolean;
  error: unknown;
  onRetry: () => void;
  isActive: boolean;
}

interface QuestionGroup {
  questionId: string;
  questionContent: string;
  examTitle: string;
  maxPoints: number;
  items: ManualGradingItemDto[];
  pendingCount: number;
}

function isEditableElement(target: EventTarget | null): boolean {
  if (!(target instanceof HTMLElement)) return false;
  const tag = target.tagName.toLowerCase();
  return tag === 'input' || tag === 'textarea' || tag === 'select' || target.isContentEditable;
}

function countWords(text?: string | null): number {
  if (!text) return 0;
  const trimmed = text.trim();
  if (!trimmed) return 0;
  return trimmed.split(/\s+/).length;
}

export function EssayGradingWorkspace({
  data,
  isLoading,
  isError,
  error,
  onRetry,
  isActive,
}: EssayGradingWorkspaceProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const isVi = locale === 'vi';
  const intlLocale = isVi ? 'vi-VN' : 'en-US';
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [viewMode, setViewMode] = useState<GradingViewMode>('queue');
  const [statusFilter, setStatusFilter] = useState<QueueStatusFilter>('all');
  const [anonymousMode, setAnonymousMode] = useState(false);
  const [selectedAnswerId, setSelectedAnswerId] = useState<string | null>(null);

  // Form state for currently selected essay
  const [scoreInput, setScoreInput] = useState<string>('0');
  const [commentInput, setCommentInput] = useState<string>('');
  const [draftRestored, setDraftRestored] = useState(false);
  const [draftVersion, setDraftVersion] = useState(0);

  // Comment bank state
  const [commentSearch, setCommentSearch] = useState('');
  const [showCommentBank, setShowCommentBank] = useState(true);

  // AI assist state
  const [customRubric, setCustomRubric] = useState('');
  const [showRubricInput, setShowRubricInput] = useState(false);
  const [aiSuggestion, setAiSuggestion] = useState<EssayGradingAssistResultDto | null>(null);

  const scoreInputRef = useRef<HTMLInputElement | null>(null);

  const rawItems = data?.items ?? [];

  // Stable anonymous candidate mapping per unique studentId
  const candidateLabelMap = useMemo(() => {
    const map = new Map<string, string>();
    let idx = 1;
    for (const item of rawItems) {
      if (!map.has(item.studentId)) {
        map.set(item.studentId, isVi ? `Thí sinh #${idx}` : `Candidate #${idx}`);
        idx += 1;
      }
    }
    return map;
  }, [rawItems, isVi]);

  const getDisplayStudentName = useCallback(
    (item: ManualGradingItemDto) => {
      if (!anonymousMode) return item.studentName;
      return candidateLabelMap.get(item.studentId) ?? (isVi ? 'Thí sinh' : 'Candidate');
    },
    [anonymousMode, candidateLabelMap, isVi]
  );

  // Filter items by status
  const filteredItems = useMemo(() => {
    if (statusFilter === 'pending') return rawItems.filter((i) => i.requiresManualGrading);
    if (statusFilter === 'graded') return rawItems.filter((i) => !i.requiresManualGrading);
    return rawItems;
  }, [rawItems, statusFilter]);

  // Group items by questionId for "Grade by Question" mode
  const questionGroups = useMemo<QuestionGroup[]>(() => {
    const map = new Map<string, QuestionGroup>();
    for (const item of filteredItems) {
      const existing = map.get(item.questionId);
      if (existing) {
        existing.items.push(item);
        if (item.requiresManualGrading) existing.pendingCount += 1;
      } else {
        map.set(item.questionId, {
          questionId: item.questionId,
          questionContent: item.questionContent,
          examTitle: item.examTitle,
          maxPoints: item.maxPoints,
          items: [item],
          pendingCount: item.requiresManualGrading ? 1 : 0,
        });
      }
    }
    return Array.from(map.values());
  }, [filteredItems]);

  // Flat ordered list matching the active view mode for keyboard & prev/next navigation
  const orderedItems = useMemo(() => {
    if (viewMode === 'queue') return filteredItems;
    return questionGroups.flatMap((g) => g.items);
  }, [viewMode, filteredItems, questionGroups]);

  // Keep selectedAnswerId valid whenever list changes
  useEffect(() => {
    if (orderedItems.length === 0) {
      setSelectedAnswerId(null);
      return;
    }
    if (!selectedAnswerId || !orderedItems.some((i) => i.answerId === selectedAnswerId)) {
      setSelectedAnswerId(orderedItems[0].answerId);
    }
  }, [orderedItems, selectedAnswerId]);

  const selectedIndex = useMemo(
    () => orderedItems.findIndex((i) => i.answerId === selectedAnswerId),
    [orderedItems, selectedAnswerId]
  );

  const selectedItem = selectedIndex >= 0 ? orderedItems[selectedIndex] : null;

  // Hydrate form from localStorage draft or server item when selection changes
  useEffect(() => {
    if (!selectedItem) return;
    const draft = loadEssayDraft(selectedItem.answerId);
    if (draft) {
      setScoreInput(draft.score);
      setCommentInput(draft.comment);
      setDraftRestored(true);
    } else {
      setScoreInput(
        selectedItem.earnedPoints !== null && selectedItem.earnedPoints !== undefined
          ? String(selectedItem.earnedPoints)
          : '0'
      );
      setCommentInput(selectedItem.teacherComment ?? '');
      setDraftRestored(false);
    }
    setAiSuggestion(null);
  }, [selectedItem?.answerId]); // eslint-disable-line react-hooks/exhaustive-deps

  // Queries for Comment Bank & Entitlements
  const commentBankQuery = useQuery({
    queryKey: ['teacher-comment-bank'],
    queryFn: async () => (await api.get<CommentBankEntryDto[]>('/teachers/me/comment-bank')).data,
    staleTime: 60_000,
  });

  const entitlementsQuery = useQuery({
    queryKey: ['tenant-entitlements-grading'],
    queryFn: async () => (await api.get<TenantEntitlementsDto>('/tenants/entitlements')).data,
    staleTime: 60_000,
  });

  const hasAiEssayAssist = useMemo(
    () =>
      (entitlementsQuery.data?.features ?? []).some(
        (f) => f.toLowerCase() === 'ai.essay_assist'
      ),
    [entitlementsQuery.data?.features]
  );

  const filteredComments = useMemo(() => {
    const entries = commentBankQuery.data ?? [];
    const term = commentSearch.trim().toLowerCase();
    if (!term) return entries;
    return entries.filter(
      (c) =>
        c.title.toLowerCase().includes(term) ||
        c.content.toLowerCase().includes(term) ||
        c.category.toLowerCase().includes(term) ||
        (c.tagsCsv ?? '').toLowerCase().includes(term)
    );
  }, [commentBankQuery.data, commentSearch]);

  // Persist draft helpers
  const updateScore = useCallback(
    (nextScore: string) => {
      setScoreInput(nextScore);
      if (selectedItem) {
        saveEssayDraft(selectedItem.answerId, nextScore, commentInput);
        setDraftRestored(true);
        setDraftVersion((v) => v + 1);
      }
    },
    [selectedItem, commentInput]
  );

  const updateComment = useCallback(
    (nextComment: string) => {
      setCommentInput(nextComment);
      if (selectedItem) {
        saveEssayDraft(selectedItem.answerId, scoreInput, nextComment);
        setDraftRestored(true);
        setDraftVersion((v) => v + 1);
      }
    },
    [selectedItem, scoreInput]
  );

  const appendCommentSnippet = useCallback(
    (snippet: string) => {
      const next = commentInput.trim() ? `${commentInput.trimEnd()}\n${snippet}` : snippet;
      updateComment(next);
    },
    [commentInput, updateComment]
  );

  // Mutations
  const saveGradeMutation = useMutation({
    mutationFn: async (item: ManualGradingItemDto) => {
      const numericScore = Number(scoreInput);
      if (Number.isNaN(numericScore) || numericScore < 0 || numericScore > item.maxPoints) {
        throw new Error(
          isVi
            ? `Điểm phải nằm trong khoảng 0 đến ${item.maxPoints}.`
            : `Score must be between 0 and ${item.maxPoints}.`
        );
      }
      await api.post(`/grading/answers/${item.answerId}`, {
        score: numericScore,
        comment: commentInput.trim() || null,
      });
      return item.answerId;
    },
    onSuccess: (savedAnswerId) => {
      clearEssayDraft(savedAnswerId);
      setDraftRestored(false);
      setDraftVersion((v) => v + 1);
      toast({ tone: 'success', title: t('grading.gradeSaved') });
      void queryClient.invalidateQueries({ queryKey: ['manual-grading-queue'] });
      void queryClient.invalidateQueries({ queryKey: ['grade-history'] });
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: t('common.somethingWentWrong'),
        description: extractErrorMessage(err),
      }),
  });

  const aiAssistMutation = useMutation({
    mutationFn: async (item: ManualGradingItemDto) => {
      const defaultRubric = isVi
        ? 'Chấm điểm dựa trên độ chính xác kiến thức, mức độ đầy đủ, lập luận rõ ràng và bám sát yêu cầu đề bài.'
        : 'Grade based on factual accuracy, completeness, clarity of reasoning, and relevance to the question prompt.';
      const payload: AssistEssayGradingRequest = {
        questionPrompt: item.questionContent.slice(0, 3000),
        rubric: (customRubric.trim() || defaultRubric).slice(0, 3000),
        studentAnswer: (item.studentTextAnswer ?? '').trim().slice(0, 8000),
        maxScore: item.maxPoints > 0 ? item.maxPoints : 10,
        language: isVi ? 'vi' : 'en',
      };
      const res = await api.post<EssayGradingAssistResultDto>('/ai/assist-grading', payload);
      return res.data;
    },
    onSuccess: (result) => {
      setAiSuggestion(result);
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể lấy gợi ý AI' : 'Could not fetch AI suggestion',
        description: extractErrorMessage(err),
      }),
  });

  const handleSaveCurrent = useCallback(() => {
    if (!selectedItem || saveGradeMutation.isPending) return;
    saveGradeMutation.mutate(selectedItem);
  }, [selectedItem, saveGradeMutation]);

  const navigateRelative = useCallback(
    (delta: number) => {
      if (orderedItems.length === 0) return;
      const currentIdx = selectedIndex >= 0 ? selectedIndex : 0;
      const nextIdx = Math.min(Math.max(currentIdx + delta, 0), orderedItems.length - 1);
      if (nextIdx !== currentIdx) {
        setSelectedAnswerId(orderedItems[nextIdx].answerId);
      }
    },
    [orderedItems, selectedIndex]
  );

  // Keyboard shortcuts: Alt+ArrowDown/Up, J/K (outside inputs), Ctrl+Enter (save)
  useEffect(() => {
    if (!isActive) return;
    function onKeyDown(e: KeyboardEvent) {
      if ((e.ctrlKey || e.metaKey) && e.key === 'Enter') {
        if (selectedItem && !saveGradeMutation.isPending) {
          e.preventDefault();
          handleSaveCurrent();
        }
        return;
      }
      if (e.altKey && e.key === 'ArrowDown') {
        e.preventDefault();
        navigateRelative(1);
        return;
      }
      if (e.altKey && e.key === 'ArrowUp') {
        e.preventDefault();
        navigateRelative(-1);
        return;
      }
      if (!e.ctrlKey && !e.metaKey && !e.altKey && !isEditableElement(e.target)) {
        const key = e.key.toLowerCase();
        if (key === 'j') {
          e.preventDefault();
          navigateRelative(1);
        } else if (key === 'k') {
          e.preventDefault();
          navigateRelative(-1);
        }
      }
    }
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [isActive, selectedItem, saveGradeMutation.isPending, handleSaveCurrent, navigateRelative]);

  if (isError) {
    return (
      <ErrorState
        title={t('common.somethingWentWrong')}
        description={extractErrorMessage(error)}
        onRetry={onRetry}
      />
    );
  }

  if (isLoading) {
    return <CardSkeleton rows={5} />;
  }

  if (rawItems.length === 0) {
    return (
      <EmptyState
        icon={<ClipboardEdit className="h-5 w-5" />}
        title={t('grading.noPendingEssays')}
      />
    );
  }

  // Re-evaluate draft indicators when draftVersion bumps
  void draftVersion;

  const scorePresets = selectedItem
    ? Array.from(
        new Set([
          0,
          Number((selectedItem.maxPoints * 0.5).toFixed(2)),
          Number((selectedItem.maxPoints * 0.75).toFixed(2)),
          selectedItem.maxPoints,
        ])
      )
    : [];

  return (
    <div className="space-y-4">
      {/* Top Workspace Control Bar */}
      <Card padding="sm" className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-2">
          <Badge tone="warning">
            {t('grading.pendingCount', { count: data?.pendingCount ?? 0 })}
          </Badge>
          <Badge tone="success">
            {t('grading.gradedCount', { count: data?.gradedCount ?? 0 })}
          </Badge>

          <div className="h-4 w-px bg-border mx-1 hidden sm:block" />

          <div className="flex items-center gap-1">
            <Chip
              label={isVi ? 'Tất cả' : 'All'}
              selected={statusFilter === 'all'}
              onClick={() => setStatusFilter('all')}
            />
            <Chip
              label={isVi ? 'Chờ chấm' : 'Pending'}
              selected={statusFilter === 'pending'}
              onClick={() => setStatusFilter('pending')}
            />
            <Chip
              label={isVi ? 'Đã chấm' : 'Graded'}
              selected={statusFilter === 'graded'}
              onClick={() => setStatusFilter('graded')}
            />
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-3">
          {/* View Mode Toggle: Standard Queue vs Grade by Question */}
          <div
            className="inline-flex rounded-pill border border-border bg-surface p-0.5"
            role="group"
            aria-label={isVi ? 'Chế độ xem chấm bài' : 'Grading view mode'}
          >
            <button
              type="button"
              onClick={() => setViewMode('queue')}
              className={cn(
                'inline-flex items-center gap-1.5 rounded-pill px-3 py-1 text-ds-xs font-medium transition-colors',
                viewMode === 'queue'
                  ? 'bg-bg text-fg shadow-sm'
                  : 'text-fg-secondary hover:text-fg'
              )}
            >
              <List className="h-3.5 w-3.5" aria-hidden="true" />
              {isVi ? 'Hàng đợi' : 'Standard Queue'}
            </button>
            <button
              type="button"
              onClick={() => setViewMode('by-question')}
              className={cn(
                'inline-flex items-center gap-1.5 rounded-pill px-3 py-1 text-ds-xs font-medium transition-colors',
                viewMode === 'by-question'
                  ? 'bg-bg text-fg shadow-sm'
                  : 'text-fg-secondary hover:text-fg'
              )}
            >
              <Layers className="h-3.5 w-3.5" aria-hidden="true" />
              {isVi ? 'Chấm theo câu hỏi' : 'Grade by Question'}
            </button>
          </div>

          {/* Anonymous Grading Toggle */}
          <div className="inline-flex items-center gap-2 rounded-pill border border-border bg-bg px-3 py-1">
            {anonymousMode ? (
              <EyeOff className="h-3.5 w-3.5 text-accent" aria-hidden="true" />
            ) : (
              <Eye className="h-3.5 w-3.5 text-fg-secondary" aria-hidden="true" />
            )}
            <Switch
              checked={anonymousMode}
              onCheckedChange={setAnonymousMode}
              label={isVi ? 'Chấm ẩn danh' : 'Anonymous'}
            />
          </div>

          {/* Keyboard shortcut hint */}
          <Tooltip
            content={
              <div className="space-y-1 text-left">
                <div>{isVi ? 'Alt+↓ / Alt+↑ hoặc J / K: Chuyển bài' : 'Alt+↓ / Alt+↑ or J / K: Next / Prev'}</div>
                <div>{isVi ? 'Ctrl+Enter: Lưu điểm hiện tại' : 'Ctrl+Enter: Save current grade'}</div>
              </div>
            }
          >
            <span className="hidden xl:inline-flex items-center gap-1 rounded-pill border border-border bg-surface px-2.5 py-1 text-ds-xs text-fg-secondary cursor-help">
              <Keyboard className="h-3.5 w-3.5" aria-hidden="true" />
              J/K · Ctrl+↵
            </span>
          </Tooltip>
        </div>
      </Card>

      {orderedItems.length === 0 ? (
        <EmptyState
          icon={<ClipboardEdit className="h-5 w-5" />}
          title={
            isVi
              ? 'Không có bài tự luận nào trong bộ lọc này'
              : 'No essay submissions match this filter'
          }
        />
      ) : (
        /* Split-Screen Workspace Grid */
        <div className="grid grid-cols-1 gap-4 lg:grid-cols-12 lg:items-start">
          {/* Navigator Column (Queue / Grouped by Question) */}
          <Card
            padding="none"
            className="lg:col-span-3 overflow-hidden flex flex-col max-h-[680px]"
          >
            <div className="flex items-center justify-between border-b border-border px-3.5 py-2.5 bg-surface/60">
              <span className="text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary">
                {viewMode === 'by-question'
                  ? isVi
                    ? `Theo câu hỏi (${questionGroups.length})`
                    : `By Question (${questionGroups.length})`
                  : isVi
                    ? `Danh sách (${orderedItems.length})`
                    : `Queue (${orderedItems.length})`}
              </span>
              <span className="text-ds-xs text-fg-muted">
                {selectedIndex + 1}/{orderedItems.length}
              </span>
            </div>

            <div className="overflow-y-auto divide-y divide-border">
              {viewMode === 'queue'
                ? orderedItems.map((item) => {
                    const isSelected = item.answerId === selectedItem?.answerId;
                    const draftExists = hasEssayDraft(item.answerId);
                    return (
                      <button
                        key={item.answerId}
                        type="button"
                        onClick={() => setSelectedAnswerId(item.answerId)}
                        className={cn(
                          'w-full text-left px-3.5 py-3 transition-colors space-y-1',
                          isSelected
                            ? 'bg-accent-bg/60 border-l-2 border-l-accent'
                            : 'hover:bg-surface-hover'
                        )}
                      >
                        <div className="flex items-center justify-between gap-2">
                          <span className="text-ds-sm font-semibold text-fg truncate">
                            {getDisplayStudentName(item)}
                          </span>
                          <Badge tone={item.requiresManualGrading ? 'warning' : 'success'}>
                            {item.requiresManualGrading
                              ? `—/${item.maxPoints}`
                              : `${item.earnedPoints ?? 0}/${item.maxPoints}`}
                          </Badge>
                        </div>
                        <p className="text-ds-xs text-fg-secondary line-clamp-2">
                          {item.questionContent}
                        </p>
                        <div className="flex items-center justify-between gap-2 text-[11px] text-fg-muted">
                          <span className="truncate">{item.examTitle}</span>
                          {draftExists && (
                            <span className="shrink-0 font-medium text-accent">
                              {isVi ? 'Nháp' : 'Draft'}
                            </span>
                          )}
                        </div>
                      </button>
                    );
                  })
                : questionGroups.map((group, qIdx) => {
                    const gradedInGroup = group.items.length - group.pendingCount;
                    return (
                      <div key={group.questionId} className="bg-bg">
                        <div className="sticky top-0 z-10 border-b border-border bg-surface px-3.5 py-2">
                          <div className="flex items-center justify-between gap-2">
                            <span className="text-ds-xs font-semibold text-fg">
                              {isVi ? `Câu ${qIdx + 1}` : `Question ${qIdx + 1}`}
                            </span>
                            <Badge tone={group.pendingCount > 0 ? 'warning' : 'success'}>
                              {gradedInGroup}/{group.items.length}
                            </Badge>
                          </div>
                          <p className="mt-0.5 text-ds-xs text-fg-secondary line-clamp-2">
                            {group.questionContent}
                          </p>
                        </div>
                        <div className="divide-y divide-border/60">
                          {group.items.map((item) => {
                            const isSelected = item.answerId === selectedItem?.answerId;
                            const draftExists = hasEssayDraft(item.answerId);
                            return (
                              <button
                                key={item.answerId}
                                type="button"
                                onClick={() => setSelectedAnswerId(item.answerId)}
                                className={cn(
                                  'w-full text-left px-3.5 py-2.5 transition-colors flex items-center justify-between gap-2',
                                  isSelected
                                    ? 'bg-accent-bg/60 border-l-2 border-l-accent'
                                    : 'hover:bg-surface-hover'
                                )}
                              >
                                <div className="min-w-0">
                                  <div className="text-ds-sm font-medium text-fg truncate">
                                    {getDisplayStudentName(item)}
                                  </div>
                                  {draftExists && (
                                    <span className="text-[11px] font-medium text-accent">
                                      {isVi ? 'Có bản nháp' : 'Draft saved'}
                                    </span>
                                  )}
                                </div>
                                <Badge tone={item.requiresManualGrading ? 'warning' : 'success'}>
                                  {item.requiresManualGrading
                                    ? `—/${item.maxPoints}`
                                    : `${item.earnedPoints ?? 0}/${item.maxPoints}`}
                                </Badge>
                              </button>
                            );
                          })}
                        </div>
                      </div>
                    );
                  })}
            </div>
          </Card>

          {/* Left Pane: Question Prompt + Student Essay Answer */}
          {selectedItem && (
            <div className="lg:col-span-5 space-y-4">
              <Card padding="md" className="space-y-4">
                <div className="flex flex-wrap items-start justify-between gap-2 border-b border-border pb-3">
                  <div className="space-y-1">
                    <div className="text-ds-xs text-fg-secondary">{selectedItem.examTitle}</div>
                    <div className="flex items-center gap-2">
                      {anonymousMode && (
                        <EyeOff className="h-4 w-4 text-accent shrink-0" aria-hidden="true" />
                      )}
                      <h2 className="text-ds-base font-semibold text-fg">
                        {getDisplayStudentName(selectedItem)}
                      </h2>
                    </div>
                    {selectedItem.submittedAt && (
                      <div className="text-ds-xs text-fg-muted">
                        {isVi ? 'Nộp lúc' : 'Submitted'}:{' '}
                        {new Date(selectedItem.submittedAt).toLocaleString(intlLocale)}
                      </div>
                    )}
                  </div>

                  <div className="flex items-center gap-1.5">
                    <Badge tone={selectedItem.requiresManualGrading ? 'warning' : 'success'}>
                      {selectedItem.requiresManualGrading
                        ? isVi
                          ? 'Chờ chấm'
                          : 'Pending'
                        : `${selectedItem.earnedPoints ?? 0} / ${selectedItem.maxPoints}`}
                    </Badge>
                    <Button
                      variant="secondary"
                      size="sm"
                      disabled={selectedIndex <= 0}
                      onClick={() => navigateRelative(-1)}
                      aria-label={isVi ? 'Bài trước' : 'Previous'}
                    >
                      <ChevronLeft className="h-4 w-4" />
                    </Button>
                    <Button
                      variant="secondary"
                      size="sm"
                      disabled={selectedIndex >= orderedItems.length - 1}
                      onClick={() => navigateRelative(1)}
                      aria-label={isVi ? 'Bài tiếp theo' : 'Next'}
                    >
                      <ChevronRight className="h-4 w-4" />
                    </Button>
                  </div>
                </div>

                {/* Question Prompt */}
                <div className="space-y-1.5">
                  <div className="flex items-center justify-between text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary">
                    <span>{isVi ? 'Đề bài / Câu hỏi' : 'Question Prompt'}</span>
                    <span>
                      {isVi ? `Tối đa ${selectedItem.maxPoints} điểm` : `Max ${selectedItem.maxPoints} pts`}
                    </span>
                  </div>
                  <div className="rounded-control border border-border bg-surface/70 p-4 text-ds-sm leading-relaxed text-fg whitespace-pre-wrap">
                    {selectedItem.questionContent}
                  </div>
                </div>

                {/* Student Essay Answer */}
                <div className="space-y-1.5">
                  <div className="flex items-center justify-between text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary">
                    <span className="inline-flex items-center gap-1.5">
                      <FileText className="h-3.5 w-3.5" aria-hidden="true" />
                      {t('grading.studentAnswer')}
                    </span>
                    <span className="font-normal normal-case text-fg-muted">
                      {countWords(selectedItem.studentTextAnswer)}{' '}
                      {isVi ? 'từ' : 'words'}
                    </span>
                  </div>
                  <div className="rounded-control border border-border bg-bg p-4 min-h-[240px] max-h-[440px] overflow-y-auto text-[15px] leading-7 text-fg whitespace-pre-wrap">
                    {selectedItem.studentTextAnswer?.trim() ? (
                      selectedItem.studentTextAnswer
                    ) : (
                      <span className="italic text-fg-muted">
                        {isVi ? 'Học sinh không nhập câu trả lời.' : 'Student did not enter an answer.'}
                      </span>
                    )}
                  </div>
                </div>
              </Card>
            </div>
          )}

          {/* Right Pane: Score, Feedback + Auto-Draft, Comment Bank, AI Assist */}
          {selectedItem && (
            <div className="lg:col-span-4 space-y-4">
              {/* Grading Form Card */}
              <Card padding="md" className="space-y-4">
                <form
                  onSubmit={(e) => {
                    e.preventDefault();
                    handleSaveCurrent();
                  }}
                  className="space-y-4"
                >
                  <div className="flex items-center justify-between">
                    <h3 className="text-ds-sm font-semibold text-fg">
                      {isVi ? 'Chấm điểm & Nhận xét' : 'Score & Feedback'}
                    </h3>
                    {draftRestored && (
                      <Badge tone="info">
                        {isVi ? 'Đã lưu nháp cục bộ' : 'Local draft saved'}
                      </Badge>
                    )}
                  </div>

                  <div className="space-y-2">
                    <Input
                      ref={scoreInputRef}
                      label={`${t('grading.enterScore')} (0 - ${selectedItem.maxPoints})`}
                      type="number"
                      min={0}
                      max={selectedItem.maxPoints}
                      step="0.25"
                      required
                      value={scoreInput}
                      onChange={(e) => updateScore(e.target.value)}
                    />
                    <div className="flex flex-wrap gap-1.5">
                      {scorePresets.map((preset) => (
                        <Chip
                          key={preset}
                          label={`${preset}`}
                          selected={Number(scoreInput) === preset}
                          onClick={() => updateScore(String(preset))}
                        />
                      ))}
                    </div>
                  </div>

                  <Textarea
                    label={t('grading.comment')}
                    rows={5}
                    placeholder={
                      isVi
                        ? 'Nhập nhận xét chi tiết cho học sinh (tự động lưu nháp)...'
                        : 'Write detailed feedback for the student (auto-saved as draft)...'
                    }
                    value={commentInput}
                    onChange={(e) => updateComment(e.target.value)}
                  />

                  <div className="flex items-center justify-between gap-2 pt-1">
                    <span className="text-ds-xs text-fg-muted">Ctrl+Enter</span>
                    <Button
                      type="submit"
                      variant="accent"
                      loading={saveGradeMutation.isPending}
                      leftIcon={<CheckCircle2 className="h-4 w-4" />}
                    >
                      {t('grading.saveGrade')}
                    </Button>
                  </div>
                </form>
              </Card>

              {/* AI Assist Grading Card (Max: ai.essay_assist) */}
              <Card padding="md" className="space-y-3">
                <div className="flex items-center justify-between gap-2">
                  <div className="flex items-center gap-2">
                    <Sparkles className="h-4 w-4 text-accent" aria-hidden="true" />
                    <span className="text-ds-sm font-semibold text-fg">
                      {isVi ? 'Trợ lý AI gợi ý chấm' : 'AI Grading Assist'}
                    </span>
                  </div>

                  {hasAiEssayAssist ? (
                    <Badge tone="accent">Max</Badge>
                  ) : (
                    <Tooltip
                      content={
                        isVi
                          ? 'Tính năng AI gợi ý chấm bài tự luận khả dụng trên gói Max.'
                          : 'AI essay grading suggestions are available on the Max plan.'
                      }
                    >
                      <span className="inline-flex">
                        <Badge tone="neutral" icon={<Lock className="h-3 w-3" />}>
                          {isVi ? 'Gói Max' : 'Max plan'}
                        </Badge>
                      </span>
                    </Tooltip>
                  )}
                </div>

                {hasAiEssayAssist ? (
                  <div className="space-y-3">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <button
                        type="button"
                        onClick={() => setShowRubricInput((v) => !v)}
                        className="text-ds-xs font-medium text-fg-secondary hover:text-fg underline-offset-2 hover:underline"
                      >
                        {showRubricInput
                          ? isVi
                            ? 'Ẩn tiêu chí chấm (tuỳ chọn)'
                            : 'Hide custom rubric (optional)'
                          : isVi
                            ? '+ Thêm tiêu chí chấm cho AI'
                            : '+ Add rubric criteria for AI'}
                      </button>

                      <Button
                        variant="secondary"
                        size="sm"
                        loading={aiAssistMutation.isPending}
                        disabled={!selectedItem.studentTextAnswer?.trim()}
                        leftIcon={<Sparkles className="h-3.5 w-3.5" />}
                        onClick={() => aiAssistMutation.mutate(selectedItem)}
                      >
                        {isVi ? 'AI gợi ý điểm' : 'AI Suggest Grade'}
                      </Button>
                    </div>

                    {showRubricInput && (
                      <Textarea
                        rows={2}
                        value={customRubric}
                        onChange={(e) => setCustomRubric(e.target.value)}
                        placeholder={
                          isVi
                            ? 'VD: Ý chính (5đ), dẫn chứng (3đ), diễn đạt mạch lạc (2đ)...'
                            : 'e.g., Key arguments (5pts), evidence (3pts), clarity (2pts)...'
                        }
                      />
                    )}

                    {aiSuggestion && (
                      <div className="rounded-control border border-border bg-surface/70 p-3 space-y-3">
                        <div className="flex items-center justify-between gap-2">
                          <span className="text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary">
                            {isVi ? 'Đề xuất từ AI (chưa lưu)' : 'AI Suggestion (not saved)'}
                          </span>
                          <Badge tone="accent">
                            {aiSuggestion.suggestedScore} / {aiSuggestion.maxScore}
                          </Badge>
                        </div>

                        <p className="text-ds-xs leading-relaxed text-fg whitespace-pre-wrap">
                          {aiSuggestion.feedback}
                        </p>

                        {aiSuggestion.strengths.length > 0 && (
                          <div className="space-y-1">
                            <div className="inline-flex items-center gap-1 text-ds-xs font-semibold text-success">
                              <ThumbsUp className="h-3 w-3" aria-hidden="true" />
                              {isVi ? 'Điểm mạnh' : 'Strengths'}
                            </div>
                            <ul className="list-disc pl-4 space-y-0.5 text-ds-xs text-fg-secondary">
                              {aiSuggestion.strengths.map((s, idx) => (
                                <li key={idx}>{s}</li>
                              ))}
                            </ul>
                          </div>
                        )}

                        {aiSuggestion.improvements.length > 0 && (
                          <div className="space-y-1">
                            <div className="inline-flex items-center gap-1 text-ds-xs font-semibold text-warning">
                              <ThumbsDown className="h-3 w-3" aria-hidden="true" />
                              {isVi ? 'Cần cải thiện' : 'Improvements'}
                            </div>
                            <ul className="list-disc pl-4 space-y-0.5 text-ds-xs text-fg-secondary">
                              {aiSuggestion.improvements.map((imp, idx) => (
                                <li key={idx}>{imp}</li>
                              ))}
                            </ul>
                          </div>
                        )}

                        <div className="flex flex-wrap items-center gap-1.5 pt-1 border-t border-border">
                          <Button
                            variant="secondary"
                            size="sm"
                            leftIcon={<Check className="h-3.5 w-3.5" />}
                            onClick={() => updateScore(String(aiSuggestion.suggestedScore))}
                          >
                            {isVi ? 'Áp dụng điểm' : 'Apply Score'}
                          </Button>
                          <Button
                            variant="secondary"
                            size="sm"
                            leftIcon={<Check className="h-3.5 w-3.5" />}
                            onClick={() => updateComment(aiSuggestion.feedback)}
                          >
                            {isVi ? 'Áp dụng nhận xét' : 'Apply Feedback'}
                          </Button>
                          <Button
                            variant="primary"
                            size="sm"
                            leftIcon={<Check className="h-3.5 w-3.5" />}
                            onClick={() => {
                              const nextScore = String(aiSuggestion.suggestedScore);
                              const nextComment = aiSuggestion.feedback;
                              setScoreInput(nextScore);
                              setCommentInput(nextComment);
                              saveEssayDraft(selectedItem.answerId, nextScore, nextComment);
                              setDraftRestored(true);
                              setDraftVersion((v) => v + 1);
                            }}
                          >
                            {isVi ? 'Áp dụng cả hai' : 'Apply Both'}
                          </Button>
                        </div>

                        <div className="text-[11px] text-fg-muted">
                          {aiSuggestion.provider} · {aiSuggestion.model} ·{' '}
                          {isVi
                            ? `Còn ${aiSuggestion.remainingQuota} lượt/tháng`
                            : `${aiSuggestion.remainingQuota} left/mo`}
                        </div>
                      </div>
                    )}
                  </div>
                ) : (
                  <div className="flex items-center justify-between gap-2 text-ds-xs text-fg-secondary">
                    <span>
                      {isVi
                        ? 'Nâng cấp gói Max để dùng AI gợi ý điểm và nhận xét.'
                        : 'Upgrade to Max to unlock AI score & feedback suggestions.'}
                    </span>
                    <Tooltip
                      content={
                        isVi ? 'Yêu cầu gói Max (ai.essay_assist)' : 'Requires Max plan (ai.essay_assist)'
                      }
                    >
                      <span className="inline-flex">
                        <Button variant="secondary" size="sm" disabled>
                          {isVi ? 'AI gợi ý điểm' : 'AI Suggest'}
                        </Button>
                      </span>
                    </Tooltip>
                  </div>
                )}
              </Card>

              {/* Comment Bank Quick-Insert Card */}
              <Card padding="md" className="space-y-3">
                <button
                  type="button"
                  onClick={() => setShowCommentBank((v) => !v)}
                  className="flex w-full items-center justify-between text-left"
                >
                  <span className="inline-flex items-center gap-2 text-ds-sm font-semibold text-fg">
                    <BookMarked className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                    {isVi ? 'Ngân hàng nhận xét nhanh' : 'Comment Bank'}
                  </span>
                  <span className="text-ds-xs text-fg-muted">
                    {(commentBankQuery.data ?? []).length}
                  </span>
                </button>

                {showCommentBank && (
                  <div className="space-y-2.5">
                    <Input
                      value={commentSearch}
                      onChange={(e) => setCommentSearch(e.target.value)}
                      placeholder={
                        isVi ? 'Tìm mẫu nhận xét...' : 'Search comment snippets...'
                      }
                      leftIcon={<Search className="h-3.5 w-3.5" />}
                    />

                    {commentBankQuery.isLoading ? (
                      <div className="text-ds-xs text-fg-muted py-2">
                        {isVi ? 'Đang tải ngân hàng nhận xét...' : 'Loading comment bank...'}
                      </div>
                    ) : filteredComments.length === 0 ? (
                      <div className="text-ds-xs text-fg-muted py-2">
                        {isVi
                          ? 'Chưa có mẫu nhận xét phù hợp.'
                          : 'No matching comment snippets.'}
                      </div>
                    ) : (
                      <div className="max-h-48 overflow-y-auto space-y-1.5 pr-0.5">
                        {filteredComments.map((entry) => (
                          <button
                            key={entry.id}
                            type="button"
                            onClick={() => appendCommentSnippet(entry.content)}
                            className="w-full text-left rounded-control border border-border bg-surface/50 px-3 py-2 transition-colors hover:bg-surface-hover group"
                          >
                            <div className="flex items-center justify-between gap-2">
                              <span className="text-ds-xs font-semibold text-fg truncate">
                                {entry.title}
                              </span>
                              <span className="inline-flex items-center gap-0.5 text-[11px] font-medium text-accent opacity-80 group-hover:opacity-100 shrink-0">
                                <Plus className="h-3 w-3" aria-hidden="true" />
                                {isVi ? 'Chèn' : 'Insert'}
                              </span>
                            </div>
                            <p className="mt-0.5 text-ds-xs text-fg-secondary line-clamp-2">
                              {entry.content}
                            </p>
                          </button>
                        ))}
                      </div>
                    )}
                  </div>
                )}
              </Card>
            </div>
          )}
        </div>
      )}
    </div>
  );
}
