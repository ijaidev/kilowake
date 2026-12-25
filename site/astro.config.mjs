import { defineConfig } from 'astro/config';
import mdx from '@astrojs/mdx';
import react from '@astrojs/react';
import sitemap from '@astrojs/sitemap';
import tailwindcss from '@tailwindcss/vite';

export default defineConfig({
  site: process.env.SITE_URL || 'https://kilowake.jaidev.me',
  output: 'static',
  integrations: [
    mdx(),
    react(),
    sitemap({
      lastmod: new Date(),
      filter: (page) =>
        !page.endsWith('/404/') &&
        !page.endsWith('/404.html') &&
        page !== 'https://kilowake.jaidev.me/docs/' &&
        page !== 'https://kilowake.jaidev.me/docs',
    }),
  ],
  markdown: {
    shikiConfig: {
      theme: 'github-dark-default',
      wrap: false,
    },
  },
  vite: {
    plugins: [tailwindcss()],
  },
});
