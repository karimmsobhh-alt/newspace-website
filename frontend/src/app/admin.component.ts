import { Component, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { SiteService, ApiError } from './site.service';
import { AuthSession, CmsState, Inquiry, Locale, SiteDocument } from './models';
import { ContentEditorComponent } from './content-editor.component';

@Component({selector:'app-admin',standalone:true,imports:[CommonModule,FormsModule,RouterLink,ContentEditorComponent],templateUrl:'./admin.component.html'})
export class AdminComponent {
  readonly site = inject(SiteService);
  readonly route = inject(ActivatedRoute);
  readonly loggedIn = signal(false);
  readonly busy = signal(false);
  readonly notice = signal('');
  readonly error = signal('');
  readonly tab = signal('overview');
  readonly dirty = signal(false);
  readonly confirmPublish = signal(false);
  readonly editLocale = signal<Locale>('en');
  readonly section = signal('home');
  readonly inquiries = signal<Inquiry[]>([]);
  readonly selected = signal<Inquiry|null>(null);
  readonly inquiryLoading = signal(false);
  readonly moreInquiries = signal(false);
  private inquiryOffset = 0;
  readonly revisions = signal<{id:string;version:number;publishedAt:string}[]>([]);
  readonly stats = signal<{inquiries:number;newInquiries:number;publishedVersion:number;draftVersion:number}|null>(null);
  state: CmsState | null = null;
  model: SiteDocument | null = null;
  email=''; password=''; currentPassword=''; newPassword=''; search=''; statusFilter='';
  readonly sections = ['home','services','industries','methodology','engagements','company','contact','privacy','careers','nav','footer','settings'];
  constructor() {
    this.site.setLocale(this.route.snapshot.paramMap.get('lang')==='ar'?'ar':'en');
    document.title='Content administration | New Space';
    if(this.site.token()) void this.restore();
  }
  get isArabic() { return this.site.locale()==='ar'; }
  text(en:string,ar:string){return this.isArabic?ar:en;}
  get editorData(): any {
    if(!this.model)return null;
    return this.section()==='settings' ? this.model.settings : (this.model.locales[this.editLocale()] as any)[this.section()];
  }
  sectionLabel(section:string) {
    const labels: Record<string,[string,string]>={home:['Homepage','الرئيسية'],services:['Solutions','الحلول'],industries:['Industries','القطاعات'],methodology:['How we work','آلية العمل'],engagements:['Engagement models','نماذج التعاقد'],company:['Company','الشركة'],contact:['Contact form','التواصل'],privacy:['Privacy notice','الخصوصية'],careers:['Careers','الوظائف'],nav:['Navigation','القائمة'],footer:['Footer','التذييل'],settings:['Brand & company settings','إعدادات الهوية والشركة']};
    return labels[section]?.[this.isArabic?1:0]||section;
  }
  private failure(error:unknown) {
    this.error.set(error instanceof Error ? error.message : this.text('The operation failed.','تعذرت العملية.'));
    if(error instanceof ApiError && error.status===401)this.loggedIn.set(false);
  }
  async restore(){try{await this.site.request('/api/auth/me',{},true);this.loggedIn.set(true);await this.refresh();}catch(error){this.site.clearSession();this.failure(error);}}
  async login(){
    this.busy.set(true);this.error.set('');
    try{const session=await this.site.request<AuthSession>('/api/auth/login',{method:'POST',body:JSON.stringify({email:this.email,password:this.password})});this.site.setSession(session);this.password='';this.loggedIn.set(true);await this.refresh();}
    catch(error){this.failure(error);}finally{this.busy.set(false);}
  }
  async logout(){try{await this.site.request('/api/auth/logout',{method:'POST'},true);}catch{/* Local session is always cleared. */}this.site.clearSession();this.loggedIn.set(false);this.model=null;this.state=null;}
  async refresh(){
    this.error.set('');
    try{const [state,stats]=await Promise.all([this.site.request<CmsState>('/api/admin/content',{},true),this.site.request<any>('/api/admin/stats',{},true)]);this.state=state;this.model=structuredClone(state.document);this.stats.set(stats);this.dirty.set(false);}
    catch(error){this.failure(error);}
  }
  async open(tab:string){this.tab.set(tab);this.error.set('');this.notice.set('');if(tab==='inquiries')await this.loadInquiries();if(tab==='revisions')await this.loadRevisions();}
  async save(){
    if(!this.state||!this.model)return;
    this.busy.set(true);this.error.set('');this.notice.set('');
    try{this.state=await this.site.request<CmsState>('/api/admin/content',{method:'PUT',body:JSON.stringify({document:this.model,expectedVersion:this.state.version})},true);this.model=structuredClone(this.state.document);this.dirty.set(false);this.notice.set(this.text('Draft saved. The public website is unchanged.','تم حفظ المسودة. لم يتغير الموقع العام.'));}
    catch(error){this.failure(error);}finally{this.busy.set(false);}
  }
  async publish(){
    if(!this.state||this.dirty())return;
    this.busy.set(true);this.error.set('');this.confirmPublish.set(false);
    try{this.state=await this.site.request<CmsState>('/api/admin/content/publish',{method:'POST',body:JSON.stringify({expectedVersion:this.state.version})},true);this.notice.set(this.text('Published. The website will use this version on its next load.','تم النشر. سيستخدم الموقع هذا الإصدار عند التحميل التالي.'));await this.site.reload();this.stats.set(await this.site.request<any>('/api/admin/stats',{},true));}
    catch(error){this.failure(error);}finally{this.busy.set(false);}
  }
  async loadInquiries(reset = true){
    if(this.inquiryLoading())return;
    this.inquiryLoading.set(true);
    try{
      const offset = reset ? 0 : this.inquiryOffset;
      const batch = await this.site.request<Inquiry[]>(`/api/admin/inquiries?take=100&offset=${offset}`,{},true);
      this.inquiries.set(reset ? batch : [...this.inquiries(),...batch]);
      this.inquiryOffset = offset + batch.length;
      this.moreInquiries.set(batch.length === 100);
    }catch(error){this.failure(error);}finally{this.inquiryLoading.set(false);}
  }
  filtered(){return this.inquiries().filter(i=>(!this.statusFilter||i.status===this.statusFilter)&&`${i.name} ${i.email} ${i.organization} ${i.message}`.toLowerCase().includes(this.search.toLowerCase()));}
  reviewInquiry(inquiry: Inquiry){this.selected.set(structuredClone(inquiry));}
  async updateInquiry(){
    const item=this.selected();if(!item)return;this.busy.set(true);this.error.set('');
    try{const updated=await this.site.request<Inquiry>(`/api/admin/inquiries/${item.id}`,{method:'PATCH',body:JSON.stringify({status:item.status,notes:item.notes})},true);this.notice.set(this.text('Inquiry updated.','تم تحديث الطلب.'));this.inquiries.update(items=>items.map(inquiry=>inquiry.id===updated.id?updated:inquiry));this.selected.set(null);}
    catch(error){this.failure(error);}finally{this.busy.set(false);}
  }
  async loadRevisions(){try{this.revisions.set(await this.site.request<any[]>('/api/admin/revisions',{},true));}catch(error){this.failure(error);}}
  async upload(event:Event){
    const file=(event.target as HTMLInputElement).files?.[0];if(!file)return;this.error.set('');this.busy.set(true);
    try{const form=new FormData();form.append('file',file);const result=await this.site.request<{url:string;name:string}>('/api/admin/media',{method:'POST',body:form},true);this.notice.set(`${this.text('Public media uploaded. Paste this URL into the relevant image or document field:','تم رفع الملف العام. انسخ الرابط إلى حقل الصورة أو المستند المناسب:')} ${result.url}`);}
    catch(error){this.failure(error);}finally{this.busy.set(false);}
  }
  exportDraft(){if(!this.model)return;const blob=new Blob([JSON.stringify(this.model,null,2)],{type:'application/json'});const url=URL.createObjectURL(blob);const a=document.createElement('a');a.href=url;a.download='newspace-content-draft.json';a.click();URL.revokeObjectURL(url);}
  async importDraft(event:Event){const file=(event.target as HTMLInputElement).files?.[0];if(!file)return;try{const doc=JSON.parse(await file.text()) as SiteDocument;if(!doc.locales?.en||!doc.locales?.ar||doc.schemaVersion!==1)throw new Error('Invalid bilingual content file.');this.model=doc;this.dirty.set(true);this.notice.set(this.text('Imported locally. Save the draft to validate and store it.','تم الاستيراد محليًا. احفظ المسودة للتحقق منها وتخزينها.'));}catch(error){this.failure(error);}}
  async changePassword(){this.busy.set(true);this.error.set('');try{await this.site.request('/api/auth/password',{method:'POST',body:JSON.stringify({currentPassword:this.currentPassword,newPassword:this.newPassword})},true);this.currentPassword='';this.newPassword='';this.site.clearSession();this.loggedIn.set(false);this.notice.set(this.text('Password changed. Sign in again.','تم تغيير كلمة المرور. سجّل الدخول مجددًا.'));}catch(error){this.failure(error);}finally{this.busy.set(false);}}
}
