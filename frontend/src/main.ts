import { bootstrapApplication } from '@angular/platform-browser';
import { Component, inject, provideAppInitializer } from '@angular/core';
import { provideRouter, RouterOutlet, withHashLocation } from '@angular/router';
import { SiteService } from './app/site.service';
import { PublicComponent } from './app/public.component';
import { AdminComponent } from './app/admin.component';

@Component({ selector: 'app-root', standalone: true, imports: [RouterOutlet], template: `<router-outlet />` })
class AppComponent {}

// GitHub Pages serves public HTML snapshots at ordinary paths; the interactive
// application still uses a hash router so deep links do not need server rewrites.
const basePath = new URL(document.baseURI).pathname;
const entryPath = window.location.pathname.startsWith(basePath)
  ? window.location.pathname.slice(basePath.length).replace(/^\/+|\/+$/g, '').replace(/\/index\.html$/, '')
  : '';
if (!window.location.hash && /^(en|ar)(\/|$)/.test(entryPath)) {
  history.replaceState(null, '', `${window.location.pathname}#/${entryPath}${window.location.search}`);
}

bootstrapApplication(AppComponent, {
  providers: [
    provideAppInitializer(() => inject(SiteService).initialize()),
    provideRouter([
      { path: '', redirectTo: 'en', pathMatch: 'full' },
      { path: ':lang/admin', component: AdminComponent },
      { path: ':lang', component: PublicComponent },
      { path: ':lang/:page', component: PublicComponent },
      { path: ':lang/solutions/:id', component: PublicComponent },
      { path: '**', component: PublicComponent }
    ], withHashLocation())
  ]
}).catch(error => console.error('Portal initialization failed', error));
