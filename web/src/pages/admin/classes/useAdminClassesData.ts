import { useQuery } from '@tanstack/react-query';
import { useMemo } from 'react';
import { api } from '../../../lib/api';
import type {
  ClassGroupDto,
  ClassroomDto,
  ClassSessionDto,
  CourseDto,
  PagedResult,
  TenantHolidayDto,
  UserDto,
} from '../../../lib/types';

export function defaultDateTimeLocal(offsetHours: number): string {
  const d = new Date();
  d.setMinutes(0, 0, 0);
  d.setHours(d.getHours() + offsetHours);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:00`;
}

export function toDateTimeLocalValue(iso: string): string {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return defaultDateTimeLocal(1);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

export function todayIsoDate(): string {
  return new Date().toISOString().slice(0, 10);
}

export const WEEK_DAYS = [
  { value: 'Monday', labelVi: 'T2', labelEn: 'Mon' },
  { value: 'Tuesday', labelVi: 'T3', labelEn: 'Tue' },
  { value: 'Wednesday', labelVi: 'T4', labelEn: 'Wed' },
  { value: 'Thursday', labelVi: 'T5', labelEn: 'Thu' },
  { value: 'Friday', labelVi: 'T6', labelEn: 'Fri' },
  { value: 'Saturday', labelVi: 'T7', labelEn: 'Sat' },
  { value: 'Sunday', labelVi: 'CN', labelEn: 'Sun' },
] as const;

export interface SessionFilters {
  classGroupId?: string;
  classroomId?: string;
  teacherId?: string;
}

export function useAdminClassesData(sessionFilters?: SessionFilters) {
  const classesQuery = useQuery({
    queryKey: ['classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const classroomsQuery = useQuery({
    queryKey: ['classrooms'],
    queryFn: async () => (await api.get<ClassroomDto[]>('/classrooms')).data,
  });

  const coursesQuery = useQuery({
    queryKey: ['courses'],
    queryFn: async () => (await api.get<CourseDto[]>('/courses')).data,
  });

  const sessionsQuery = useQuery({
    queryKey: [
      'sessions',
      sessionFilters?.classGroupId ?? '',
      sessionFilters?.classroomId ?? '',
      sessionFilters?.teacherId ?? '',
    ],
    queryFn: async () => {
      const params = new URLSearchParams();
      if (sessionFilters?.classGroupId) params.set('classGroupId', sessionFilters.classGroupId);
      if (sessionFilters?.classroomId) params.set('classroomId', sessionFilters.classroomId);
      if (sessionFilters?.teacherId) params.set('teacherId', sessionFilters.teacherId);
      const qs = params.toString();
      return (await api.get<ClassSessionDto[]>(qs ? `/sessions?${qs}` : '/sessions')).data;
    },
  });

  const usersQuery = useQuery({
    queryKey: ['lms-users'],
    queryFn: async () => (await api.get<PagedResult<UserDto>>('/users?page=1&pageSize=100')).data,
  });

  const holidaysQuery = useQuery({
    queryKey: ['tenant-holidays'],
    queryFn: async () => (await api.get<TenantHolidayDto[]>('/holidays')).data,
  });

  const classes = classesQuery.data ?? [];
  const classrooms = classroomsQuery.data ?? [];
  const courses = coursesQuery.data ?? [];
  const sessions = sessionsQuery.data ?? [];
  const allUsers = usersQuery.data?.items ?? [];
  const holidays = holidaysQuery.data ?? [];

  const teachers = useMemo(() => allUsers.filter((u) => u.role === 'Teacher'), [allUsers]);
  const students = useMemo(() => allUsers.filter((u) => u.role === 'Student'), [allUsers]);
  const parents = useMemo(() => allUsers.filter((u) => u.role === 'Parent'), [allUsers]);

  return {
    classesQuery,
    classroomsQuery,
    coursesQuery,
    sessionsQuery,
    usersQuery,
    holidaysQuery,
    classes,
    classrooms,
    courses,
    sessions,
    holidays,
    allUsers,
    teachers,
    students,
    parents,
    isLoading: classesQuery.isLoading || classroomsQuery.isLoading || sessionsQuery.isLoading,
    isError: classesQuery.isError || classroomsQuery.isError || sessionsQuery.isError,
    firstError: classesQuery.error ?? classroomsQuery.error ?? sessionsQuery.error,
  };
}
