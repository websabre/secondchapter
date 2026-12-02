// Builds Cloudflare Pages' _headers file, so the CSP names the real API origin for each environment.
export function buildHeaders(env) {
  const apiOrigin = new URL(env.PUBLIC_API_URL || 'http://localhost:8080').origin;
  const analytics = !!env.PUBLIC_CF_ANALYTICS_TOKEN;
  const turnstile = 'https://challenges.cloudflare.com';
  const csp = [
    "default-src 'self'",
    `script-src 'self' ${turnstile}${analytics ? ' https://static.cloudflareinsights.com' : ''}`,
    "style-src 'self'",
    "img-src 'self' data:",
    "font-src 'self'",
    `connect-src 'self' ${apiOrigin}${analytics ? ' https://cloudflareinsights.com' : ''}`,
    `frame-src ${turnstile}`,
    "frame-ancestors 'none'",
    "base-uri 'self'",
    "form-action 'self'",
  ].join('; ');

  return `/*
  Content-Security-Policy: ${csp}
  X-Content-Type-Options: nosniff
  Referrer-Policy: strict-origin-when-cross-origin
  Permissions-Policy: camera=(), microphone=(), geolocation=(), interest-cohort=()
  Strict-Transport-Security: max-age=31536000; includeSubDomains

/og.png
  Cache-Control: public, max-age=86400
`;
}
