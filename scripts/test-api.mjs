import assert from 'node:assert/strict';
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { randomBytes } from 'node:crypto';

const base = process.env.TEST_API_URL || 'http://127.0.0.1:8080';
const url = new URL(base);
if (!['127.0.0.1','localhost','[::1]'].includes(url.hostname) || process.env.ALLOW_DESTRUCTIVE_TESTS !== '1') {
  throw new Error('This mutating integration test is for an isolated loopback development database only. Set ALLOW_DESTRUCTIVE_TESTS=1 explicitly. Never point it at production.');
}
const email = process.env.ADMIN_EMAIL;
const password = process.env.ADMIN_PASSWORD;
if (!email || !password) throw new Error('Supply explicit local ADMIN_EMAIL and ADMIN_PASSWORD.');
let token = '';
const checks = [];
const records = { inquiries: [], media: [] };
async function request(path, method = 'GET', body, authenticated = false, status = 200, extra = {}) {
  const headers = { ...extra };
  if (body !== undefined && !(body instanceof FormData)) headers['Content-Type'] = 'application/json';
  if (authenticated) headers.Authorization = `Bearer ${token}`;
  const response = await fetch(base + path, { method, headers, body: body === undefined ? undefined : body instanceof FormData ? body : JSON.stringify(body) });
  const text = await response.text();
  const data = text ? JSON.parse(text) : null;
  assert.equal(response.status, status, `${method} ${path}: ${response.status} ${text.slice(0,300)}`);
  return { data, response };
}
function passed(name) { checks.push(name); console.log(`PASS ${name}`); }
async function login(value) {
  const { data } = await request('/api/auth/login','POST',{email,password:value});
  assert.ok(data.token && Date.parse(data.expiresAt) > Date.now()); assert.equal(data.user.email,email);
  token = data.token;
}
const original = (await request('/api/content')).data;
let restored = false;
try {
  assert.equal((await request('/api/health')).data.status,'ready'); passed('PostgreSQL readiness');
  assert.equal(original.schemaVersion,1); assert.equal(original.locales.en.services.length,5); assert.equal(original.locales.ar.services.length,5);
  assert.ok(!('users' in original) && !('inquiries' in original) && !('token' in original)); passed('Direct bilingual public document without administrator data');
  await request('/api/admin/content','GET',undefined,false,401); await request('/api/admin/inquiries','GET',undefined,false,401); passed('Protected CMS and inquiries reject unauthenticated access');
  await request('/api/auth/login','POST',{email,password:'deliberately-invalid'},false,401); await login(password); passed('Invalid credentials rejected; explicit administrator sign-in works');
  assert.equal((await request('/api/auth/me','GET',undefined,true)).data.email,email); passed('Bearer identity validation');
  let state = (await request('/api/admin/content','GET',undefined,true)).data;
  const draft = structuredClone(state.document);
  draft.locales.en.home.title += ' [local integration check]'; draft.locales.ar.home.title += ' [اختبار محلي]';
  const oldVersion = state.version;
  state = (await request('/api/admin/content','PUT',{document:draft,expectedVersion:oldVersion},true)).data;
  assert.equal(state.version,oldVersion+1);
  assert.equal((await request('/api/content')).data.locales.en.home.title,original.locales.en.home.title); passed('Saving a bilingual draft does not change public content');
  await request('/api/admin/content','PUT',{document:draft,expectedVersion:oldVersion},true,409);
  await request('/api/admin/content/publish','POST',{expectedVersion:oldVersion},true,409); passed('Stale save and publish versions return conflict');
  state = (await request('/api/admin/content/publish','POST',{expectedVersion:state.version},true)).data;
  const live = (await request('/api/content')).data;
  assert.equal(live.locales.en.home.title,draft.locales.en.home.title); assert.equal(live.locales.ar.home.title,draft.locales.ar.home.title);
  assert.equal(state.publishedVersion,state.version); assert.ok((await request('/api/admin/revisions','GET',undefined,true)).data.some(r=>r.version===state.version)); passed('Explicit publication atomically releases both languages and records a snapshot');
  const bad = structuredClone(draft); bad.settings.heroImageUrl='javascript:alert(1)';
  await request('/api/admin/content','PUT',{document:bad,expectedVersion:state.version},true,400); passed('Unsafe media URL rejected by full content validation');
  state = (await request('/api/admin/content','PUT',{document:original,expectedVersion:state.version},true)).data;
  await request('/api/admin/content/publish','POST',{expectedVersion:state.version},true);
  assert.deepEqual((await request('/api/content')).data,original); restored=true; passed('Original approved public seed restored after publishing test');
  const inquiry = {name:'Integration Test',email:'integration@example.test',organization:'LOCAL TEST ONLY',service:'custom-software',phone:'',message:'Finite local test; not a real consultation.',locale:'en',website:''};
  const created=(await request('/api/inquiries','POST',inquiry,false,201)).data; records.inquiries.push(created.id);
  const arabic=(await request('/api/inquiries','POST',{...inquiry,name:'اختبار محلي',locale:'ar',service:'not-sure',message:''},false,201)).data; records.inquiries.push(arabic.id);
  await request('/api/inquiries','POST',{...inquiry,email:'invalid'},false,400); await request('/api/inquiries','POST',{...inquiry,website:'bot-field'},false,400);
  const list=(await request('/api/admin/inquiries?take=100','GET',undefined,true)).data;
  assert.ok(list.some(i=>i.id===created.id)); assert.ok(list.some(i=>i.id===arabic.id)); assert.ok(!list.some(i=>i.email==='invalid')); passed('English/Arabic inquiries persist; invalid email and honeypot are rejected');
  const updated=(await request('/api/admin/inquiries/'+created.id,'PATCH',{status:'contacted',notes:'Follow-up recorded in local test.'},true)).data;
  assert.equal(updated.status,'contacted'); assert.equal(updated.notes,'Follow-up recorded in local test.'); passed('Inquiry status and internal notes persist');
  await request('/api/admin/inquiries?take=101','GET',undefined,true,400); passed('Inquiry pagination bounds enforced');
  const form=new FormData(); form.append('file',new Blob([readFileSync('frontend/public/assets/logo.png')],{type:'image/png'}),'logo-test.png');
  const media=(await request('/api/admin/media','POST',form,true,201)).data; records.media.push(media.url.split('/').pop());
  const download=await fetch(base+media.url); assert.equal(download.status,200); assert.equal(download.headers.get('content-type'),'image/png'); assert.equal(download.headers.get('x-content-type-options'),'nosniff');
  assert.deepEqual(Buffer.from(await download.arrayBuffer()),readFileSync('frontend/public/assets/logo.png')); passed('Authenticated media upload round-trips through PostgreSQL');
  const invalid=new FormData(); invalid.append('file',new Blob(['not a real image'],{type:'image/png'}),'invalid.png'); await request('/api/admin/media','POST',invalid,true,400); passed('Mismatched media signature rejected');
  const origin = process.env.AllowedOrigins__0;
  if(origin){const preflight=await fetch(base+'/api/admin/content',{method:'OPTIONS',headers:{Origin:origin,'Access-Control-Request-Method':'PUT','Access-Control-Request-Headers':'authorization,content-type'}}); assert.equal(preflight.status,204); assert.equal(preflight.headers.get('access-control-allow-origin'),origin);}
  const denied=await fetch(base+'/api/content',{headers:{Origin:'https://untrusted.example'}}); assert.equal(denied.headers.get('access-control-allow-origin'),null); passed('Exact-origin CORS permits configured origin and does not authorize unrelated sites');
  const stats=(await request('/api/admin/stats','GET',undefined,true)).data; assert.ok(stats.inquiries>=2 && stats.newInquiries>=1); passed('CMS overview stats reflect persisted inquiries');
  // Remove only the IDs created by this run, through the protected API.
  for(const id of records.inquiries)await request('/api/admin/inquiries/'+id,'DELETE',undefined,true,204);
  const changed=randomBytes(24).toString('base64url'); const oldToken=token;
  await request('/api/auth/password','POST',{currentPassword:password,newPassword:changed},true);
  await request('/api/auth/me','GET',undefined,true,401); await login(changed); passed('Password change revokes existing sessions and new credentials work');
  await request('/api/auth/password','POST',{currentPassword:changed,newPassword:password},true); await login(password); passed('Original local administrator password restored');
  assert.notEqual(token,oldToken); await request('/api/auth/logout','POST',undefined,true); await request('/api/auth/me','GET',undefined,true,401); passed('Logout revokes session in PostgreSQL');
} finally {
  mkdirSync('artifacts',{recursive:true});
  writeFileSync('artifacts/api-test-records.json',JSON.stringify(records,null,2)+'\n');
  writeFileSync('artifacts/api-test-results.json',JSON.stringify({timestamp:new Date().toISOString(),base,restored,checks},null,2)+'\n');
}
console.log(`${checks.length} local integration checks passed. Test media IDs are recorded for local database cleanup.`);
