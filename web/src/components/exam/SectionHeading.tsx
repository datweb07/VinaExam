import type { ExamSectionViewDto } from '../../lib/types';

/** Title and instructions of the part a question belongs to. */
export function SectionHeading({ sections, order }: { sections?: ExamSectionViewDto[] | null; order?: number | null }) {
  const section = order == null ? undefined : sections?.find((s) => s.order === order);
  if (!section) return null;
  return (
    <div className="rounded-control bg-surface px-3.5 py-2.5">
      <h2 className="text-ds-sm font-semibold text-fg">{section.title}</h2>
      {section.instructions && <p className="mt-0.5 whitespace-pre-wrap break-words text-ds-sm text-fg-secondary">{section.instructions}</p>}
    </div>
  );
}
