import { useQuery } from '@tanstack/react-query';
import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { api } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import type { ChildOverviewDto } from '../../lib/types';

export type SelectedChildValue = 'all' | string;

interface ParentChildContextValue {
  children: ChildOverviewDto[];
  selectedChildId: SelectedChildValue;
  selectedChild: ChildOverviewDto | null;
  setSelectedChildId: (id: SelectedChildValue) => void;
  isLoading: boolean;
  isError: boolean;
  refetch: () => void;
}

const ParentChildContext = createContext<ParentChildContextValue | null>(null);

function storageKey(parentId?: string) {
  return parentId ? `vinaexam_parent_active_child_${parentId}` : 'vinaexam_parent_active_child';
}

export function ParentChildProvider({ children: reactChildren }: { children: ReactNode }) {
  const { user } = useAuth();
  const isParent = user?.role === 'Parent';

  const [selectedChildId, setSelectedChildIdState] = useState<SelectedChildValue>(() => {
    if (!isParent || !user?.id) return 'all';
    try {
      return sessionStorage.getItem(storageKey(user.id)) || 'all';
    } catch {
      return 'all';
    }
  });

  const childrenQuery = useQuery({
    queryKey: ['parent', user?.id, 'children'],
    queryFn: async () => (await api.get<ChildOverviewDto[]>('/parents/me/children')).data,
    enabled: isParent && !!user?.id,
    staleTime: 60_000,
  });

  const linkedChildren = childrenQuery.data ?? [];

  // Reset or validate selectedChildId when parent account changes or child list refreshes
  useEffect(() => {
    if (!isParent || !user?.id) {
      setSelectedChildIdState('all');
      return;
    }
    if (childrenQuery.isSuccess && selectedChildId !== 'all') {
      const stillLinked = linkedChildren.some((c) => c.studentId === selectedChildId);
      if (!stillLinked) {
        setSelectedChildIdState('all');
        try {
          sessionStorage.setItem(storageKey(user.id), 'all');
        } catch {
          // ignore
        }
      }
    }
  }, [childrenQuery.isSuccess, isParent, linkedChildren, selectedChildId, user?.id]);

  const setSelectedChildId = useCallback(
    (id: SelectedChildValue) => {
      setSelectedChildIdState(id);
      if (user?.id) {
        try {
          sessionStorage.setItem(storageKey(user.id), id);
        } catch {
          // ignore
        }
      }
    },
    [user?.id]
  );

  const selectedChild = useMemo(
    () => (selectedChildId === 'all' ? null : linkedChildren.find((c) => c.studentId === selectedChildId) ?? null),
    [linkedChildren, selectedChildId]
  );

  const value = useMemo<ParentChildContextValue>(
    () => ({
      children: linkedChildren,
      selectedChildId,
      selectedChild,
      setSelectedChildId,
      isLoading: childrenQuery.isLoading,
      isError: childrenQuery.isError,
      refetch: () => {
        void childrenQuery.refetch();
      },
    }),
    [
      linkedChildren,
      selectedChildId,
      selectedChild,
      setSelectedChildId,
      childrenQuery.isLoading,
      childrenQuery.isError,
      childrenQuery.refetch,
    ]
  );

  return <ParentChildContext.Provider value={value}>{reactChildren}</ParentChildContext.Provider>;
}

export function useParentChild() {
  const ctx = useContext(ParentChildContext);
  if (!ctx) {
    throw new Error('useParentChild must be used within ParentChildProvider');
  }
  return ctx;
}
