import { bootstrapApplication } from '@angular/platform-browser';
import { Component, inject, provideAppInitializer } from '@angular/core';
import { provideRouter, RouterOutlet } from '@angular/router';
import { SiteService } from './app/site.service';
import { PublicComponent } from './app/public.component';
import { AdminComponent } from './app/admin.component';

@Component({ selector: 'app-root', standalone: true, imports: [RouterOutlet], template: `<router-outlet />` })
class AppComponent {}

// The router uses ordinary path URLs. Arabic is the default language at the root
// (/, /solutions, /contact), English lives under /en, and the CMS is at /admin.
// GitHub Pages serves the generated snapshot pages, admin/index.html and the
// 404.html app shell for them. Legacy URLs are normalized before the router starts:
//   /#/ar/admin, /ar/admin, /en/admin -> /admin
//   /#/ar/solutions, /ar/solutions     -> /solutions
//   /#/en/contact                      -> /en/contact
const basePath = new URL(document.baseURI).pathname;
const legacyHash = window.location.hash.startsWith('#/') ? window.location.hash.slice(2) : '';
let entry = legacyHash
  || (window.location.pathname.startsWith(basePath) ? window.location.pathname.slice(basePath.length) : '') + window.location.search;
let rewritten = Boolean(legacyHash);
const legacyAdmin = entry.match(/^(en|ar)\/admin\/?(?=$|\?)/);
const legacyArabic = entry.match(/^ar(?:\/|(?=$|\?))/);
if (legacyAdmin || legacyArabic) {
  try { localStorage.setItem('newspace-locale', legacyAdmin ? legacyAdmin[1] : 'ar'); } catch { /* Language falls back to the default. */ }
  entry = legacyAdmin ? 'admin' + entry.slice(legacyAdmin[0].length) : entry.slice(legacyArabic![0].length);
  rewritten = true;
}
if (rewritten) history.replaceState(null, '', basePath + entry);

const english = { lang: 'en' };

bootstrapApplication(AppComponent, {
  providers: [
    provideAppInitializer(() => inject(SiteService).initialize()),
    provideRouter([
      { path: '', pathMatch: 'full', component: PublicComponent },
      { path: 'admin', component: AdminComponent },
      { path: 'en', component: PublicComponent, data: english },
      { path: 'en/solutions/:id', component: PublicComponent, data: english },
      { path: 'en/:page', component: PublicComponent, data: english },
      { path: 'solutions/:id', component: PublicComponent },
      { path: ':page', component: PublicComponent },
      { path: '**', component: PublicComponent }
    ])
  ]
}).catch(error => console.error('Portal initialization failed', error));
