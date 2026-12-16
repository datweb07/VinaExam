import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useToast } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { useAuth } from '../../../lib/auth';
import type {
  PagedResult,
  QuestionApprovalStatus,
  QuestionIssueReportDto,
  QuestionPassageDto,
  QuestionVersionDto,
  SubjectDto,
} from '../../../lib/types';
import type {
  BulkActionPayload,
  BulkPracticeToggleResultDto,
  CreatePassagePayload,
  CreateSubjectPayload,
  CreateTopicPayload,
  ImportErrorItem,
  ImportQuestionsResponse,
  Phase5QuestionDto,
  QuestionFolderDto,
  QuestionReviewCandidateDto,
  QuestionShareScope,
  SaveQuestionPayload,
  UpdatePassagePayload,
  UpsertFolderPayload,
} from './types';

interface UseTeacherQuestionsDataParams {
  selectedSubjectId: string;
  difficultyFilter: string;
  approvalFilter: '' | QuestionApprovalStatus;
  tagFilter: string;
  search: string;
  folderIdFilter: string;
  shareScopeFilter: '' | QuestionShareScope;
  practiceFilter: '' | 'true' | 'false';
  page: number;
  selectedQuestionIds: string[];
  versionQuestionId: string | null;
  issuesOpen: boolean;
  passagesOpen: boolean;
  reviewCandidatesOpen: boolean;
  onBulkActionSuccess: () => void;
  onDeleteQuestionSuccess: () => void;
  onImportErrors: (errors: ImportErrorItem[]) => void;
}

export function useTeacherQuestionsData({
  selectedSubjectId,
  difficultyFilter,
  approvalFilter,
  tagFilter,
  search,
  folderIdFilter,
  shareScopeFilter,
  practiceFilter,
  page,
  selectedQuestionIds,
  versionQuestionId,
  issuesOpen,
  passagesOpen,
  reviewCandidatesOpen,
  onBulkActionSuccess,
  onDeleteQuestionSuccess,
  onImportErrors,
}: UseTeacherQuestionsDataParams) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const isEn = locale === 'en';
  const { user } = useAuth();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const [isExportingCsv, setIsExportingCsv] = useState(false);

  const entitlementsQuery = useQuery({
    queryKey: ['tenant-entitlements', user?.tenantSlug ?? 'default'],
    queryFn: async () =>
      (await api.get<{ features?: string[] }>('/tenants/entitlements')).data,
    enabled: Boolean(user) && user?.role !== 'SuperAdmin',
    staleTime: 60_000,
  });

  const hasItemAnalysis =
    user?.role === 'SuperAdmin' ||
    Boolean(entitlementsQuery.data?.features?.includes('analytics.item_analysis'));

  const subjectsQuery = useQuery({
    queryKey: ['subjects'],
    queryFn: async () => (await api.get<SubjectDto[]>('/subjects')).data,
  });

  const subjects = subjectsQuery.data ?? [];
  const activeSubject = subjects.find((s) => s.id === selectedSubjectId) ?? subjects[0];

  const foldersQuery = useQuery({
    queryKey: ['question-folders', activeSubject?.id],
    queryFn: async () =>
      (
        await api.get<QuestionFolderDto[]>(
          `/questions/folders${activeSubject?.id ? `?subjectId=${activeSubject.id}` : ''}`
        )
      ).data,
    enabled: Boolean(activeSubject?.id),
  });

  const questionsQuery = useQuery({
    queryKey: [
      'questions',
      activeSubject?.id,
      difficultyFilter,
      approvalFilter,
      tagFilter,
      search,
      folderIdFilter,
      shareScopeFilter,
      practiceFilter,
      page,
    ],
    queryFn: async () => {
      const params = new URLSearchParams({ page: String(page), pageSize: '15' });
      if (activeSubject?.id) params.set('subjectId', activeSubject.id);
      if (difficultyFilter) params.set('difficulty', difficultyFilter);
      if (approvalFilter) params.set('approvalStatus', approvalFilter);
      if (tagFilter.trim()) params.set('tag', tagFilter.trim());
      if (search.trim()) params.set('search', search.trim());
      if (folderIdFilter) params.set('folderId', folderIdFilter);
      if (shareScopeFilter) params.set('shareScope', shareScopeFilter);
      if (practiceFilter) params.set('isPracticeEligible', practiceFilter);
      return (await api.get<PagedResult<Phase5QuestionDto>>(`/questions?${params}`)).data;
    },
  });

  const versionsQuery = useQuery({
    queryKey: ['question-versions', versionQuestionId],
    queryFn: async () => (await api.get<QuestionVersionDto[]>(`/questions/${versionQuestionId}/versions`)).data,
    enabled: Boolean(versionQuestionId),
  });

  const issueReportsQuery = useQuery({
    queryKey: ['question-issue-reports'],
    queryFn: async () => (await api.get<QuestionIssueReportDto[]>('/questions/issue-reports')).data,
    enabled: issuesOpen,
  });

  const passagesQuery = useQuery({
    queryKey: ['question-passages', activeSubject?.id],
    queryFn: async () =>
      (
        await api.get<QuestionPassageDto[]>(
          `/passages${activeSubject?.id ? `?subjectId=${activeSubject.id}` : ''}`
        )
      ).data,
    enabled: passagesOpen,
  });

  const reviewCandidatesQuery = useQuery({
    queryKey: ['question-review-candidates', activeSubject?.id],
    queryFn: async () =>
      (
        await api.get<QuestionReviewCandidateDto[]>(
          `/questions/review-candidates${activeSubject?.id ? `?subjectId=${activeSubject.id}` : ''}`
        )
      ).data,
    enabled: reviewCandidatesOpen && hasItemAnalysis,
  });

  const approveMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/questions/${id}/approve`, {});
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['questions'] }),
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const rejectMutation = useMutation({
    mutationFn: async ({ id, reason }: { id: string; reason: string }) => {
      await api.post(`/questions/${id}/reject`, { reason });
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['questions'] }),
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const bulkActionMutation = useMutation({
    mutationFn: async (payload: BulkActionPayload) => {
      await api.post('/questions/bulk-action', {
        questionIds: selectedQuestionIds,
        ...payload,
      });
    },
    onSuccess: () => {
      onBulkActionSuccess();
      void queryClient.invalidateQueries({ queryKey: ['questions'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const bulkPracticeMutation = useMutation({
    mutationFn: async (isPracticeEligible: boolean) => {
      const { data } = await api.post<BulkPracticeToggleResultDto>('/questions/bulk-practice', {
        questionIds: selectedQuestionIds,
        isPracticeEligible,
      });
      return { data, isPracticeEligible };
    },
    onSuccess: ({ data, isPracticeEligible }) => {
      onBulkActionSuccess();
      void queryClient.invalidateQueries({ queryKey: ['questions'] });
      toast({
        tone: 'success',
        title: isEn
          ? `${isPracticeEligible ? 'Enabled' : 'Disabled'} practice for ${data.updatedCount} question(s)`
          : `Đã ${isPracticeEligible ? 'bật' : 'tắt'} luyện tập cho ${data.updatedCount} câu hỏi`,
      });
      if (data.openExamWarningQuestionIds.length > 0) {
        toast({
          tone: 'warning',
          title: isEn ? 'Open exam pool warning' : 'Cảnh báo đề thi đang mở',
          description: isEn
            ? `${data.openExamWarningQuestionIds.length} question(s) belong to an active open exam pool. Students may see them in practice.`
            : `${data.openExamWarningQuestionIds.length} câu hỏi đang thuộc ma trận đề thi đang mở. Học sinh có thể gặp lại trong chế độ luyện tập.`,
        });
      }
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const duplicateQuestionMutation = useMutation({
    mutationFn: async (id: string) => {
      return (await api.post<Phase5QuestionDto>(`/questions/${id}/duplicate`, {})).data;
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: isEn ? 'Question duplicated as private draft' : 'Đã nhân bản câu hỏi (nháp riêng tư)',
      });
      void queryClient.invalidateQueries({ queryKey: ['questions'] });
      void queryClient.invalidateQueries({ queryKey: ['question-folders'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const upsertFolderMutation = useMutation({
    mutationFn: async ({ folderId, name, subjectId, shareScope }: UpsertFolderPayload) => {
      const body = {
        name: name.trim(),
        subjectId: subjectId ?? activeSubject?.id ?? null,
        shareScope,
      };
      if (folderId) {
        return (await api.put<QuestionFolderDto>(`/questions/folders/${folderId}`, body)).data;
      }
      return (await api.post<QuestionFolderDto>('/questions/folders', body)).data;
    },
    onSuccess: (_, variables) => {
      toast({
        tone: 'success',
        title: variables.folderId
          ? isEn
            ? 'Folder updated'
            : 'Đã cập nhật thư mục'
          : isEn
            ? 'Folder created'
            : 'Đã tạo thư mục',
      });
      void queryClient.invalidateQueries({ queryKey: ['question-folders'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteFolderMutation = useMutation({
    mutationFn: async (folderId: string) => {
      await api.delete(`/questions/folders/${folderId}`);
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: isEn ? 'Folder deleted' : 'Đã xóa thư mục',
      });
      void queryClient.invalidateQueries({ queryKey: ['question-folders'] });
      void queryClient.invalidateQueries({ queryKey: ['questions'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const updateIssueMutation = useMutation({
    mutationFn: async ({ id, status }: { id: string; status: 'Resolved' | 'Dismissed' }) => {
      await api.patch(`/questions/issue-reports/${id}`, { status });
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['question-issue-reports'] }),
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const createPassageMutation = useMutation({
    mutationFn: async ({ title, content, audioUrl }: CreatePassagePayload) => {
      if (!activeSubject || !activeSubject.topics[0]) return;
      await api.post('/passages', {
        subjectId: activeSubject.id,
        topicId: activeSubject.topics[0].id,
        title: title.trim(),
        content: content.trim(),
        audioUrl: audioUrl.trim() || null,
      });
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: isEn ? 'Passage created' : 'Đã tạo đoạn văn',
      });
      void queryClient.invalidateQueries({ queryKey: ['question-passages'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const updatePassageMutation = useMutation({
    mutationFn: async ({ id, topicId, title, content, audioUrl, imageUrl }: UpdatePassagePayload) => {
      await api.put(`/passages/${id}`, {
        topicId,
        title: title.trim(),
        content: content.trim(),
        audioUrl: audioUrl.trim() || null,
        imageUrl: imageUrl ?? null,
      });
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: isEn ? 'Passage updated' : 'Đã cập nhật đoạn văn',
      });
      void queryClient.invalidateQueries({ queryKey: ['question-passages'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deletePassageMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/passages/${id}`);
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: isEn ? 'Passage deleted' : 'Đã xóa đoạn văn',
      });
      void queryClient.invalidateQueries({ queryKey: ['question-passages'] });
      void queryClient.invalidateQueries({ queryKey: ['questions'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const saveQuestionMutation = useMutation({
    mutationFn: async ({
      editingQuestion,
      subjectId,
      topicId,
      difficulty,
      type,
      content,
      explanation,
      tags,
      options,
      isPracticeEligible,
      folderId,
      shareScope,
      audioUrl,
      maxAudioPlays,
    }: SaveQuestionPayload) => {
      if (!subjectId || !topicId) throw new Error('Subject and topic are required.');

      const cleanedOptions =
        type === 'Essay'
          ? []
          : options
              .map((o) => ({
                content: o.content.trim(),
                isCorrect:
                  type === 'FillInTheBlank' || type === 'Matching' || type === 'Ordering'
                    ? true
                    : o.isCorrect,
              }))
              .filter((o) => o.content.length > 0);
      const parsedTags = tags
        .split(',')
        .map((x) => x.trim())
        .filter(Boolean);

      const normalizedAudioUrl = audioUrl.trim() || null;
      const clampedMaxAudioPlays = Math.min(10, Math.max(1, Math.round(maxAudioPlays || 2)));

      if (editingQuestion) {
        await api.put(`/questions/${editingQuestion.id}`, {
          topicId,
          difficulty,
          type,
          content: content.trim(),
          imageUrl: editingQuestion.imageUrl ?? null,
          explanation: explanation.trim() || null,
          options: cleanedOptions,
          tags: parsedTags,
          isPracticeEligible,
          folderId: folderId || null,
          shareScope,
          audioUrl: normalizedAudioUrl,
          maxAudioPlays: clampedMaxAudioPlays,
        });
      } else {
        await api.post('/questions', {
          subjectId,
          topicId,
          difficulty,
          type,
          content: content.trim(),
          explanation: explanation.trim() || null,
          options: cleanedOptions,
          tags: parsedTags,
          isPracticeEligible,
          folderId: folderId || null,
          shareScope,
          audioUrl: normalizedAudioUrl,
          maxAudioPlays: clampedMaxAudioPlays,
        });
      }
    },
    onSuccess: (_, variables) => {
      toast({
        tone: 'success',
        title: variables.editingQuestion ? t('questions.updated') : t('questions.created'),
      });
      void queryClient.invalidateQueries({ queryKey: ['questions'] });
      void queryClient.invalidateQueries({ queryKey: ['question-folders'] });
    },
  });

  const deleteQuestionMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/questions/${id}`);
    },
    onSuccess: () => {
      onDeleteQuestionSuccess();
      toast({ tone: 'success', title: t('questions.deleted') });
      void queryClient.invalidateQueries({ queryKey: ['questions'] });
      void queryClient.invalidateQueries({ queryKey: ['question-folders'] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const createSubjectMutation = useMutation({
    mutationFn: async ({ code, name }: CreateSubjectPayload) => {
      await api.post('/subjects', { code: code.trim(), name: name.trim() });
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('questions.subjectCreated') });
      void queryClient.invalidateQueries({ queryKey: ['subjects'] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const createTopicMutation = useMutation({
    mutationFn: async ({ name, description }: CreateTopicPayload) => {
      if (!activeSubject) return;
      await api.post(`/subjects/${activeSubject.id}/topics`, {
        name: name.trim(),
        description: description.trim() || null,
      });
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('questions.topicCreated') });
      void queryClient.invalidateQueries({ queryKey: ['subjects'] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  async function handleUploadImage(questionId: string, file: File | undefined) {
    if (!file) return;
    const form = new FormData();
    form.append('file', file);
    try {
      await api.post(`/questions/${questionId}/image`, form, {
        headers: { 'Content-Type': 'multipart/form-data' },
      });
      toast({ tone: 'success', title: t('questions.imageUploaded') });
      void queryClient.invalidateQueries({ queryKey: ['questions'] });
    } catch (err) {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    }
  }

  async function handleImport(file: File | undefined) {
    if (!file || !activeSubject) return;
    onImportErrors([]);
    const form = new FormData();
    form.append('file', file);
    try {
      const { data } = await api.post<ImportQuestionsResponse>(
        `/questions/import?subjectId=${activeSubject.id}`,
        form,
        {
          headers: { 'Content-Type': 'multipart/form-data' },
        }
      );
      if (data.failedCount > 0) {
        onImportErrors(data.errors);
      } else {
        toast({ tone: 'success', title: t('questions.importSuccess', { count: data.importedCount }) });
        void queryClient.invalidateQueries({ queryKey: ['questions'] });
      }
    } catch (err) {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    }
  }

  async function handleExportCsv() {
    if (!hasItemAnalysis) return;
    setIsExportingCsv(true);
    try {
      const response = await api.get<Blob>(
        `/questions/export${activeSubject?.id ? `?subjectId=${activeSubject.id}` : ''}`,
        { responseType: 'blob' }
      );
      const blob = new Blob([response.data], { type: 'text/csv;charset=utf-8;' });
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      const code = activeSubject?.code?.replace(/[^a-zA-Z0-9_-]/g, '') || 'all';
      a.download = `questions-${code}.csv`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
      toast({
        tone: 'success',
        title: isEn ? 'Questions exported to CSV' : 'Đã xuất ngân hàng câu hỏi ra CSV',
      });
    } catch (err) {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    } finally {
      setIsExportingCsv(false);
    }
  }

  function handleDownloadImportTemplate() {
    const sampleTopic = activeSubject?.topics[0]?.name ?? 'Algebra';
    const csvLines = [
      'Topic,Difficulty,Type,Content,OptionA,OptionB,OptionC,OptionD,CorrectAnswers,Explanation,ImageUrl',
      `"${sampleTopic.replace(/"/g, '""')}",Easy,SingleChoice,"What is 2 + 2?",3,4,5,6,B,"2 + 2 = 4",`,
    ];
    const bom = '\uFEFF';
    const blob = new Blob([bom + csvLines.join('\r\n')], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'question-import-template.csv';
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
  }

  return {
    subjects,
    activeSubject,
    hasItemAnalysis,
    isExportingCsv,
    subjectsQuery,
    foldersQuery,
    questionsQuery,
    versionsQuery,
    issueReportsQuery,
    passagesQuery,
    reviewCandidatesQuery,
    approveMutation,
    rejectMutation,
    bulkActionMutation,
    bulkPracticeMutation,
    duplicateQuestionMutation,
    upsertFolderMutation,
    deleteFolderMutation,
    updateIssueMutation,
    createPassageMutation,
    updatePassageMutation,
    deletePassageMutation,
    saveQuestionMutation,
    deleteQuestionMutation,
    createSubjectMutation,
    createTopicMutation,
    handleUploadImage,
    handleImport,
    handleExportCsv,
    handleDownloadImportTemplate,
  };
}
