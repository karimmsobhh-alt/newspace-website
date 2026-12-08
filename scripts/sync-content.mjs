import { copyFileSync, mkdirSync } from 'node:fs';
mkdirSync('frontend/public', { recursive: true });
copyFileSync('content/seed.json', 'frontend/public/seed.json');
