export type Locale = 'en' | 'ar';
export interface NamedText { title: string; description: string; }
export interface Service extends NamedText { id: string; summary: string; deliverables: string[]; }
export interface Industry extends NamedText { id: string; }
export interface SiteLocale {
  nav: { solutions: string; industries: string; methodology: string; company: string; contact: string; careers: string; privacy: string; cta: string; explore: string; menu: string; };
  home: { eyebrow: string; title: string; description: string; caption: string; trust: string[]; servicesTitle: string; servicesIntro: string; industriesTitle: string; industriesIntro: string; engagementTitle: string; engagementIntro: string; ctaTitle: string; ctaDescription: string; };
  services: Service[];
  industries: Industry[];
  methodology: { title: string; intro: string; steps: NamedText[]; vettingTitle: string; vetting: NamedText[]; };
  engagements: (NamedText & { id: string })[];
  company: { title: string; intro: string; overview: string; visionTitle: string; vision: string; missionTitle: string; mission: string; valuesTitle: string; values: NamedText[]; credentialsTitle: string; ecosystemTitle: string; };
  contact: { title: string; intro: string; name: string; email: string; organization: string; service: string; phone: string; message: string; submit: string; success: string; error: string; privacyNote: string; notSure: string; required: string; contactTitle: string; addressTitle: string; };
  privacy: { title: string; effectiveDate: string; intro: string; sections: { title: string; body: string }[]; };
  careers: { title: string; intro: string; cta: string; };
  footer: { description: string; copyright: string; rights: string; profile: string; };
}
export interface SiteDocument {
  schemaVersion: number;
  settings: { companyName: string; logoUrl: string; heroImageUrl: string; profileUrl: string; email: string; pmoEmail: string; careersEmail: string; phone: string; mobile: string; cr: string; unifiedNumber: string; vat: string; licenseNumber: string; showCredentials: boolean; showEcosystem: boolean; ecosystem: string[]; address: Record<Locale, string>; };
  locales: Record<Locale, SiteLocale>;
}
export interface CmsState { document: SiteDocument; version: number; publishedVersion: number; updatedAt: string; }
export interface Inquiry { id: string; name: string; email: string; organization: string; service: string; phone: string; message: string; locale: Locale; status: string; createdAt: string; notes: string; }
export interface AuthSession { token: string; expiresAt: string; user: { email: string }; }
