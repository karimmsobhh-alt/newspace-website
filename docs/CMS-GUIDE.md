# Operate the New Space CMS

The administrator interface is available at `/admin`, after the static site's base path (for example `https://newspacegroup.sa/admin`). It opens in the language last used in that browser (Arabic by default) and has its own language switch. Old links such as `/#/ar/admin` or `/ar/admin` redirect to `/admin`. This URL is not a security boundary: the API enforces authentication and authorization for every administrator operation.

## Sign in and prepare a content session

Start the API with a real PostgreSQL connection and your first-time `ADMIN_EMAIL` and `ADMIN_PASSWORD`. No usable default administrator password is distributed. A public-only static preview cannot authenticate, save content, publish, upload media, or receive inquiries without a connected API.

After signing in, load the latest draft before editing. The draft response contains a version; safe saves and publication send the expected version back to the API. Keep your original text in a local working copy while making large revisions, but never include inquiry data or credentials in a public content backup.

Administrator sessions are opaque bearer tokens, not cookies. The frontend retains the session in `sessionStorage` for the current browser tab and the API expires it after eight hours. Treat the token like a password, do not paste it into shared URLs or logs, and sign out when finished. Closing a tab normally clears its storage; a successful online sign-out also revokes the session on the server. If sign-out cannot reach the API, the browser clears its local session but server expiry or a password change is still needed to invalidate an already copied token. If a session expires, sign in again and reload the current draft before saving.

## Edit English and Arabic together

The document has shared `settings` and parallel `locales.en` and `locales.ar` content. Editable material includes navigation labels, homepage copy, services, industries, methodology, engagement models, company information, contacts, privacy text, careers copy, footer labels, image references, and document links. Maintain the same scope and qualifications in both languages.

Keep `schemaVersion` at `1`. Retain the required nested structure and stable lowercase item `id` values. English and Arabic arrays must contain matching IDs in the same order. If you add or remove a structured item, make the equivalent change in both locales with all required fields. Do not turn content into executable markup: the API validates plain text and rejects unsupported fields, unsafe URLs, malformed structure, or an oversized document.

A native Arabic editor should approve terminology, official names, numbers, and right-to-left presentation. Review the Arabic page itself, not just the editor fields. Email addresses, telephone numbers, IDs, and URLs can require left-to-right presentation within Arabic text.

## Safe save, preview, and publish

1. Load the newest draft and note that you are editing a draft, not the live site.
2. Make the bilingual changes. Save the draft and wait for a successful API response. Do not assume unsaved editor changes were persisted.
3. Use the authenticated draft preview in the same tab and inspect English, Arabic, mobile layouts, links, and contact details. The preview stays in the editing tab because administrator credentials are intentionally not shared to another tab. A draft preview is for the signed-in editing session; do not advertise it as a public review link.
4. Publish explicitly only after approval. Publishing uses the saved draft and its expected version. Save recent edits first rather than assuming the editor buffer will be published.
5. Open a separate signed-out window or refresh the live site to verify the published result.

Draft saving does not change the API's public content. The public endpoint returns only the published document; unauthenticated visitors cannot fetch an unpublished draft. Draft preview must not be used to expose confidential text in screenshots, shared sessions, or externally hosted files.

If saving or publishing returns a version conflict, someone else has changed the document since you loaded it. **Do not force an overwrite or retry with a made-up version.** Preserve your intended changes separately, reload the newest draft, compare both versions, merge carefully, and then save again. Use **Export content JSON** before reloading if you need to preserve local edits. **Import content JSON** loads a local working copy only; Save draft is still required for server validation and storage. A validation error requires correcting the specified field; a network or authentication error is not a successful save.

The live hash-routed UI fetches published API content on its next load without a frontend rebuild. Separate crawlable snapshots produced by the root build reflect the bundled seed at build time; CMS publication does not regenerate them. Keep them synchronized through the approved build/content process, and do not treat them as a live preview of the database.

Publication records are useful for review and recovery, but are not a substitute for database backups. Do not assume an automatic rollback button exists. To reverse a content mistake, load the latest draft, restore approved values, save, and publish as a new version. Database restoration is an operator task covered by [DEPLOYMENT.md](DEPLOYMENT.md).

## Images and company-profile documents

Use existing `/assets/...` references for bundled files, a returned `/api/media/...` URL for uploaded media, or an approved HTTPS URL. On GitHub Pages, bundled assets follow the repository base path automatically; uploaded media follows the configured API origin. Do not append the Pages repository path to a media URL or append `/api` to `apiUrl`.

Uploads are intentionally public media, not a private document vault. Never upload contracts, personal IDs, inquiry exports, CVs, internal briefs, passwords, or unapproved company information. The API accepts only its allowlisted file formats, with a maximum file size of 5 MB. Use JPEG, PNG, or WebP for images and PDF only for approved public documents; SVG and arbitrary executable files are not accepted. Preserve accessible alternative text and use appropriately compressed images.

Uploading an asset does not publish a draft that references it. However, a successfully uploaded file can already be accessed at its public URL, even while the referencing content remains unpublished. Review the file itself for sensitive content before uploading.

`settings.profileUrl` is deliberately blank until an approved, accessible company-profile PDF exists. Upload the approved PDF, use its returned URL, check that it opens, and then publish the link. Do not invent a profile download or point it at a missing placeholder.

## Inquiries and follow-up

The consultation form sends to the real API, which validates input and stores accepted inquiries in PostgreSQL. It is not an email delivery system. **SMTP and automatic email notifications are not implemented.** An operator must monitor the authenticated inquiry dashboard and contact the requester using approved company channels.

Dashboard records include submitted contact details, the selected service, project message, locale, creation time, follow-up status, and operator notes. Use `new`, `contacted`, `in-progress`, and `closed` consistently. Updating a status records the change; it does not send an email or contact the requester. Keep notes factual and minimal, and do not add special-category personal data without an approved purpose.

The dashboard initially loads the 100 most recent inquiries. Use **Load older inquiries** to append earlier pages and review older conversations; repeat as needed. Search and filters apply to all records loaded in the current view, not to the entire database. Refresh resets to the newest page. Larger exports can also use authorized API pagination. Required fields and accepted service IDs are enforced by the API. A failed or disconnected submission must leave the user aware of the failure rather than showing the seed's success message. Avoid duplicate submissions when investigating a timeout: first check the dashboard for the original record.

The package does not imply a legally approved retention policy or automatic inquiry purge. Assign an owner, adopt an appropriate retention and deletion procedure, and account for backups. Public media uploads are not a substitute for a secure inquiry attachment workflow.

## First publication approval

Before launch, read [content/CONTENT-NOTES.md](../content/CONTENT-NOTES.md). Confirm company identity, current commercial credentials, office location, all contact channels, service availability, and privacy operations. The initial legal identifiers and ecosystem names come from supplied material and are not independently verified. Keep `settings.showCredentials` and `settings.showEcosystem` false until the owner confirms the details and permissions. Hidden display settings do not make those values confidential: the public seed and published JSON remain downloadable.

The collaborative hero image is an illustrative, generated scene with fictional people. It is not evidence of actual employees, clients, a real office, or delivered projects. Do not caption it as a staff photograph. Preserve the supplied brand mark and replace imagery only with appropriately licensed or owner-approved material.

Have the owner approve the bilingual privacy notice against the actual hosting locations, inquiry collection, access, processors, retention, and rights-handling procedure. Set the real effective date. The supplied draft is not legal certification. Verify partner permissions before enabling ecosystem claims or logos, and do not turn sector descriptions into unsupported customer-success claims.

For password changes, use the authenticated administrator password control. Initial bootstrap environment values are not a general password-rotation mechanism. Follow the recovery procedure in [SECURITY.md](SECURITY.md) if access is lost.
