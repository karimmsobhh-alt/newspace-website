import { spawnSync } from 'node:child_process';
import './sync-content.mjs';
const base = process.env.BASE_HREF || '/';
if (!base.startsWith('/') || !base.endsWith('/') || base.includes('..') || /[<>"\s]/.test(base)) throw new Error('BASE_HREF must be an absolute path ending in /, such as /newspace/.');
const result = spawnSync('npm', ['--prefix', 'frontend', 'run', 'build', '--', '--base-href', base], { stdio: 'inherit', shell: process.platform === 'win32' });
if (result.status !== 0) process.exit(result.status || 1);
await import('./static-pages.mjs');
