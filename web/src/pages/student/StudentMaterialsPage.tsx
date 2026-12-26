import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, ExternalLink, FolderOpen, Search, Star, WifiOff } from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  Chip,
  EmptyState,
  ErrorState,
  Input,
  Progress,
  Switch,
  useToast,
} from '../../components/ui';
import { ResourceLink } from '../../features/center/ResourceLink';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import { cn } from '../../lib/cn';
import { readStudentOfflineCache, saveStudentOfflineCache } from '../../lib/studentOfflineCache';
import type { ClassGroupDto, MaterialType, StudentMaterialItemDto } from '../../lib/types';

export function StudentMaterialsPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { user } = useAuth();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [classFilter, setClassFilter] = useState('');
  const [typeFilter, setTypeFilter] = useState<'' | MaterialType>('');
  const [favoritesOnly, setFavoritesOnly] = useState(false);
  const [search, setSearch] = useState('');

  const classesQuery = useQuery({
    queryKey: ['student-materials-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const materialsQuery = useQuery({
    queryKey: ['student-all-materials', classFilter, typeFilter, favoritesOnly, search],
    queryFn: async () => {
      const params = new URLSearchParams();
      if (classFilter) params.set('classGroupId', classFilter);
      if (typeFilter) params.set('type', typeFilter);
      if (favoritesOnly) params.set('favoritesOnly', 'true');
      if (search.trim()) params.set('search', search.trim());
      const qs = params.toString();
      return (await api.get<StudentMaterialItemDto[]>(`/students/me/materials${qs ? `?${qs}` : ''}`)).data;
    },
  });

  const progressMutation = useMutation({
    mutationFn: async (payload: { materialId: string; isCompleted: boolean; isFavorite: boolean }) => {
      await api.put(`/students/me/materials/${payload.materialId}/progress`, {
        isCompleted: payload.isCompleted,
        isFavorite: payload.isFavorite,
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['student-all-materials'] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const classes = classesQuery.data ?? [];

  // Save full materials list to safe offline cache when loaded (ADR-064)
  useEffect(() => {
    if (!classFilter && !typeFilter && !favoritesOnly && !search.trim() && materialsQuery.data && user?.id) {
      saveStudentOfflineCache(user.tenantId, user.id, 'materials', materialsQuery.data);
    }
  }, [classFilter, typeFilter, favoritesOnly, search, materialsQuery.data, user?.id, user?.tenantId]);

  const offlineMaterialsFallback = useMemo(() => {
    if (!materialsQuery.isError || !user?.id) return null;
    const cached = readStudentOfflineCache<StudentMaterialItemDto[]>(user.tenantId, user.id, 'materials');
    if (!cached) return null;
    let filtered = cached.data;
    if (classFilter) filtered = filtered.filter((m) => m.classGroupId === classFilter);
    if (typeFilter) filtered = filtered.filter((m) => m.type === typeFilter);
    if (favoritesOnly) filtered = filtered.filter((m) => m.isFavorite);
    if (search.trim()) {
      const q = search.trim().toLowerCase();
      filtered = filtered.filter(
        (m) => m.title.toLowerCase().includes(q) || m.chapterName.toLowerCase().includes(q)
      );
    }
    return { savedAt: cached.savedAt, data: filtered };
  }, [materialsQuery.isError, user?.id, user?.tenantId, classFilter, typeFilter, favoritesOnly, search]);

  const materials = materialsQuery.data ?? offlineMaterialsFallback?.data ?? [];
  const completedCount = useMemo(() => materials.filter((m) => m.isCompleted).length, [materials]);
  const pct = materials.length > 0 ? Math.round((completedCount / materials.length) * 100) : 0;

  return (
    <div className="space-y-6">
      <div>
        <Breadcrumb
          items={[
            { label: t('nav.dashboard'), to: to('/student') },
            { label: t('nav.student.materials') },
          ]}
        />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">
          {t('studentPortal.modules.materials.title')}
        </h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">
          {t('studentPortal.modules.materials.description')}
        </p>
      </div>

      {/* Personal Reading Progress */}
      {materials.length > 0 && (
        <Card padding="sm" className="space-y-2">
          <div className="flex items-center justify-between text-ds-xs">
            <span className="font-semibold text-fg">{t('studentLms.materialProgressTitle')}</span>
            <span className="tabular-nums text-fg-secondary">
              {completedCount}/{materials.length} ({pct}%)
            </span>
          </div>
          <Progress value={pct} tone={pct === 100 ? 'success' : 'default'} />
        </Card>
      )}

      {/* Search & Filters */}
      <div className="space-y-3">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div className="w-full sm:max-w-xs">
            <Input
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              placeholder={t('studentLms.searchMaterialsPlaceholder')}
              leftIcon={<Search className="h-4 w-4" />}
            />
          </div>
          <Switch
            label={t('studentLms.favoritesOnly')}
            checked={favoritesOnly}
            onCheckedChange={setFavoritesOnly}
          />
        </div>

        <div className="flex flex-wrap gap-1.5">
          <Chip
            label={t('studentSchedule.allClasses')}
            selected={classFilter === ''}
            onClick={() => setClassFilter('')}
          />
          {classes.map((cls) => (
            <Chip
              key={cls.id}
              label={`${cls.name} (${cls.code})`}
              selected={classFilter === cls.id}
              onClick={() => setClassFilter(cls.id)}
            />
          ))}
        </div>

        <div className="flex flex-wrap gap-1.5">
          {(['', 'File', 'Video', 'Link'] as const).map((tp) => (
            <Chip
              key={tp || 'all-types'}
              label={tp ? tp : t('studentNotifications.allTypes')}
              selected={typeFilter === tp}
              onClick={() => setTypeFilter(tp as '' | MaterialType)}
            />
          ))}
        </div>
      </div>

      {offlineMaterialsFallback && (
        <div
          role="status"
          className="flex items-center gap-2 rounded-control border border-warning/30 bg-warning/10 px-3.5 py-2.5 text-ds-xs text-fg"
        >
          <WifiOff className="h-4 w-4 text-warning shrink-0" aria-hidden="true" />
          <span>
            {t('studentPwa.offlineMaterialsBanner', {
              time: new Date(offlineMaterialsFallback.savedAt).toLocaleString(intlLocale),
            })}
          </span>
        </div>
      )}

      {materialsQuery.isError && !offlineMaterialsFallback ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(materialsQuery.error)}
          onRetry={() => void materialsQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : materialsQuery.isLoading ? (
        <CardSkeleton rows={5} />
      ) : materials.length === 0 ? (
        <Card>
          <EmptyState
            icon={<FolderOpen className="h-5 w-5" />}
            title={t('studentLms.noMaterialsTitle')}
            description={t('studentLms.noMaterialsDesc')}
          />
        </Card>
      ) : (
        <div className="space-y-3">
          {materials.map((m) => (
            <Card key={m.materialId} padding="md" className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
              <div className="min-w-0 space-y-1">
                <div className="flex flex-wrap items-center gap-1.5">
                  <Badge tone="info">{m.className}</Badge>
                  <Badge tone="neutral">{m.chapterName}</Badge>
                  <Badge tone="neutral">{m.type}</Badge>
                  {m.isCompleted && (
                    <Badge tone="success" icon={<CheckCircle2 className="h-3 w-3" />}>
                      {t('studentLms.completedMaterial')}
                    </Badge>
                  )}
                </div>
                <h2 className="text-ds-sm font-semibold text-fg">{m.title}</h2>
                {m.description && <p className="text-ds-xs text-fg-secondary">{m.description}</p>}
              </div>

              <div className="flex flex-wrap items-center gap-2 shrink-0">
                <Button
                  variant="secondary"
                  size="sm"
                  leftIcon={<Star className={cn('h-3.5 w-3.5', m.isFavorite && 'fill-warning text-warning')} />}
                  onClick={() =>
                    progressMutation.mutate({
                      materialId: m.materialId,
                      isCompleted: m.isCompleted,
                      isFavorite: !m.isFavorite,
                    })
                  }
                >
                  {m.isFavorite ? t('studentLms.favorited') : t('studentLms.favorite')}
                </Button>

                <Button
                  variant="secondary"
                  size="sm"
                  leftIcon={<CheckCircle2 className="h-3.5 w-3.5" />}
                  onClick={() =>
                    progressMutation.mutate({
                      materialId: m.materialId,
                      isCompleted: !m.isCompleted,
                      isFavorite: m.isFavorite,
                    })
                  }
                >
                  {m.isCompleted ? t('studentLms.markUnread') : t('studentLms.markCompleted')}
                </Button>

                <ResourceLink
                  url={m.url}
                  name={m.title}
                  className="inline-flex h-8 items-center gap-1.5 rounded-pill bg-primary px-3.5 text-ds-xs font-medium text-primary-fg hover:bg-primary-hover"
                >
                  {t('studentLms.openMaterial')}
                  <ExternalLink className="h-3.5 w-3.5" aria-hidden="true" />
                </ResourceLink>
              </div>
            </Card>
          ))}
        </div>
      )}
    </div>
  );
}
