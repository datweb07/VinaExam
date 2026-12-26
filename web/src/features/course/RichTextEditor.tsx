import { Bold, Heading2, Italic, Link2, List, ListOrdered, RemoveFormatting } from 'lucide-react';
import { useEffect, useRef, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { IconButton } from '../../components/ui';
import { isWebUrl } from '../../lib/files';

/** Small formatting editor. The server cleans the HTML again before it is stored. */
export function RichTextEditor({ value, onChange, label }: { value: string; onChange: (html: string) => void; label: string }) {
  const { t } = useTranslation();
  const ref = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (ref.current && ref.current.innerHTML !== value && document.activeElement !== ref.current) ref.current.innerHTML = value;
  }, [value]);

  function run(command: string, argument?: string) {
    ref.current?.focus();
    document.execCommand(command, false, argument);
    onChange(ref.current?.innerHTML ?? '');
  }

  function addLink() {
    const url = window.prompt(t('course.editor.linkPrompt'), 'https://');
    if (url && isWebUrl(url)) run('createLink', url);
  }

  const tools: { label: string; icon: ReactNode; onClick: () => void }[] = [
    { label: t('course.editor.heading'), icon: <Heading2 className="h-4 w-4" />, onClick: () => run('formatBlock', 'h3') },
    { label: t('course.editor.bold'), icon: <Bold className="h-4 w-4" />, onClick: () => run('bold') },
    { label: t('course.editor.italic'), icon: <Italic className="h-4 w-4" />, onClick: () => run('italic') },
    { label: t('course.editor.bullets'), icon: <List className="h-4 w-4" />, onClick: () => run('insertUnorderedList') },
    { label: t('course.editor.numbers'), icon: <ListOrdered className="h-4 w-4" />, onClick: () => run('insertOrderedList') },
    { label: t('course.editor.link'), icon: <Link2 className="h-4 w-4" />, onClick: addLink },
    {
      label: t('course.editor.clear'),
      icon: <RemoveFormatting className="h-4 w-4" />,
      onClick: () => {
        run('removeFormat');
        run('formatBlock', 'p');
      },
    },
  ];

  return (
    <div>
      <div className="mb-1.5 text-ds-xs font-medium text-fg-secondary">{label}</div>
      <div className="rounded-control border border-border focus-within:border-accent">
        <div role="toolbar" aria-label={label} className="flex flex-wrap gap-0.5 border-b border-border-subtle p-1">
          {tools.map((tool) => (
            <IconButton key={tool.label} type="button" size="sm" aria-label={tool.label} title={tool.label} onMouseDown={(e) => e.preventDefault()} onClick={tool.onClick}>
              {tool.icon}
            </IconButton>
          ))}
        </div>
        <div
          ref={ref}
          role="textbox"
          aria-multiline="true"
          aria-label={label}
          contentEditable
          suppressContentEditableWarning
          onInput={(e) => onChange(e.currentTarget.innerHTML)}
          onPaste={(e) => {
            e.preventDefault();
            document.execCommand('insertText', false, e.clipboardData.getData('text/plain'));
          }}
          className="course-body min-h-[140px] px-3 py-2 text-ds-sm text-fg outline-none"
        />
      </div>
    </div>
  );
}
