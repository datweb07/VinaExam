import type { TFunction } from 'i18next';
import {
  CalendarClock,
  ClipboardCheck,
  FileAudio,
  FileImage,
  FileSpreadsheet,
  FileText,
  Heading,
  Link2,
  MessageCircle,
  NotebookPen,
  PlayCircle,
  Presentation,
  ScrollText,
  type LucideIcon,
} from 'lucide-react';
import { extensionOf } from '../../lib/files';
import type { ContentItem, ContentPrerequisite } from './types';

export function itemIcon(item: Pick<ContentItem, 'type' | 'material' | 'files'>): LucideIcon {
  switch (item.type) {
    case 'Assignment':
      return NotebookPen;
    case 'Exam':
      return ClipboardCheck;
    case 'Page':
      return ScrollText;
    case 'Label':
      return Heading;
    case 'DiscussionTopic':
      return MessageCircle;
    case 'OnlineSession':
      return CalendarClock;
    default:
      break;
  }

  if (item.material?.type === 'Video') return PlayCircle;
  if (item.material?.type === 'Link') return Link2;
  const extension = extensionOf(item.files[0]?.fileName ?? item.material?.url ?? '');
  if (['jpg', 'jpeg', 'png', 'webp'].includes(extension)) return FileImage;
  if (['mp3', 'm4a'].includes(extension)) return FileAudio;
  if (extension === 'pptx') return Presentation;
  if (extension === 'xlsx') return FileSpreadsheet;
  return FileText;
}

export function itemTypeLabel(item: Pick<ContentItem, 'type' | 'material'>, t: TFunction): string {
  return item.type === 'Material' ? t(`course.type.${item.material?.type ?? 'File'}`) : t(`course.type.${item.type}`);
}

export function formatDateTime(value: string, locale: string): string {
  return new Date(value).toLocaleString(locale === 'en' ? 'en-GB' : 'vi-VN', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  });
}

export function describePrerequisite(p: ContentPrerequisite, t: TFunction): string {
  const title = p.requiredTitle ?? t('course.access.otherContent');
  return typeof p.minScore === 'number'
    ? t('course.access.afterScore', { title, score: p.minScore })
    : t('course.access.after', { title });
}

/** Plain sentences such as "Opens after completing Quiz 1 with 5 points or more". */
export function accessSummary(
  item: Pick<ContentItem, 'availableFrom' | 'availableUntil' | 'opensAt' | 'prerequisites' | 'lockReason' | 'restrictedToStudyGroupId'>,
  t: TFunction,
  locale: string,
  groupName?: string
): string[] {
  const lines: string[] = [];
  const opens = item.opensAt ?? item.availableFrom;
  if (opens && new Date(opens) > new Date()) lines.push(t('course.access.from', { date: formatDateTime(opens, locale) }));
  if (item.availableUntil) lines.push(t('course.access.until', { date: formatDateTime(item.availableUntil, locale) }));
  item.prerequisites.filter((p) => !p.isMet).forEach((p) => lines.push(describePrerequisite(p, t)));
  if (item.restrictedToStudyGroupId || item.lockReason === 'Group') {
    lines.push(groupName ? t('course.access.group', { name: groupName }) : t('course.access.otherGroup'));
  }
  return lines;
}
