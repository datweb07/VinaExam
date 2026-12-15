import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { useToast } from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import type { ClassGroupDto, ExamSummaryDto, PagedResult, SubjectDto } from '../../../lib/types';

export function useTeacherExamsData(showArchived: boolean) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const subjectsQuery = useQuery({
    queryKey: ['subjects'],
    queryFn: async () => (await api.get<SubjectDto[]>('/subjects')).data,
  });

  const examsQuery = useQuery({
    queryKey: ['teacher-exams', showArchived],
    queryFn: async () =>
      (await api.get<PagedResult<ExamSummaryDto>>(`/exams?page=1&pageSize=50&includeArchived=${showArchived}`)).data,
  });

  const classesQuery = useQuery({
    queryKey: ['teacher-exam-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const duplicateMutation = useMutation({
    mutationFn: async (examId: string) => {
      await api.post(`/exams/${examId}/duplicate`, {});
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('phase21.duplicateSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const archiveMutation = useMutation({
    mutationFn: async ({ examId, archive }: { examId: string; archive: boolean }) => {
      await api.post(`/exams/${examId}/${archive ? 'archive' : 'unarchive'}`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const unpublishMutation = useMutation({
    mutationFn: async (examId: string) => {
      await api.post(`/exams/${examId}/unpublish`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteExamMutation = useMutation({
    mutationFn: async (examId: string) => {
      await api.delete(`/exams/${examId}`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const publishMutation = useMutation({
    mutationFn: async (examId: string) => {
      await api.post(`/exams/${examId}/publish`);
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('exams.teacher.publishedSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  return {
    subjectsQuery,
    examsQuery,
    classesQuery,
    duplicateMutation,
    archiveMutation,
    unpublishMutation,
    deleteExamMutation,
    publishMutation,
  };
}
