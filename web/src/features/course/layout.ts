import type { ClassContent, ContentItem, ContentSection } from './types';

export type DragSource = { kind: 'section' | 'item'; id: string };

export function findItem(sections: ContentSection[], id: string): ContentItem | undefined {
  for (const section of sections) {
    const item = section.items.find((i) => i.id === id);
    if (item) return item;
  }
  return undefined;
}

export function moveSection(sections: ContentSection[], id: string, toIndex: number): ContentSection[] {
  const from = sections.findIndex((s) => s.id === id);
  if (from < 0) return sections;
  const rest = sections.filter((s) => s.id !== id);
  const index = Math.max(0, Math.min(rest.length, toIndex > from ? toIndex - 1 : toIndex));
  return [...rest.slice(0, index), sections[from], ...rest.slice(index)];
}

/** Puts an item at <c>toIndex</c> of a section; the index refers to the list as currently shown. */
export function moveItem(sections: ContentSection[], id: string, toSectionId: string, toIndex: number): ContentSection[] {
  const item = findItem(sections, id);
  const target = sections.find((s) => s.id === toSectionId);
  if (!item || !target) return sections;
  const currentIndex = target.items.findIndex((i) => i.id === id);
  const index = currentIndex >= 0 && toIndex > currentIndex ? toIndex - 1 : toIndex;
  return sections.map((s) => {
    const items = s.items.filter((i) => i.id !== id);
    if (s.id !== toSectionId) return items.length === s.items.length ? s : { ...s, items };
    const at = Math.max(0, Math.min(items.length, index));
    return { ...s, items: [...items.slice(0, at), { ...item, sectionId: toSectionId }, ...items.slice(at)] };
  });
}

export function setIndent(sections: ContentSection[], id: string, indent: number): ContentSection[] {
  const value = Math.max(0, Math.min(3, indent));
  return sections.map((s) => ({ ...s, items: s.items.map((i) => (i.id === id ? { ...i, indent: value } : i)) }));
}

export function toOrderRequest(content: ClassContent, sections: ContentSection[]) {
  return {
    version: content.version,
    sections: sections.map((s) => ({ id: s.id, items: s.items.map((i) => ({ id: i.id, indent: i.indent })) })),
  };
}

/** Items a reader can step through with previous/next: labels are only headings. */
export function readableItems(sections: ContentSection[]): ContentItem[] {
  return sections.flatMap((s) => s.items).filter((i) => i.type !== 'Label' && i.lockReason === 'None');
}
