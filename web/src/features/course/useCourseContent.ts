import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import axios from 'axios';
import { useTranslation } from 'react-i18next';
import { useToast } from '../../components/ui';
import { api, extractErrorMessage } from '../../lib/api';
import { toOrderRequest } from './layout';
import type { ClassContent, ContentBulkAction, ContentChange, ContentItem, ContentSection } from './types';

export interface CourseViewer {
  classId: string;
  /** Child shown to a parent. */
  studentId?: string;
  /** Staff preview: read only, creates no progress. */
  asStudent?: boolean;
}

const viewerParams = ({ studentId, asStudent }: CourseViewer) => ({
  ...(studentId ? { studentId } : {}),
  ...(asStudent ? { asStudent: true } : {}),
});

export const courseKey = (viewer: CourseViewer) =>
  ['course-content', viewer.classId, viewer.studentId ?? '', Boolean(viewer.asStudent)] as const;

export function useCourseContent(viewer: CourseViewer) {
  return useQuery({
    queryKey: courseKey(viewer),
    queryFn: async () =>
      (await api.get<ClassContent>(`/classes/${viewer.classId}/content`, { params: viewerParams(viewer) })).data,
    enabled: Boolean(viewer.classId),
  });
}

export function useCourseItem(viewer: CourseViewer, itemId: string | null, enabled = true) {
  return useQuery({
    queryKey: [...courseKey(viewer), 'item', itemId],
    queryFn: async () =>
      (await api.get<ContentItem>(`/classes/${viewer.classId}/content/items/${itemId}`, { params: viewerParams(viewer) }))
        .data,
    enabled: Boolean(itemId) && enabled,
  });
}

interface EditRequest {
  method: 'post' | 'put' | 'delete';
  path: string;
  body?: Record<string, unknown>;
  params?: Record<string, unknown>;
}

/** Every change sends the version it was based on; a conflict reloads the page instead of overwriting a colleague. */
export function useCourseEditor(content: ClassContent | undefined, viewer: CourseViewer) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const base = `/classes/${viewer.classId}/content`;

  function refresh() {
    void queryClient.invalidateQueries({ queryKey: ['course-content', viewer.classId] });
    void queryClient.invalidateQueries({ queryKey: ['class-materials', viewer.classId] });
    void queryClient.invalidateQueries({ queryKey: ['class-assignments', viewer.classId] });
    void queryClient.invalidateQueries({ queryKey: ['course-candidates', viewer.classId] });
  }

  function reportError(error: unknown) {
    const isConflict = axios.isAxiosError(error) && error.response?.data?.errorCode === 'CONCURRENCY_CONFLICT';
    toast({
      tone: isConflict ? 'warning' : 'danger',
      title: isConflict ? t('course.conflictTitle') : t('common.somethingWentWrong'),
      description: isConflict ? t('course.conflictBody') : extractErrorMessage(error),
    });
    refresh();
  }

  const change = useMutation({
    mutationFn: async ({ method, path, body, params }: EditRequest) =>
      (
        await api.request<ContentChange>({
          method,
          url: `${base}${path}`,
          data: method === 'delete' ? undefined : { version: content?.version, ...body },
          params,
        })
      ).data,
    onSuccess: refresh,
    onError: reportError,
  });

  const reorder = useMutation({
    mutationFn: async (sections: ContentSection[]) =>
      (await api.put<ContentChange>(`${base}/order`, toOrderRequest(content!, sections))).data,
    onMutate: async (sections) => {
      await queryClient.cancelQueries({ queryKey: courseKey(viewer) });
      queryClient.setQueryData<ClassContent>(courseKey(viewer), (old) => (old ? { ...old, sections } : old));
    },
    onSuccess: (result) => {
      queryClient.setQueryData<ClassContent>(courseKey(viewer), (old) =>
        old ? { ...old, version: result.version } : old
      );
    },
    onError: reportError,
  });

  async function bulk(
    action: ContentBulkAction,
    target: { sectionIds?: string[]; itemIds?: string[]; targetSectionId?: string },
    version?: number
  ) {
    return change.mutateAsync({
      method: 'post',
      path: '/bulk',
      body: {
        ...(version ? { version } : {}),
        action,
        sectionIds: target.sectionIds ?? [],
        itemIds: target.itemIds ?? [],
        targetSectionId: target.targetSectionId,
      },
    });
  }

  /** Hide, show or remove, with an undo button that reverses exactly this step. */
  async function bulkWithUndo(action: 'Hide' | 'Show' | 'Remove', target: { sectionIds?: string[]; itemIds?: string[] }) {
    const count = (target.sectionIds?.length ?? 0) + (target.itemIds?.length ?? 0);
    const result = await bulk(action, target).catch(() => null);
    if (!result) return;
    const undo = action === 'Hide' ? 'Show' : action === 'Show' ? 'Hide' : 'Restore';
    toast({
      tone: 'success',
      title: t(`course.done${action}`, { count }),
      action: { label: t('course.undo'), onClick: () => void bulk(undo, target, result.version).catch(() => undefined) },
    });
  }

  return { change, reorder, bulk, bulkWithUndo, refresh, isBusy: change.isPending || reorder.isPending };
}

export type CourseEditor = ReturnType<typeof useCourseEditor>;

export function useItemProgress(viewer: CourseViewer) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async ({ itemId, isCompleted }: { itemId: string; isCompleted: boolean }) =>
      api.put(`/classes/${viewer.classId}/content/items/${itemId}/progress`, { isCompleted }),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['course-content', viewer.classId] });
      void queryClient.invalidateQueries({ queryKey: ['my-courses'] });
      void queryClient.invalidateQueries({ queryKey: ['student-all-materials'] });
    },
    onError: (error) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(error) }),
  });
}
