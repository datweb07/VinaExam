import { api } from './api';

/** Must match AssignmentAttachmentValidator, web/nginx.conf and the Cloudinary plan limit. */
export const MAX_UPLOAD_BYTES = 10 * 1024 * 1024;

export const UPLOAD_EXTENSIONS = ['pdf', 'docx', 'pptx', 'xlsx', 'jpg', 'jpeg', 'png', 'webp', 'mp3', 'm4a', 'txt'] as const;

export interface FileAssetDto {
  id: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  url: string;
  createdAt: string;
  usageCount?: number;
}

export type UploadProblem = 'type' | 'size' | 'empty';

export function extensionOf(name: string): string {
  const dot = name.lastIndexOf('.');
  return dot < 0 ? '' : name.slice(dot + 1).toLowerCase();
}

export function checkUpload(file: { name: string; size: number }): UploadProblem | null {
  if (!(UPLOAD_EXTENSIONS as readonly string[]).includes(extensionOf(file.name))) return 'type';
  if (file.size === 0) return 'empty';
  return file.size > MAX_UPLOAD_BYTES ? 'size' : null;
}

export function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${Math.round(bytes / 1024)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

export async function uploadFile(file: File, onProgress?: (percent: number) => void): Promise<FileAssetDto> {
  const body = new FormData();
  body.append('file', file);
  const response = await api.post<FileAssetDto>('/files', body, {
    headers: { 'Content-Type': 'multipart/form-data' },
    onUploadProgress: (e) => e.total && onProgress?.(Math.round((e.loaded / e.total) * 100)),
  });
  return response.data;
}

const FILE_URL = /^\/api\/v1(\/files\/[0-9a-f-]{36}\/content)$/i;

/** API path of a file kept in the library, or null for an ordinary web address. */
export function libraryPath(url: string): string | null {
  return FILE_URL.exec(url)?.[1] ?? null;
}

export async function fetchLibraryFile(url: string): Promise<Blob> {
  const path = libraryPath(url);
  if (!path) throw new Error('Not a library file');
  return (await api.get<Blob>(path, { responseType: 'blob' })).data;
}

/** Library files need the sign-in header, so a plain link cannot open them. */
export async function downloadLibraryFile(url: string, fileName: string): Promise<void> {
  saveBlob(await fetchLibraryFile(url), fileName);
}

export function saveBlob(blob: Blob, fileName: string): void {
  const objectUrl = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = objectUrl;
  link.download = fileName;
  link.click();
  window.setTimeout(() => URL.revokeObjectURL(objectUrl), 60_000);
}

export function isWebUrl(url: string): boolean {
  try {
    return ['http:', 'https:'].includes(new URL(url).protocol);
  } catch {
    return false;
  }
}

/** Player address for the video sites the content security policy allows; null for everything else. */
export function toEmbedUrl(url: string): string | null {
  let parsed: URL;
  try {
    parsed = new URL(url);
  } catch {
    return null;
  }

  const host = parsed.hostname.replace(/^www\.|^m\./, '');
  if (host === 'youtu.be' || host === 'youtube.com' || host === 'youtube-nocookie.com') {
    const id =
      host === 'youtu.be'
        ? parsed.pathname.slice(1)
        : (parsed.searchParams.get('v') ?? /^\/(?:embed|shorts|live)\/([^/]+)/.exec(parsed.pathname)?.[1]);
    return id && /^[\w-]{6,20}$/.test(id) ? `https://www.youtube-nocookie.com/embed/${id}` : null;
  }

  if (host === 'vimeo.com') {
    const id = /^\/(\d+)/.exec(parsed.pathname)?.[1];
    return id ? `https://player.vimeo.com/video/${id}` : null;
  }

  if (host === 'drive.google.com') {
    const id = /^\/file\/d\/([\w-]+)/.exec(parsed.pathname)?.[1];
    return id ? `https://drive.google.com/file/d/${id}/preview` : null;
  }

  return null;
}
