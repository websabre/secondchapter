// @ts-check
import { defineConfig } from 'astro/config';
import tailwindcss from '@tailwindcss/vite';

// Static output for Cloudflare Pages. Stylesheets stay external so the CSP needs no unsafe-inline.
export default defineConfig({
  output: 'static',
  build: { inlineStylesheets: 'never' },
  vite: { plugins: [tailwindcss()] },
});
