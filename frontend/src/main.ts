import { bootstrapApplication } from '@angular/platform-browser';
import { Component, inject, provideAppInitializer } from '@angular/core';
import { provideRouter, RouterOutlet } from '@angular/router';
import { SiteService } from './app/site.service';
import { PublicComponent } from './app/public.component';
import { AdminComponent } from './app/admin.component';

@Component({ selector: 'app-root', standalone: true, imports: [RouterOutlet], template: `<router-outlet />` })
class AppComponent {}

// The router uses ordinary path URLs (/ar/solutions, /admin). GitHub Pages serves
// the generated snapshot pages, admin/index.html and the 404.html app shell for them.
// Legacy URLs are normalized before the router starts:
//   /#/ar/admin  -> /admin        (old hash links and bookmarks)
//   /#/en/contact -> /en/contact
//   /ar/admin    -> /admin        (administration no longer carries a language)
const basePath = new URL(document.baseURI).pathname;
const legacyHash = window.location.hash.startsWith('#/') ? window.location.hash.slice(2) : '';
let entry = legacyHash
  || (window.location.pathname.startsWith(basePath) ? window.location.pathname.slice(basePath.length) : '') + window.location.search;
const legacyAdmin = entry.match(/^(en|ar)\/admin\/?(?=$|\?)/);
if (legacyAdmin) {
  try { localStorage.setItem('newspace-locale', legacyAdmin[1]); } catch { /* Language falls back to the default. */ }
  entry = 'admin' + entry.slice(legacyAdmin[0].length);
}
if (legacyHash || legacyAdmin) history.replaceState(null, '', basePath + entry);

bootstrapApplication(AppComponent, {
  providers: [
    provideAppInitializer(() => inject(SiteService).initialize()),
    provideRouter([
      { path: '', redirectTo: 'en', pathMatch: 'full' },
      { path: 'admin', component: AdminComponent },
      { path: ':lang/admin', redirectTo: 'admin' },
      { path: ':lang', component: PublicComponent },
      { path: ':lang/:page', component: PublicComponent },
      { path: ':lang/solutions/:id', component: PublicComponent },
      { path: '**', component: PublicComponent }
    ])
  ]
}).catch(error => console.error('Portal initialization failed', error));
