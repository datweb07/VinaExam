import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { useToast } from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import type {
  PagedResult,
  QuestionApprovalStatus,
  QuestionDto,
  QuestionIssueReportDto,
  QuestionPassageDto,
  QuestionVersionDto,
  SubjectDto,
} from '../../../lib/types';
import type {
  BulkActionPayload,
  CreatePassagePayload,
  CreateSubjectPayload,
  CreateTopicPayload,
  ImportErrorItem,
  ImportQuestionsResponse,
  SaveQuestionPayload,
} from './types';

interface UseTeacherQuestionsDataParams {
  selectedSubjectId: string;
  difficultyFilter: string;
  approvalFilter: '' | QuestionApprovalStatus;
  tagFilter: string;
  search: string;
  page: number;
  selectedQuestionIds: string[];
  versionQuestionId: string | null;
  issuesOpen: boolean;
  passagesOpen: boolean;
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
  page,
  selectedQuestionIds,
  versionQuestionId,
  issuesOpen,
  passagesOpen,
  onBulkActionSuccess,
  onDeleteQuestionSuccess,
  onImportErrors,
}: UseTeacherQuestionsDataParams) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const subjectsQuery = useQuery({
    queryKey: ['subjects'],
    queryFn: async () => (await api.get<SubjectDto[]>('/subjects')).data,
  });

  const subjects = subjectsQuery.data ?? [];
  const activeSubject = subjects.find((s) => s.id === selectedSubjectId) ?? subjects[0];

  const questionsQuery = useQuery({
    queryKey: ['questions', activeSubject?.id, difficultyFilter, approvalFilter, tagFilter, search, page],
    queryFn: async () => {
      const params = new URLSearchParams({ page: String(page), pageSize: '15' });
      if (activeSubject?.id) params.set('subjectId', activeSubject.id);
      if (difficultyFilter) params.set('difficulty', difficultyFilter);
      if (approvalFilter) params.set('approvalStatus', approvalFilter);
      if (tagFilter.trim()) params.set('tag', tagFilter.trim());
      if (search.trim()) params.set('search', search.trim());
      return (await api.get<PagedResult<QuestionDto>>(`/questions?${params}`)).data;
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
      void queryClient.invalidateQueries({ queryKey: ['question-passages'] });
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
        });
      }
    },
    onSuccess: (_, variables) => {
      toast({
        tone: 'success',
        title: variables.editingQuestion ? t('questions.updated') : t('questions.created'),
      });
      void queryClient.invalidateQueries({ queryKey: ['questions'] });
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

  return {
    subjects,
    activeSubject,
    subjectsQuery,
    questionsQuery,
    versionsQuery,
    issueReportsQuery,
    passagesQuery,
    approveMutation,
    rejectMutation,
    bulkActionMutation,
    updateIssueMutation,
    createPassageMutation,
    saveQuestionMutation,
    deleteQuestionMutation,
    createSubjectMutation,
    createTopicMutation,
    handleUploadImage,
    handleImport,
  };
}
