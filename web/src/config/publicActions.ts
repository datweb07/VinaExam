/**
 * Public frontend configuration for Floating Actions (Zalo, Web3Forms).
 * All values here are intentionally public (embedded into Vite client bundle).
 * Never place private secrets in `web/.env`.
 */

const rawZaloUrl = (import.meta.env.VITE_ZALO_URL as string | undefined)?.trim() ?? '';
const rawWeb3FormsKey = (import.meta.env.VITE_WEB3FORMS_ACCESS_KEY as string | undefined)?.trim() ?? '';

function normalizeZaloUrl(url: string): string {
  if (!url) return '';
  if (/^https:\/\/(zalo\.me|oa\.zalo\.me)\//i.test(url)) {
    return url;
  }
  return '';
}

export const publicActionsConfig = {
  /** Empty string when unconfigured -> Zalo button is hidden automatically. */
  zaloUrl: normalizeZaloUrl(rawZaloUrl),
  /** Public Web3Forms access key; empty string triggers friendly fallback on submit. */
  web3FormsAccessKey: rawWeb3FormsKey,
} as const;

export function trackPublicEvent(eventName: 'contact_zalo_click' | 'contact_form_submit'): void {
  try {
    const w = window as Window & { gtag?: (...args: unknown[]) => void };
    if (typeof w.gtag === 'function') {
      w.gtag('event', eventName);
    }
  } catch {
    // Analytics must never break user interaction.
  }
}
