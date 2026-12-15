import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useToast } from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import type {
  AssignmentDto,
  ClassAnnouncementDto,
  ClassGradebookDto,
  ClassGroupDto,
  ClassSessionProgressDto,
  ContactBookEntryDto,
  CreateAnnouncementInput,
  CreateAssignmentInput,
  CreateMaterialInput,
  LearningMaterialDto,
  SubmitAssignmentInput,
} from './types';

interface UseClassWorkspaceDataOptions {
  isStaff: boolean;
  isStudent: boolean;
}

export function useClassWorkspaceData({ isStaff, isStudent }: UseClassWorkspaceDataOptions) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [selectedClassId, setSelectedClassId] = useState('');

  const classesQuery = useQuery({
    queryKey: ['workspace-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const classes = classesQuery.data ?? [];
  const activeClassId = selectedClassId || classes[0]?.id || '';

  const announcementsQuery = useQuery({
    queryKey: ['class-announcements', activeClassId],
    queryFn: async () => (await api.get<ClassAnnouncementDto[]>(`/classes/${activeClassId}/announcements`)).data,
    enabled: Boolean(activeClassId),
  });

  const materialsQuery = useQuery({
    queryKey: ['class-materials', activeClassId],
    queryFn: async () => (await api.get<LearningMaterialDto[]>(`/classes/${activeClassId}/materials`)).data,
    enabled: Boolean(activeClassId),
  });

  const assignmentsQuery = useQuery({
    queryKey: ['class-assignments', activeClassId],
    queryFn: async () => (await api.get<AssignmentDto[]>(`/classes/${activeClassId}/assignments`)).data,
    enabled: Boolean(activeClassId),
  });

  const gradebookQuery = useQuery({
    queryKey: ['class-gradebook', activeClassId],
    queryFn: async () => (await api.get<ClassGradebookDto>(`/classes/${activeClassId}/gradebook`)).data,
    enabled: Boolean(activeClassId) && isStaff,
  });

  const sessionProgressQuery = useQuery({
    queryKey: ['class-session-progress', activeClassId],
    queryFn: async () =>
      (await api.get<ClassSessionProgressDto>(`/classes/${activeClassId}/session-progress`)).data,
    enabled: Boolean(activeClassId),
  });

  const contactBookQuery = useQuery({
    queryKey: ['class-contact-book', activeClassId],
    queryFn: async () =>
      (await api.get<ContactBookEntryDto[]>(`/classes/${activeClassId}/contact-book`)).data,
    enabled: Boolean(activeClassId) && isStudent,
  });

  const acknowledgeContactBookMutation = useMutation({
    mutationFn: async (entryId: string) => {
      await api.post(`/contact-book/${entryId}/acknowledge`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['class-contact-book', activeClassId] });
      toast({ tone: 'success', title: t('studentWorkspace.acknowledgedSuccess') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const postAnnMutation = useMutation({
    mutationFn: async (input: CreateAnnouncementInput) => {
      await api.post(`/classes/${activeClassId}/announcements`, {
        title: input.title.trim(),
        content: input.content.trim(),
        isPinned: input.isPinned,
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['class-announcements', activeClassId] });
      toast({ tone: 'success', title: t('common.save') });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const addMaterialMutation = useMutation({
    mutationFn: async (input: CreateMaterialInput) => {
      await api.post(`/classes/${activeClassId}/materials`, {
        chapterName: input.chapterName.trim(),
        title: input.title.trim(),
        type: input.type,
        url: input.url.trim(),
        description: null,
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['class-materials', activeClassId] });
      toast({ tone: 'success', title: t('common.save') });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const createAsgMutation = useMutation({
    mutationFn: async (input: CreateAssignmentInput) => {
      await api.post(`/classes/${activeClassId}/assignments`, {
        title: input.title.trim(),
        description: input.description.trim() || null,
        dueAt: new Date(input.dueAt).toISOString(),
        maxScore: input.maxScore,
        allowLateSubmission: input.allowLateSubmission,
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['class-assignments', activeClassId] });
      toast({ tone: 'success', title: t('common.save') });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const submitAsgMutation = useMutation({
    mutationFn: async (input: SubmitAssignmentInput) => {
      await api.post(`/assignments/${input.assignmentId}/submissions`, {
        textContent: input.textContent.trim(),
        fileUrl: null,
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['class-assignments', activeClassId] });
      toast({ tone: 'success', title: t('workspace.submittedSuccess') });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  async function handleExportGradebookCsv() {
    if (!activeClassId) return;
    try {
      const res = await api.get<Blob>(`/classes/${activeClassId}/gradebook/csv`, { responseType: 'blob' });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = `gradebook-${activeClassId}.csv`;
      a.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    }
  }

  return {
    selectedClassId,
    setSelectedClassId,
    classes,
    activeClassId,
    classesQuery,
    announcementsQuery,
    materialsQuery,
    assignmentsQuery,
    gradebookQuery,
    sessionProgressQuery,
    contactBookQuery,
    acknowledgeContactBookMutation,
    postAnnMutation,
    addMaterialMutation,
    createAsgMutation,
    submitAsgMutation,
    handleExportGradebookCsv,
  };
}
