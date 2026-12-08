import { Component, EventEmitter, Input, Output, forwardRef } from '@angular/core';
import { FormsModule } from '@angular/forms';

@Component({
  selector: 'app-content-editor', standalone: true,
  imports: [FormsModule, forwardRef(() => ContentEditorComponent)],
  template: `
    @if (isArray(data)) {
      <div class="editor-array">
        @for (item of data; track $index; let i = $index) {
          <div class="editor-array-item"><div class="editor-array-heading"><strong>{{ itemTitle(item, i) }}</strong><div><button type="button" class="mini-button" (click)="move(i,-1)" [disabled]="i===0" [attr.aria-label]="arabic?'تحريك للأعلى':'Move up'">↑</button><button type="button" class="mini-button" (click)="move(i,1)" [disabled]="i===data.length-1" [attr.aria-label]="arabic?'تحريك للأسفل':'Move down'">↓</button>@if (canResize()) {<button type="button" class="mini-button danger-text" (click)="remove(i)">{{arabic?'حذف':'Remove'}}</button>}</div></div>
          @if (isObject(item)) {<app-content-editor [data]="item" [path]="path+'.'+i" [arabic]="arabic" (changed)="changed.emit()"/>}
          @else {<textarea rows="2" [ngModel]="data[i]" (ngModelChange)="data[i]=$event;changed.emit()" [ngModelOptions]="{standalone:true}"></textarea>}
          </div>
        }
        @if (canResize()) {<button type="button" class="button outline small" (click)="add()">{{arabic?'إضافة عنصر':'Add item'}} +</button>}
      </div>
    } @else {
      <div class="editor-fields">
        @for (key of keys(data); track key) {
          @if (isObject(data[key])) {<details open class="editor-group"><summary>{{label(key)}}</summary><app-content-editor [data]="data[key]" [path]="path+'.'+key" [arabic]="arabic" (changed)="changed.emit()"/></details>}
          @else if (typeofValue(data[key])==='boolean') {<label class="checkbox-label"><input type="checkbox" [ngModel]="data[key]" (ngModelChange)="data[key]=$event;changed.emit()" [ngModelOptions]="{standalone:true}">{{label(key)}}</label>}
          @else {<label class="editor-field"><span>{{label(key)}}@if (key==='id') {<small>{{arabic?'معرّف ثابت':'Stable identifier'}}</small>}</span>
            @if (longField(key,data[key])) {<textarea [ngModel]="data[key]" (ngModelChange)="data[key]=$event;changed.emit()" [ngModelOptions]="{standalone:true}" rows="3"></textarea>}
            @else {<input [ngModel]="data[key]" (ngModelChange)="data[key]=$event;changed.emit()" [ngModelOptions]="{standalone:true}" [readonly]="key==='id' || key==='schemaVersion'" [attr.dir]="urlField(key)?'ltr':null">}
          </label>}
        }
      </div>
    }
  `
})
export class ContentEditorComponent {
  @Input() data: any;
  @Input() path = '';
  @Input() arabic = false;
  @Output() changed = new EventEmitter<void>();
  isArray(value: any) { return Array.isArray(value); }
  isObject(value: any) { return value !== null && typeof value === 'object'; }
  typeofValue(value: any) { return typeof value; }
  keys(value: any) { return value ? Object.keys(value) : []; }
  label(key: string) {
    const labels: Record<string,string> = { logoUrl:'Logo image URL',heroImageUrl:'Hero image URL',profileUrl:'Company profile PDF URL',showCredentials:'Show corporate credentials (only after verification)',showEcosystem:'Show approved ecosystem names',pmoEmail:'PMO email',careersEmail:'Careers email',cr:'Commercial registration',vat:'VAT number',cta:'Consultation button',id:'Identifier' };
    return labels[key] || key.replace(/([A-Z])/g,' $1').replace(/^./,s=>s.toUpperCase());
  }
  itemTitle(item: any, i: number) { return item?.title || item?.id || `${this.arabic?'العنصر':'Item'} ${i+1}`; }
  urlField(key: string) { return /Url|Email|email|phone|mobile|Number|cr|vat|id/.test(key); }
  longField(key: string, value: any) { return typeof value === 'string' && (value.length > 110 || /description|overview|intro|body|mission|vision|Note/.test(key)); }
  canResize() { return /ecosystem|deliverables|values|sections/.test(this.path); }
  move(i: number, offset: number) {
    const other = i+offset;
    if (other<0 || other>=this.data.length) return;
    [this.data[i],this.data[other]]=[this.data[other],this.data[i]];
    this.changed.emit();
  }
  remove(i: number) { if(this.data.length>1){this.data.splice(i,1);this.changed.emit();} }
  add() {
    const sample = this.data[0];
    const empty = (value: any): any => typeof value === 'string' ? '' : Array.isArray(value) ? value.map(empty) : typeof value === 'object' ? Object.fromEntries(Object.entries(value).map(([k,v])=>[k,empty(v)])) : value;
    this.data.push(sample ? empty(sample) : '');
    this.changed.emit();
  }
}
