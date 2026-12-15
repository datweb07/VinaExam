import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useToast } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type {
  ArchiveToggleInput,
  AssignmentDto,
  ClassAnnouncementDto,
  ClassGradebookDto,
  ClassGroupDto,
  ClassSessionProgressDto,
  CloneClassContentInput,
  CloneClassContentResultDto,
  ContactBookEntryDto,
  CreateAnnouncementInput,
  CreateAssignmentInput,
  CreateMaterialInput,
  LearningMaterialDto,
  SessionLogbookEntryDto,
  SubmitAssignmentInput,
  UpdateAnnouncementInput,
  UpdateAssignmentInput,
  UpdateMaterialInput,
} from './types';

interface UseClassWorkspaceDataOptions {
  isStaff: boolean;
  isStudent: boolean;
}

export function useClassWorkspaceData({ isStaff, isStudent }: UseClassWorkspaceDataOptions) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const isVi = locale === 'vi';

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

  const logbookQuery = useQuery({
    queryKey: ['class-logbook', activeClassId],
    queryFn: async () =>
      (await api.get<SessionLogbookEntryDto[]>(`/classes/${activeClassId}/logbook`)).data,
    enabled: Boolean(activeClassId),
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

  // --- Announcements CRUD + Archive ---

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

  const updateAnnMutation = useMutation({
    mutationFn: async (input: UpdateAnnouncementInput) => {
      await api.put(`/announcements/${input.id}`, {
        title: input.title.trim(),
        content: input.content.trim(),
        isPinned: input.isPinned,
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['class-announcements', activeClassId] });
      toast({ tone: 'success', title: isVi ? 'Đã cập nhật thông báo' : 'Announcement updated' });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const archiveAnnMutation = useMutation({
    mutationFn: async (input: ArchiveToggleInput) => {
      await api.post(`/announcements/${input.id}/archive`, { archived: input.archived });
    },
    onSuccess: (_data, vars) => {
      void queryClient.invalidateQueries({ queryKey: ['class-announcements', activeClassId] });
      toast({
        tone: 'info',
        title: vars.archived
          ? isVi
            ? 'Đã lưu trữ thông báo'
            : 'Announcement archived'
          : isVi
            ? 'Đã bỏ lưu trữ thông báo'
            : 'Announcement unarchived',
      });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteAnnMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/announcements/${id}`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['class-announcements', activeClassId] });
      toast({ tone: 'info', title: isVi ? 'Đã xóa thông báo' : 'Announcement deleted' });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  // --- Materials CRUD + Archive ---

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

  const updateMaterialMutation = useMutation({
    mutationFn: async (input: UpdateMaterialInput) => {
      await api.put(`/materials/${input.id}`, {
        chapterName: input.chapterName.trim(),
        title: input.title.trim(),
        type: input.type,
        url: input.url.trim(),
        description: input.description?.trim() || null,
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['class-materials', activeClassId] });
      toast({ tone: 'success', title: isVi ? 'Đã cập nhật tài liệu' : 'Material updated' });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const archiveMaterialMutation = useMutation({
    mutationFn: async (input: ArchiveToggleInput) => {
      await api.post(`/materials/${input.id}/archive`, { archived: input.archived });
    },
    onSuccess: (_data, vars) => {
      void queryClient.invalidateQueries({ queryKey: ['class-materials', activeClassId] });
      toast({
        tone: 'info',
        title: vars.archived
          ? isVi
            ? 'Đã lưu trữ tài liệu'
            : 'Material archived'
          : isVi
            ? 'Đã bỏ lưu trữ tài liệu'
            : 'Material unarchived',
      });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteMaterialMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/materials/${id}`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['class-materials', activeClassId] });
      toast({ tone: 'info', title: isVi ? 'Đã xóa tài liệu' : 'Material deleted' });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  // --- Assignments CRUD + Archive + Submit ---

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

  const updateAsgMutation = useMutation({
    mutationFn: async (input: UpdateAssignmentInput) => {
      await api.put(`/assignments/${input.id}`, {
        title: input.title.trim(),
        description: input.description.trim() || null,
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['class-assignments', activeClassId] });
      toast({ tone: 'success', title: isVi ? 'Đã cập nhật bài tập' : 'Assignment updated' });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const archiveAsgMutation = useMutation({
    mutationFn: async (input: ArchiveToggleInput) => {
      await api.post(`/assignments/${input.id}/archive`, { archived: input.archived });
    },
    onSuccess: (_data, vars) => {
      void queryClient.invalidateQueries({ queryKey: ['class-assignments', activeClassId] });
      toast({
        tone: 'info',
        title: vars.archived
          ? isVi
            ? 'Đã lưu trữ bài tập'
            : 'Assignment archived'
          : isVi
            ? 'Đã bỏ lưu trữ bài tập'
            : 'Assignment unarchived',
      });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteAsgMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/assignments/${id}`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['class-assignments', activeClassId] });
      toast({ tone: 'info', title: isVi ? 'Đã xóa bài tập' : 'Assignment deleted' });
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

  // --- Clone Content from Another Class ---

  const cloneContentMutation = useMutation({
    mutationFn: async (input: CloneClassContentInput) =>
      (
        await api.post<CloneClassContentResultDto>(`/classes/${activeClassId}/clone-content`, {
          sourceClassGroupId: input.sourceClassGroupId,
          includeAnnouncements: input.includeAnnouncements,
          includeMaterials: input.includeMaterials,
          includeAssignments: input.includeAssignments,
          includeLessonPlan: input.includeLessonPlan,
        })
      ).data,
    onSuccess: (res) => {
      void queryClient.invalidateQueries({ queryKey: ['class-announcements', activeClassId] });
      void queryClient.invalidateQueries({ queryKey: ['class-materials', activeClassId] });
      void queryClient.invalidateQueries({ queryKey: ['class-assignments', activeClassId] });
      const total =
        res.announcementsCopied +
        res.materialsCopied +
        res.assignmentsCopied +
        res.lessonPlanItemsCopied;
      toast({
        tone: 'success',
        title: isVi ? 'Đã sao chép nội dung lớp học' : 'Class content cloned',
        description: isVi
          ? `Đã sao chép ${total} mục (${res.announcementsCopied} thông báo, ${res.materialsCopied} tài liệu, ${res.assignmentsCopied} bài tập, ${res.lessonPlanItemsCopied} bài giảng).`
          : `Copied ${total} items (${res.announcementsCopied} announcements, ${res.materialsCopied} materials, ${res.assignmentsCopied} assignments, ${res.lessonPlanItemsCopied} lesson plan items).`,
      });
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
    logbookQuery,
    acknowledgeContactBookMutation,
    postAnnMutation,
    updateAnnMutation,
    archiveAnnMutation,
    deleteAnnMutation,
    addMaterialMutation,
    updateMaterialMutation,
    archiveMaterialMutation,
    deleteMaterialMutation,
    createAsgMutation,
    updateAsgMutation,
    archiveAsgMutation,
    deleteAsgMutation,
    submitAsgMutation,
    cloneContentMutation,
    handleExportGradebookCsv,
  };
}
