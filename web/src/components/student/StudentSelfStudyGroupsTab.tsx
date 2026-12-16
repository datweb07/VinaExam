import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Copy, KeyRound, LogOut, Plus, Users } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  CardSkeleton,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Textarea,
  useToast,
} from '../ui';
import { api, extractErrorMessage } from '../../lib/api';
import type { SelfStudyGroupDto } from '../../lib/types';

interface Props {
  classGroupId: string;
}

export function StudentSelfStudyGroupsTab({ classGroupId }: Props) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [createOpen, setCreateOpen] = useState(false);
  const [name, setName] = useState('');
  const [studyGoal, setStudyGoal] = useState('');
  const [maxMembers, setMaxMembers] = useState('6');
  const [joinCode, setJoinCode] = useState('');

  const groupsQuery = useQuery({
    queryKey: ['student-self-study-groups', classGroupId],
    queryFn: async () =>
      (await api.get<SelfStudyGroupDto[]>(`/students/me/classes/${classGroupId}/self-study-groups`)).data,
    enabled: Boolean(classGroupId),
  });

  const createMutation = useMutation({
    mutationFn: async () =>
      (
        await api.post<SelfStudyGroupDto>(`/students/me/classes/${classGroupId}/self-study-groups`, {
          name: name.trim(),
          studyGoal: studyGoal.trim() || null,
          maxMembers: Math.min(20, Math.max(2, Number(maxMembers) || 6)),
        })
      ).data,
    onSuccess: () => {
      setCreateOpen(false);
      setName('');
      setStudyGoal('');
      void queryClient.invalidateQueries({ queryKey: ['student-self-study-groups', classGroupId] });
      toast({ tone: 'success', title: t('studentPhase9.selfStudyCreated') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const joinMutation = useMutation({
    mutationFn: async () =>
      (await api.post<SelfStudyGroupDto>('/students/me/self-study-groups/join', { joinCode: joinCode.trim() })).data,
    onSuccess: () => {
      setJoinCode('');
      void queryClient.invalidateQueries({ queryKey: ['student-self-study-groups', classGroupId] });
      toast({ tone: 'success', title: t('studentPhase9.selfStudyJoined') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const leaveMutation = useMutation({
    mutationFn: async (groupId: string) => {
      await api.delete(`/students/me/self-study-groups/${groupId}/leave`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['student-self-study-groups', classGroupId] });
      toast({ tone: 'success', title: t('studentPhase9.selfStudyLeft') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  if (groupsQuery.isLoading) {
    return <CardSkeleton />;
  }

  if (groupsQuery.isError) {
    return (
      <ErrorState
        title={t('common.somethingWentWrong')}
        description={extractErrorMessage(groupsQuery.error)}
        onRetry={() => void groupsQuery.refetch()}
      />
    );
  }

  const groups = groupsQuery.data ?? [];

  return (
    <div className="space-y-4">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h3 className="font-semibold text-ds-md text-fg-primary">{t('studentPhase9.selfStudyTitle')}</h3>
          <p className="text-ds-xs text-fg-secondary">{t('studentPhase9.selfStudyPrivacyNote')}</p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <div className="flex items-center gap-1.5">
            <Input
              aria-label={t('studentPhase9.selfStudyJoinCodeLabel')}
              placeholder={t('studentPhase9.selfStudyJoinCodePlaceholder')}
              value={joinCode}
              onChange={(e) => setJoinCode(e.target.value.toUpperCase())}
              className="w-36"
            />
            <Button
              size="sm"
              variant="secondary"
              leftIcon={<KeyRound className="h-3.5 w-3.5" />}
              disabled={!joinCode.trim()}
              loading={joinMutation.isPending}
              onClick={() => joinMutation.mutate()}
            >
              {t('studentPhase9.selfStudyJoinBtn')}
            </Button>
          </div>
          <Button
            size="sm"
            variant="accent"
            leftIcon={<Plus className="h-4 w-4" />}
            onClick={() => setCreateOpen(true)}
          >
            {t('studentPhase9.selfStudyCreateBtn')}
          </Button>
        </div>
      </div>

      {groups.length === 0 ? (
        <EmptyState
          icon={<Users className="h-7 w-7" />}
          title={t('studentPhase9.selfStudyEmptyTitle')}
          description={t('studentPhase9.selfStudyEmptyDesc')}
        />
      ) : (
        <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
          {groups.map((g) => (
            <Card key={g.id} className="space-y-3">
              <div className="flex items-start justify-between gap-2">
                <div>
                  <h4 className="font-semibold text-ds-sm text-fg-primary">{g.name}</h4>
                  {g.studyGoal && <p className="text-ds-xs text-fg-secondary mt-0.5">{g.studyGoal}</p>}
                </div>
                <Badge tone={g.isMember ? 'success' : 'neutral'}>
                  {g.members.length}/{g.maxMembers}
                </Badge>
              </div>

              {g.isMember && g.joinCode && (
                <div className="flex items-center justify-between rounded-ds-sm border border-border-subtle bg-surface-subtle px-2.5 py-1.5 text-ds-xs">
                  <span>
                    {t('studentPhase9.selfStudyInviteCode')}: <strong className="font-mono">{g.joinCode}</strong>
                  </span>
                  <Button
                    size="sm"
                    variant="text"
                    leftIcon={<Copy className="h-3.5 w-3.5" />}
                    onClick={() => {
                      void navigator.clipboard?.writeText(g.joinCode!);
                      toast({ tone: 'success', title: t('common.copied') });
                    }}
                  >
                    {t('common.copy')}
                  </Button>
                </div>
              )}

              <div className="flex flex-wrap gap-1.5">
                {g.members.map((m) => (
                  <Badge key={m.studentId} tone={m.isLeader ? 'info' : 'neutral'}>
                    {m.fullName}
                    {m.isLeader ? ` (${t('studentPhase9.selfStudyLeader')})` : ''}
                  </Badge>
                ))}
              </div>

              {g.isMember && (
                <div className="flex justify-end">
                  <Button
                    size="sm"
                    variant="text"
                    leftIcon={<LogOut className="h-3.5 w-3.5" />}
                    loading={leaveMutation.isPending}
                    onClick={() => leaveMutation.mutate(g.id)}
                  >
                    {t('studentPhase9.selfStudyLeaveBtn')}
                  </Button>
                </div>
              )}
            </Card>
          ))}
        </div>
      )}

      <Dialog
        open={createOpen}
        onOpenChange={setCreateOpen}
        title={t('studentPhase9.selfStudyCreateTitle')}
      >
        <div className="space-y-3">
          <Input
            label={t('studentPhase9.selfStudyNameLabel')}
            value={name}
            onChange={(e) => setName(e.target.value)}
            maxLength={120}
            required
          />
          <Textarea
            label={t('studentPhase9.selfStudyGoalLabel')}
            value={studyGoal}
            onChange={(e) => setStudyGoal(e.target.value)}
            rows={2}
            maxLength={400}
          />
          <Input
            label={t('studentPhase9.selfStudyMaxMembersLabel')}
            type="number"
            min={2}
            max={20}
            value={maxMembers}
            onChange={(e) => setMaxMembers(e.target.value)}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setCreateOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button
              variant="accent"
              disabled={!name.trim()}
              loading={createMutation.isPending}
              onClick={() => createMutation.mutate()}
            >
              {t('studentPhase9.selfStudyCreateBtn')}
            </Button>
          </div>
        </div>
      </Dialog>
    </div>
  );
}
