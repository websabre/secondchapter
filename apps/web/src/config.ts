// Build-time settings (Cloudflare Pages environment variables). Nothing here is secret.
const env = import.meta.env;

/** Public API base URL, no trailing slash. */
export const apiUrl: string = (env.PUBLIC_API_URL ?? 'http://localhost:8080').replace(/\/$/, '');
/** Canonical site URL, used for share cards (WhatsApp needs absolute image URLs). */
export const siteUrl: string = (env.PUBLIC_SITE_URL ?? 'http://localhost:4321').replace(/\/$/, '');
/** Cloudflare Turnstile site key. Default is Cloudflare's documented always-pass test key. */
export const turnstileSiteKey: string = env.PUBLIC_TURNSTILE_SITE_KEY ?? '1x00000000000000000000AA';
/** Cloudflare Web Analytics token (cookieless). Empty = no analytics script at all. */
export const analyticsToken: string = env.PUBLIC_CF_ANALYTICS_TOKEN ?? '';
/** TODO(owner): contact address. Empty shows "Contact details coming soon". */
export const contactEmail: string = env.PUBLIC_CONTACT_EMAIL ?? '';

export const apiOrigin = new URL(apiUrl).origin;
