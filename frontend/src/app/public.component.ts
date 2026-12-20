import { Component, ElementRef, inject, signal, OnDestroy, ViewChild } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { SiteService } from './site.service';
import { CmsState, Locale, Service } from './models';
import { IconComponent } from './icon.component';

export const MAPS_URL = 'https://maps.app.goo.gl/wj8riLg6QUjbqS9i8';
export const whatsappUrl = (phone?: string) => 'https://wa.me/' + (phone || '+966 11 486 8420').replace(/\D/g, '');

interface TurnstileApi {
  render(host: HTMLElement, options: Record<string, unknown>): string;
  reset(widget: string): void;
  remove(widget: string): void;
}
let turnstileScript: Promise<TurnstileApi> | null = null;
function loadTurnstile(): Promise<TurnstileApi> {
  return turnstileScript ??= new Promise<TurnstileApi>((resolve, reject) => {
    const script = document.createElement('script');
    script.src = 'https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit';
    script.async = true;
    script.onload = () => resolve((window as unknown as { turnstile: TurnstileApi }).turnstile);
    script.onerror = () => { turnstileScript = null; script.remove(); reject(new Error('Turnstile failed to load')); };
    document.head.appendChild(script);
  });
}

@Component({ selector: 'app-public', standalone: true, imports: [CommonModule, FormsModule, RouterLink, IconComponent], templateUrl: './public.component.html' })
export class PublicComponent implements OnDestroy {
  readonly site = inject(SiteService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private subscription: Subscription;
  readonly page = signal('home');
  readonly menuOpen = signal(false);
  readonly submitting = signal(false);
  readonly sent = signal(false);
  readonly error = signal('');
  readonly attempted = signal(false);
  readonly detail = signal<Service | null>(null);
  form = { name: '', email: '', organization: '', service: 'not-sure', phone: '', message: '', website: '' };
  constructor() {
    this.site.applyTheme();
    this.subscription = this.route.paramMap.subscribe(params => {
      this.site.setLocale(this.route.snapshot.data['lang'] === 'en' ? 'en' : 'ar');
      this.page.set(params.get('page') || (params.get('id') ? 'service' : 'home'));
      this.detail.set(params.get('id') ? this.site.text()?.services.find(s => s.id === params.get('id')) || null : null);
      this.menuOpen.set(false);
      this.sent.set(false);
      this.error.set('');
      this.form.service = this.route.snapshot.queryParamMap.get('service') || 'not-sure';
      this.updateTitle();
      window.scrollTo({ top: 0, behavior: 'instant' });
    });
    if (this.route.snapshot.queryParamMap.get('preview') === 'draft') void this.loadPreview();
    else if (this.site.preview()) void this.site.reload().then(() => {
      const id = this.route.snapshot.paramMap.get('id');
      this.detail.set(id ? this.site.text()?.services.find(service => service.id === id) || null : null);
      this.updateTitle();
    });
  }
  ngOnDestroy() { this.subscription.unsubscribe(); this.removeTurnstile(); this.site.clearTheme(); }
  get isDark() { return this.site.theme() === 'dark'; }

  private turnstile: TurnstileApi | null = null;
  private turnstileWidget: string | null = null;
  private turnstileToken = '';
  /** Renders the Turnstile widget whenever the inquiry form appears; the form is re-created after each send or page change. */
  @ViewChild('turnstileHost') set turnstileHost(host: ElementRef<HTMLElement> | undefined) {
    this.removeTurnstile();
    if (host) void this.renderTurnstile(host.nativeElement);
  }
  private async renderTurnstile(host: HTMLElement) {
    try { this.turnstile = await loadTurnstile(); }
    catch { this.error.set(this.text('The security check could not load. Check your connection and reload the page.', 'تعذّر تحميل التحقق الأمني. تحقّق من اتصالك وأعد تحميل الصفحة.')); return; }
    if (!host.isConnected || host.childElementCount) return;
    this.turnstileWidget = this.turnstile.render(host, {
      sitekey: this.site.turnstileSiteKey,
      language: this.site.locale(),
      callback: (token: string) => { this.turnstileToken = token; },
      'expired-callback': () => { this.turnstileToken = ''; },
      'error-callback': () => { this.turnstileToken = ''; },
    });
  }
  private removeTurnstile() {
    if (this.turnstile && this.turnstileWidget) try { this.turnstile.remove(this.turnstileWidget); } catch { /* already gone with its DOM */ }
    this.turnstileWidget = null; this.turnstileToken = '';
  }
  private resetTurnstile() {
    this.turnstileToken = '';
    if (this.turnstile && this.turnstileWidget) try { this.turnstile.reset(this.turnstileWidget); } catch { /* re-rendered on next form */ }
  }
  get t() { return this.site.text(); }
  get settings() { return this.site.document()?.settings; }
  get isArabic() { return this.site.locale() === 'ar'; }
  link(page = '') { return this.site.path(this.site.locale(), page); }
  oppositeLanguage() {
    const locale: Locale = this.isArabic ? 'en' : 'ar';
    const target = this.page() === 'home' ? '' : this.page() === 'service' ? 'solutions/' + (this.detail()?.id || '') : this.page();
    void this.router.navigate(this.site.path(locale, target), { queryParamsHandling: 'preserve' });
  }
  text(en: string, ar: string) { return this.isArabic ? ar : en; }
  /** Office location: Al-Akaria Plaza, Olaya Road, Riyadh. */
  readonly mapsUrl = MAPS_URL;
  /** The main company number is also the WhatsApp Business number; wa.me opens the app on mobile and WhatsApp Web on desktop. */
  whatsappUrl() { return whatsappUrl(this.settings?.phone); }
  skipToContent() { document.getElementById('main-content')?.focus(); }
  arrow() { return this.isArabic ? '←' : '→'; }
  icon(id: string) {
    return ({ 'custom-software': 'software', modernization: 'modernization', 'quality-engineering': 'quality', 'specialist-teams': 'team', 'ai-data': 'software', 'financial-services': 'banking', banking: 'banking', telecommunications: 'telecom', government: 'government' } as Record<string,string>)[id] || 'software';
  }
  async loadPreview() {
    try {
      const content = await this.site.request<CmsState>('/api/admin/content', {}, true);
      this.site.document.set(content.document);
      this.site.preview.set(true);
      const id = this.route.snapshot.paramMap.get('id');
      if (id) this.detail.set(this.site.text()?.services.find(service => service.id === id) || null);
      this.updateTitle();
    } catch { this.error.set(this.text('Sign in to view an unpublished draft.', 'سجّل الدخول لعرض المسودة غير المنشورة.')); }
  }
  private updateTitle() {
    const t = this.t;
    const title = this.page() === 'home' ? this.text('Software & Technical Expertise', 'البرمجيات والخبرات التقنية') : this.detail()?.title || ({company: t?.company.title, industries: t?.home.industriesTitle, methodology: t?.methodology.title, solutions: t?.nav.solutions, contact: t?.contact.title, privacy: t?.privacy.title, careers: t?.careers.title} as Record<string,string|undefined>)[this.page()] || this.text('Page not found', 'الصفحة غير موجودة');
    document.title = `${title} | New Space`;
    document.querySelector('meta[name="description"]')?.setAttribute('content', (this.detail()?.summary || t?.home.description || '').slice(0, 160));
  }
  validEmail() { return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(this.form.email); }
  async submit() {
    this.attempted.set(true);
    this.error.set('');
    if (this.form.name.trim().length < 2 || !this.validEmail() || !this.form.service) {
      this.error.set(this.text('Enter a name of at least two characters, a valid email and a service of interest.', 'أدخل اسمًا من حرفين على الأقل وبريدًا إلكترونيًا صالحًا واختر الخدمة المطلوبة.'));
      return;
    }
    const verified = this.site.turnstileSiteKey ? { turnstileToken: this.turnstileToken } : {};
    if (this.site.turnstileSiteKey && !this.turnstileToken) {
      this.error.set(this.text('Please complete the security check before sending.', 'يرجى إكمال التحقق الأمني قبل الإرسال.'));
      return;
    }
    this.submitting.set(true);
    try {
      await this.site.request('/api/inquiries', { method: 'POST', body: JSON.stringify({ ...this.form, ...verified, locale: this.site.locale() }) });
      this.sent.set(true);
      this.form = { name: '', email: '', organization: '', service: 'not-sure', phone: '', message: '', website: '' };
    } catch {
      this.error.set(this.t?.contact.error || 'Unable to send your inquiry.');
      this.resetTurnstile(); // a token is single-use
    }
    finally { this.submitting.set(false); }
  }
}
