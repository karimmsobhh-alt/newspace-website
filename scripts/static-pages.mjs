import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { join } from 'node:path';

// These are build-time snapshots of PUBLIC seed content, not server rendering.
// The Angular app replaces them and loads the latest published API content.
const output = 'frontend/dist/portal/browser';
const document = JSON.parse(readFileSync('content/seed.json', 'utf8'));
const config = JSON.parse(readFileSync('frontend/public/config.json', 'utf8'));
const shell = readFileSync(join(output, 'index.html'), 'utf8');
const base = shell.match(/<base href="([^"]+)"/)?.[1] || '/';
const siteUrl = config.siteUrl ? new URL(config.siteUrl.endsWith('/') ? config.siteUrl : config.siteUrl + '/') : null;
const e = value => String(value ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
// Arabic is the default language at the root; English lives under en/.
const prefix = locale => locale === 'en' ? 'en/' : '';
const link = (locale, page = '') => `${base}${prefix(locale)}${page ? page + '/' : ''}`;
const article = (title, description) => `<article><h2>${e(title)}</h2><p>${e(description)}</p></article>`;
const list = items => `<ul>${items.map(item => `<li>${e(item)}</li>`).join('')}</ul>`;
const routes = [];

function page(locale, name = '', service = null) {
  const t = document.locales[locale];
  const s = document.settings;
  let title, description, content;
  const cards = (items, field = 'description') => items.map(item => article(item.title, item[field])).join('');
  switch (name) {
    case '':
      title = t.home.title; description = t.home.description;
      content = `<section class="hero"><div class="hero-copy"><p class="eyebrow">${e(t.home.eyebrow)}</p><h1>${e(title)}</h1><p class="hero-description">${e(description)}</p><div class="hero-actions"><a class="button" href="${link(locale,'contact')}">${e(t.nav.cta)}</a><a class="text-link" href="${link(locale,'solutions')}">${e(t.nav.explore)}</a></div></div><figure class="hero-visual"><img src="${base}assets/team.jpg" alt="${locale === 'ar' ? 'صورة توضيحية لفريق هندسي يعمل معًا' : 'Illustrative engineering team collaborating'}" width="1920" height="1440"><figcaption>${e(t.home.caption)}</figcaption></figure></section><section class="section"><h2>${e(t.home.servicesTitle)}</h2><p>${e(t.home.servicesIntro)}</p>${t.services.map(item => `<article><h3><a href="${link(locale,'solutions/'+item.id)}">${e(item.title)}</a></h3><p>${e(item.summary)}</p></article>`).join('')}</section><section class="section sector-section"><h2>${e(t.home.industriesTitle)}</h2>${cards(t.industries)}</section><section class="section engagements-section"><h2>${e(t.home.engagementTitle)}</h2>${cards(t.engagements)}</section>`;
      break;
    case 'solutions':
      title = t.home.servicesTitle; description = t.home.servicesIntro;
      content = t.services.map(item => `<article><h2><a href="${link(locale,'solutions/'+item.id)}">${e(item.title)}</a></h2><p>${e(item.description)}</p>${list(item.deliverables)}</article>`).join(''); break;
    case 'service':
      title = service.title; description = service.summary;
      content = `<p>${e(service.description)}</p>${list(service.deliverables)}`; break;
    case 'industries':
      title = t.home.industriesTitle; description = t.home.industriesIntro; content = cards(t.industries); break;
    case 'methodology':
      title = t.methodology.title; description = t.methodology.intro;
      content = cards(t.methodology.steps) + `<h2>${e(t.home.engagementTitle)}</h2>` + cards(t.engagements) + `<h2>${e(t.methodology.vettingTitle)}</h2>` + cards(t.methodology.vetting); break;
    case 'company':
      title = t.company.title; description = t.company.intro;
      content = `<p>${e(t.company.overview)}</p>` + article(t.company.visionTitle,t.company.vision) + article(t.company.missionTitle,t.company.mission) + `<h2>${e(t.company.valuesTitle)}</h2>` + cards(t.company.values);
      if (s.showCredentials) content += article(t.company.credentialsTitle, `${s.companyName} · CR ${s.cr} · VAT ${s.vat} · ${s.licenseNumber}`);
      if (s.showEcosystem) content += `<h2>${e(t.company.ecosystemTitle)}</h2>` + list(s.ecosystem);
      break;
    case 'contact':
      title = t.contact.title; description = t.contact.intro;
      content = `<h2>${e(t.contact.contactTitle)}</h2><p><a href="mailto:${e(s.email)}">${e(s.email)}</a></p><p><a href="tel:${e(s.phone.replaceAll(' ',''))}">${e(s.phone)}</a></p>${s.mobile ? `<p>${locale === 'ar' ? 'الجوال' : 'Mobile'}: <a href="tel:${e(s.mobile.replaceAll(' ',''))}"><bdi>${e(s.mobile)}</bdi></a></p>` : ''}<p><a href="https://wa.me/${e(s.phone.replace(/\D/g,''))}" rel="noopener">${locale === 'ar' ? 'تواصل عبر واتساب' : 'Chat on WhatsApp'}</a></p><h2>${e(t.contact.addressTitle)}</h2><p>${e(s.address[locale])}</p><p><a href="https://maps.app.goo.gl/wj8riLg6QUjbqS9i8" rel="noopener">${locale === 'ar' ? 'افتح في خرائط جوجل' : 'Open in Google Maps'}</a></p><p>${locale === 'ar' ? 'لإرسال طلب عبر النموذج، فعّل JavaScript أو راسلنا عبر البريد الإلكتروني.' : 'Enable JavaScript to send the inquiry form, or contact us by email.'}</p>`; break;
    case 'privacy':
      title = t.privacy.title; description = t.privacy.intro;
      content = `<p>${e(t.privacy.effectiveDate)}</p>` + t.privacy.sections.map(item => article(item.title,item.body)).join(''); break;
    case 'careers':
      title = t.careers.title; description = t.careers.intro;
      content = `<a class="button" href="mailto:${e(s.careersEmail)}">${e(t.careers.cta)}</a>`; break;
    default: throw new Error('Unknown public snapshot route');
  }
  const rest = service ? 'solutions/' + service.id + '/' : name ? name + '/' : '';
  const path = prefix(locale) + rest;
  const alternatePath = prefix(locale === 'en' ? 'ar' : 'en') + rest;
  const nav = ['solutions','industries','methodology','company','contact'].map(item => `<a href="${link(locale,item)}">${e(t.nav[item])}</a>`).join('');
  const body = `<header class="site-header"><a class="brand" href="${link(locale)}"><img src="${base}assets/logo.png" alt="New Space"></a><nav class="desktop-nav">${nav}</nav><a class="language-button" href="${link(locale==='en'?'ar':'en',service ? 'solutions/'+service.id : name)}">${locale==='en'?'العربية':'English'}</a></header><main>${name ? `<section class="page-hero"><h1>${e(title)}</h1><p>${e(description)}</p></section><section class="section policy-content">${content}</section>` : content}</main><footer class="site-footer"><a href="${link(locale,'privacy')}">${e(t.nav.privacy)}</a> · <a href="${link(locale,'careers')}">${e(t.nav.careers)}</a><p>${e(t.footer.copyright)}. ${e(t.footer.rights)}</p></footer>`;
  const heading = `${title} | New Space`;
  const image = siteUrl ? new URL('assets/team.jpg',siteUrl).href : '';
  const canonical = siteUrl ? new URL(path,siteUrl).href : '';
  const meta = `<meta property="og:type" content="website"><meta property="og:site_name" content="New Space"><meta property="og:title" content="${e(heading)}"><meta property="og:description" content="${e(description.slice(0,160))}"><meta name="twitter:card" content="summary_large_image"><meta name="twitter:title" content="${e(heading)}"><meta name="twitter:description" content="${e(description.slice(0,160))}">${canonical ? `<link rel="canonical" href="${e(canonical)}"><meta property="og:url" content="${e(canonical)}"><link rel="alternate" hreflang="${locale==='en'?'ar':'en'}" href="${e(new URL(alternatePath,siteUrl).href)}">` : ''}${image ? `<meta property="og:image" content="${e(image)}"><meta name="twitter:image" content="${e(image)}">` : ''}`;
  let html = shell.replace(/<html[^>]*>/,`<html lang="${locale}" dir="${locale==='ar'?'rtl':'ltr'}">`).replace(/<title>.*?<\/title>/s,`<title>${e(heading)}</title>`).replace(/<meta name="description"[^>]*>/,`<meta name="description" content="${e(description.slice(0,160))}">`).replace('</head>',meta + '</head>').replace(/<app-root>.*?<\/app-root>/s,`<app-root>${body}</app-root>`);
  const directory = join(output,path); mkdirSync(directory,{recursive:true}); writeFileSync(join(directory,'index.html'),html);
  routes.push({path,canonical});
  return html;
}
for (const locale of ['en','ar']) {
  page(locale); // the Arabic home page is the site root index.html
  for (const name of ['solutions','industries','methodology','company','contact','privacy','careers']) page(locale,name);
  for (const service of document.locales[locale].services) page(locale,'service',service);
}
writeFileSync(join(output,'robots.txt'),`User-agent: *\nAllow: /\nDisallow: ${base}api/\nDisallow: ${base}admin\n${siteUrl ? 'Sitemap: '+new URL('sitemap.xml',siteUrl).href+'\n' : ''}`);
if (siteUrl) writeFileSync(join(output,'sitemap.xml'),`<?xml version="1.0" encoding="UTF-8"?><urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">${routes.map(route => `<url><loc>${e(route.canonical)}</loc></url>`).join('')}</urlset>\n`);
// The router uses path URLs. GitHub Pages has no rewrites, so:
// - admin/index.html serves /admin with HTTP 200;
// - 404.html is the full app shell, so any other deep link (including legacy /ar/admin)
//   still boots Angular, which redirects or renders its own not-found page.
const appShell = (title, body) => shell.replace(/<title>.*?<\/title>/s,`<title>${e(title)}</title>`).replace('</head>','<meta name="robots" content="noindex"></head>').replace(/<app-root>.*?<\/app-root>/s,`<app-root><main class="boot">${body}</main></app-root>`);
mkdirSync(join(output,'admin'),{recursive:true});
writeFileSync(join(output,'admin','index.html'),appShell('Content administration | New Space','<p>Loading… / جارٍ التحميل…</p>'));
writeFileSync(join(output,'404.html'),appShell('Page not found | New Space',`<h1>Page not found / الصفحة غير موجودة</h1><p><a href="${base}">Return to New Space / العودة إلى نيو سبيس</a></p>`));
writeFileSync(join(output,'.nojekyll'),'');
console.log(`Generated ${routes.length} bilingual public HTML snapshots. CMS data is excluded.`);
