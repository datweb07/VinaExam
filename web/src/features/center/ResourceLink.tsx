import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { useToast } from '../../components/ui';
import { extractErrorMessage } from '../../lib/api';
import { downloadLibraryFile, libraryPath } from '../../lib/files';

/** Opens a web address in a new tab, or downloads a library file, which needs the sign-in header. */
export function ResourceLink({ url, name, className, children }: { url: string; name: string; className?: string; children: ReactNode }) {
  const { t } = useTranslation();
  const { toast } = useToast();
  if (!libraryPath(url)) {
    return <a href={url} target="_blank" rel="noopener noreferrer" className={className}>{children}</a>;
  }
  return (
    <button
      type="button"
      className={className}
      onClick={() =>
        void downloadLibraryFile(url, name).catch((error: unknown) =>
          toast({ tone: 'danger', title: t('center.actionFailed'), description: extractErrorMessage(error) })
        )
      }
    >
      {children}
    </button>
  );
}
