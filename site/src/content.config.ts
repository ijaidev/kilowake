import { defineCollection } from 'astro:content';
import { glob } from 'astro/loaders';
import { z } from 'astro/zod';

const docs = defineCollection({
  loader: glob({ pattern: '**/*.{md,mdx}', base: './src/content/docs' }),
  schema: z.object({
    title: z.string(),
    sidebarTitle: z.string().optional(),
    description: z.string(),
    section: z.enum([
      'Getting Started',
      'Core Features',
      'Hardware & Windows',
      'Architecture & Reference',
    ]),
    order: z.number().int(),
    badge: z.string().optional(),
  }),
});

export const collections = { docs };
