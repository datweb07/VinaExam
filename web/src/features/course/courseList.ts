import type { CourseCard } from './types';

export type CourseFilter = 'active' | 'finished' | 'hidden';
export type CourseSort = 'recent' | 'name' | 'progress';

const fold = (text: string) =>
  text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/gi, 'd').toLowerCase();

/** Search ignores Vietnamese accents; pinned courses always come first. */
export function filterCourses(
  courses: CourseCard[],
  { search, filter, sort }: { search: string; filter: CourseFilter; sort: CourseSort }
): CourseCard[] {
  const needle = fold(search.trim());
  return courses
    .filter((c) => (filter === 'hidden' ? c.isHidden : !c.isHidden && c.isFinished === (filter === 'finished')))
    .filter((c) => !needle || fold([c.className, c.classCode, c.courseName, c.teacherName].join(' ')).includes(needle))
    .sort((a, b) => {
      if (a.isPinned !== b.isPinned) return a.isPinned ? -1 : 1;
      if (sort === 'name') return a.className.localeCompare(b.className, 'vi');
      if (sort === 'progress') return a.progressPercent - b.progressPercent;
      return (b.lastOpenedAt ?? b.startDate).localeCompare(a.lastOpenedAt ?? a.startDate);
    });
}
