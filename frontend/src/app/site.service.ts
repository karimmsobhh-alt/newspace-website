import { Injectable, signal } from '@angular/core';
import { AuthSession, Locale, SiteDocument } from './models';

export type Theme = 'light' | 'dark';

export class ApiError extends Error {
  constructor(public status: number, message: string) { super(message); }
}

@Injectable({ providedIn: 'root' })
export class SiteService {
  readonly document = signal<SiteDocument | null>(null);
  readonly locale = signal<Locale>('en');
  readonly source = signal<'api' | 'bundled' | 'loading'>('loading');
  readonly preview = signal(false);
  readonly ready = signal(false);
  readonly loadError = signal('');
  apiUrl = '';
  siteUrl = '';
  /** Public Cloudflare Turnstile site key; blank disables the widget. */
  turnstileSiteKey = '';
  private session: AuthSession | null = null;

  async initialize(): Promise<void> {
    try {
      const response = await fetch(this.asset('config.json'), { cache: 'no-store' });
      if (response.ok) {
        const config = await response.json();
        const url = String(config.apiUrl || '').replace(/\/$/, '');
        this.apiUrl = /^https?:\/\//.test(url) ? url : '';
        this.siteUrl = String(config.siteUrl || '');
        const key = String(config.turnstileSiteKey || '');
        this.turnstileSiteKey = /^[0-9A-Za-z_-]{10,100}$/.test(key) ? key : '';
      }
      const stored = sessionStorage.getItem('newspace-session');
      if (stored) {
        const session = JSON.parse(stored) as AuthSession;
        if (Date.parse(session.expiresAt) > Date.now()) this.session = session;
        else sessionStorage.removeItem('newspace-session');
      }
    } catch { /* No credentials are assumed when browser storage is unavailable. */ }
    await this.reload();
    this.ready.set(true);
  }

  async reload(): Promise<void> {
    this.preview.set(false);
    try {
      const doc = await this.request<SiteDocument>('/api/content');
      if (!doc.locales?.en || !doc.locales?.ar) throw new Error('Invalid content response');
      this.document.set(doc);
      this.source.set('api');
      this.loadError.set('');
    } catch {
      try {
        const response = await fetch(this.asset('seed.json'));
        if (!response.ok) throw new Error('Bundled content not found');
        this.document.set(await response.json());
        this.source.set('bundled');
      } catch {
        this.loadError.set('Content is unavailable. Please contact info@newspacegroup.sa.');
      }
    }
  }

  /** Public-site colour theme. An explicit choice is remembered; otherwise the system setting is followed. */
  private themeExplicit = false; // declared first: initialTheme() below may set it
  readonly theme = signal<Theme>(this.initialTheme());
  private themeMedia: MediaQueryList | null = null;
  private themeActive = false;
  private readonly onSystemTheme = (event: MediaQueryListEvent) => {
    if (this.themeExplicit) return;
    this.theme.set(event.matches ? 'dark' : 'light');
    if (this.themeActive) this.applyTheme();
  };

  private initialTheme(): Theme {
    try {
      const stored = localStorage.getItem('newspace-theme');
      if (stored === 'dark' || stored === 'light') { this.themeExplicit = true; return stored; }
    } catch { /* Storage unavailable. */ }
    return typeof matchMedia === 'function' && matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
  }
  /** Applies the theme to <html>; called by public pages. */
  applyTheme(): void {
    this.themeActive = true;
    document.documentElement.setAttribute('data-theme', this.theme());
    document.querySelector('meta[name="theme-color"]')?.setAttribute('content', this.theme() === 'dark' ? '#0a141d' : '#0b2035');
    if (!this.themeMedia && typeof matchMedia === 'function') {
      this.themeMedia = matchMedia('(prefers-color-scheme: dark)');
      this.themeMedia.addEventListener('change', this.onSystemTheme);
    }
  }
  /** Removes the theme so the CMS always renders in its light design. */
  clearTheme(): void {
    this.themeActive = false;
    document.documentElement.removeAttribute('data-theme');
    document.querySelector('meta[name="theme-color"]')?.setAttribute('content', '#0b2035');
  }
  toggleTheme(): void {
    this.theme.set(this.theme() === 'dark' ? 'light' : 'dark');
    this.themeExplicit = true;
    try { localStorage.setItem('newspace-theme', this.theme()); } catch { /* Choice applies to this page only. */ }
    this.applyTheme();
  }

  text() { return this.document()?.locales[this.locale()]; }
  setLocale(locale: Locale): void {
    this.locale.set(locale);
    document.documentElement.lang = locale;
    document.documentElement.dir = locale === 'ar' ? 'rtl' : 'ltr';
    try { localStorage.setItem('newspace-locale', locale); } catch { /* Choice applies to this page only. */ }
  }
  /** Router commands for a public page: Arabic at the root (/solutions), English under /en (/en/solutions). */
  path(locale: Locale, page = ''): string[] {
    return ['/', ...(locale === 'en' ? ['en'] : []), ...page.split('/').filter(Boolean)];
  }
  /** Last language the visitor used; routes without a language segment (such as /admin) start in it. */
  storedLocale(fallback: Locale = 'ar'): Locale {
    try {
      const stored = localStorage.getItem('newspace-locale');
      if (stored === 'en' || stored === 'ar') return stored;
    } catch { /* Storage unavailable. */ }
    return fallback;
  }
  asset(path: string): string { return new URL(path.replace(/^\//, ''), document.baseURI).toString(); }
  media(path: string): string {
    if (!path) return '';
    if (/^https:\/\//.test(path)) return path;
    if (path.startsWith('/api/media/')) return `${this.apiUrl}${path}`;
    if (path.startsWith('/manus-storage/')) return path;
    if (path.startsWith('/assets/')) return this.asset(path);
    return this.asset(path);
  }
  token(): string { return this.session?.token || ''; }
  userEmail(): string { return this.session?.user.email || ''; }
  setSession(session: AuthSession): void {
    this.session = session;
    try { sessionStorage.setItem('newspace-session', JSON.stringify(session)); } catch { /* In-memory session remains usable. */ }
  }
  clearSession(): void {
    this.session = null;
    try { sessionStorage.removeItem('newspace-session'); } catch { /* No retained session. */ }
  }
  async request<T>(path: string, options: RequestInit = {}, authenticated = false): Promise<T> {
    const headers = new Headers(options.headers);
    if (!(options.body instanceof FormData)) headers.set('Content-Type', 'application/json');
    if (authenticated) {
      if (!this.token()) throw new ApiError(401, 'Please sign in.');
      headers.set('Authorization', `Bearer ${this.token()}`);
    }
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 12000);
    try {
      const response = await fetch(`${this.apiUrl}${path}`, { ...options, headers, signal: controller.signal, cache: 'no-store' });
      let payload: any = null;
      if (response.status !== 204) {
        const type = response.headers.get('content-type') || '';
        if (!type.includes('json')) throw new ApiError(response.status, 'The API is not connected. Configure its URL in config.json.');
        payload = await response.json();
      }
      if (!response.ok) {
        if (response.status === 401 && authenticated) this.clearSession();
        const message = payload?.message || payload?.error || payload?.detail || 'The request could not be completed.';
        throw new ApiError(response.status, typeof message === 'string' ? message : JSON.stringify(message));
      }
      return payload as T;
    } finally { clearTimeout(timeout); }
  }
}
