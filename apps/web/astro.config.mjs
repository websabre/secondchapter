// @ts-check
import { defineConfig } from 'astro/config';
import tailwindcss from '@tailwindcss/vite';
import { loadEnv } from 'vite';
import { writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { buildHeaders } from './scripts/headers.mjs';

const env = loadEnv(process.env.NODE_ENV ?? 'production', process.cwd(), 'PUBLIC_');

// Static output for Cloudflare Pages. Stylesheets stay external so the CSP needs no unsafe-inline.
export default defineConfig({
  output: 'static',
  build: { inlineStylesheets: 'never' },
  integrations: [
    {
      name: 'cloudflare-headers',
      hooks: {
        'astro:build:done': ({ dir }) => {
          writeFileSync(fileURLToPath(new URL('_headers', dir)), buildHeaders({ ...env, ...process.env }));
        },
      },
    },
  ],
  vite: {
    plugins: [tailwindcss()],
    // The consent wording is imported from packages/contracts (shared with the API).
    server: { fs: { allow: [fileURLToPath(new URL('../..', import.meta.url))] } },
  },
});
