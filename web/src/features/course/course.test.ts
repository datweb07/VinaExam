import { describe, expect, it } from 'vitest';
import { checkUpload, isWebUrl, libraryPath, MAX_UPLOAD_BYTES, toEmbedUrl } from '../../lib/files';
import { filterCourses } from './courseList';
import { moveItem, moveSection, readableItems, setIndent } from './layout';
import type { ContentSection, CourseCard } from './types';

const item = (id: string, sectionId: string, extra = {}) => ({ id, sectionId, indent: 0, type: 'Page', lockReason: 'None', ...extra });
const sections = [
  { id: 'A', items: [item('1', 'A'), item('2', 'A'), item('3', 'A', { type: 'Label' })] },
  { id: 'B', items: [item('4', 'B', { lockReason: 'Date' })] },
  { id: 'C', items: [] },
] as unknown as ContentSection[];
const order = (all: ContentSection[]) => all.map((s) => `${s.id}:${s.items.map((i) => i.id).join('')}`).join(' ');

describe('course layout', () => {
  it('moves sections and ignores unknown ones', () => {
    expect(order(moveSection(sections, 'A', 2))).toBe('B:4 A:123 C:');
    expect(order(moveSection(sections, 'C', 0))).toBe('C: A:123 B:4');
    expect(moveSection(sections, 'X', 0)).toBe(sections);
  });
  it('moves items inside a section, to another one and into an empty one', () => {
    expect(order(moveItem(sections, '1', 'A', 2))).toBe('A:213 B:4 C:');
    expect(order(moveItem(sections, '1', 'B', 1))).toBe('A:23 B:41 C:');
    const moved = moveItem(sections, '1', 'C', 99);
    expect(order(moved)).toBe('A:23 B:4 C:1');
    expect(moved[2].items[0].sectionId).toBe('C');
  });
  it('keeps indentation between 0 and 3', () => {
    expect(setIndent(sections, '1', 9)[0].items[0].indent).toBe(3);
    expect(setIndent(sections, '1', -1)[0].items[0].indent).toBe(0);
  });
  it('steps only through open items that are not labels', () => {
    expect(readableItems(sections).map((i) => i.id)).toEqual(['1', '2']);
  });
});

describe('course list', () => {
  const card = (className: string, extra = {}) => ({ className, classCode: '', courseName: '', teacherName: '', isHidden: false, isFinished: false, isPinned: false, ...extra });
  it('searches without accents and separates hidden and finished courses', () => {
    const cards = [card('Đại số'), card('Hình học', { isFinished: true }), card('Đọc', { isHidden: true })] as unknown as CourseCard[];
    const names = (search: string, filter: 'active' | 'finished' | 'hidden') => filterCourses(cards, { search, filter, sort: 'name' }).map((c) => c.className);
    expect(names('dai so', 'active')).toEqual(['Đại số']);
    expect(names('', 'finished')).toEqual(['Hình học']);
    expect(names('', 'hidden')).toEqual(['Đọc']);
  });
});

describe('files', () => {
  it('checks type and size before sending', () => {
    expect(checkUpload({ name: 'a.PDF', size: 1 })).toBeNull();
    expect(checkUpload({ name: 'a.exe', size: 1 })).toBe('type');
    expect(checkUpload({ name: 'a.pdf', size: 0 })).toBe('empty');
    expect(checkUpload({ name: 'a.pdf', size: MAX_UPLOAD_BYTES + 1 })).toBe('size');
  });
  it('accepts only web links, known players and library paths', () => {
    expect(isWebUrl('javascript:alert(1)')).toBe(false);
    expect(toEmbedUrl('https://youtu.be/dQw4w9WgXcQ')).toBe('https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ');
    expect(toEmbedUrl('https://evil.example/youtube.com')).toBeNull();
    expect(libraryPath('https://evil.example/api/v1/files/00000000-0000-0000-0000-000000000000/content')).toBeNull();
  });
});
