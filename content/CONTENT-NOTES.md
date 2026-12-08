# New Space portal — content notes

## Scope and source material

The bilingual CMS document is `content/seed.json`. `database/seed-content.json` is an identical deployment copy. Both use schema version 1 and the requested structure without additional public fields. English and Arabic are fully authored; the Arabic locale does not depend on English fallback text. Stable IDs remain identical across locales for routing and CMS associations.

Source material reviewed:

- `/home/ubuntu/upload/WebSiteContent.pdf` — service scope, industry focus, delivery and vetting stages, engagement models, contact channels, supplied commercial identifiers and ecosystem names.
- `/home/ubuntu/newspace-portal/Revised-Website-Copy.md` — concise website voice, qualified service commitments, form messaging and publication safeguards.
- `/home/ubuntu/newspace-portal/concepts/03-human-expertise-final.png` — Human Expertise content hierarchy, four primary capabilities, secondary AI and data advisory, collaborative positioning and the selected hero headline.

The English hero title is exactly **“Expertise that turns ambition into delivery.”** Its natural Arabic counterpart is **“خبرات تحوّل الطموح إلى إنجاز.”** No client results, testimonials, project counts, certifications or individual biographies have been invented.

## Hidden details awaiting owner verification

`settings.showCredentials` and `settings.showEcosystem` are both `false`. Keep both disabled in every public rendering, including the footer, company page, metadata and structured data, until the owner has checked and approved the information. Hiding a section in the interface does not make the underlying seed confidential; these are source-supplied company details, not secrets.

The CR, unified national number, VAT number and license number are reproduced as supplied, not independently verified. Confirm the current legal entity, registered Arabic name, activity, license authority, scope and validity against current official documents before enabling credential display. The source's media-regulation license must not be represented as proof of software authorization without confirmation. No license authority, validity date or regulatory approval claim has been added to public prose.

The five ecosystem entries reproduce the English source list: stc; Solutions by stc; Upsource by Solutions; Giza Systems; 7B Technical Transportation Bridges. The source's Arabic rendering of the last name differs from the English spelling. Confirm the exact trading name, the nature of each relationship, and permission to use names or logos before enabling this section. These entries are not asserted to be clients, endorsers or confirmed partners.

`settings.profileUrl` is intentionally empty. Do not display the company-profile download link until an approved, accessible PDF exists at a working URL. The translated link labels are ready for that later asset; no placeholder URL is published.

## Service and delivery approval

Custom software, automation and modernization, quality engineering, and specialist teams are the four primary capabilities. AI and data remains the fifth service and is framed as complementary advisory and research-and-development work, not an established production product or a promise of measurable results. Keep it visually secondary; verify commercial availability and delivery capability with the owner.

The copy preserves discovery and business requirements documentation, UX/UI and architecture, integration and modernization, QA/UAT and code review, infrastructure readiness, specialist engineering and operations roles, PMO governance, and the four-stage talent assessment approach. Relevant sector, privacy and invoicing requirements are scoped with the client rather than presented as universal compliance guarantees.

There are no zero-downtime guarantees, absolute compliance or quality claims, universal ten-year experience assertions, promised staffing availability, guaranteed replacement times or unqualified round-the-clock support commitments. Experience, location, staffing availability, service levels, replacement arrangements and exact deliverables must be agreed in proposals and contracts. Approve the described vetting and verification practices against the company's actual lawful process.

Industry descriptions state the intended service focus, not completed engagements or regulator approval. Obtain supporting evidence and explicit approval before adding case studies, outcomes or experience claims.

## Privacy notice — operational review required before publication

The seed contains a conservative, editorially reviewed bilingual privacy draft derived from the supplied statement and the revised copy's safeguards. The supplied materials do **not** contain a separately legally approved privacy notice. Neither the seed nor this note claims legal review, regulatory certification or a compliance determination.

**Operational and legal review is required before launch.** The responsible owner must verify that the notice matches the actual deployed website, receiving API, database, hosting, email and recruitment processes. In particular:

- Confirm the controller identity, official name, contact address, privacy request owner and any applicable complaint procedure.
- Inventory the exact form fields, request metadata, server logs, error reporting, email handling and any analytics or cookies. Align the notice with actual collection; do not assume analytics or tracking is enabled.
- Identify and document the applicable lawful bases for each purpose. Inquiry submission is not marketing consent. If consent is used, implement appropriate collection, records and withdrawal handling. Any marketing consent must be separate, optional and unticked.
- Confirm recipients, hosting and other processors, subcontractors, storage locations, and any international transfers and applicable safeguards. Do not infer Saudi-only hosting from the company's Riyadh address.
- Adopt and implement retention periods, deletion and backup handling appropriate to each record type. The draft does not invent a fixed retention duration.
- Verify the actual security and access controls. The text deliberately avoids absolute security guarantees.
- Implement proportionate identity verification, privacy request intake and applicable response procedures. The generic reference to the competent authority must be checked against the actual process.
- Review recruitment separately before collecting CVs or adding an application form; the sales inquiry form is not a recruitment upload channel.

The effective date **November 2026** is preserved from the source; it is not confirmation that this rewritten notice was adopted then. The owner must approve and set the real effective date in both locales before publication. Draft status and approval instructions remain in this notes file rather than as editorial placeholders in public copy.

## Contact and interface behavior

Confirm the supplied emails, telephone numbers, office address and map location before launch. The mobile number is not presented as a WhatsApp channel.

The form is designed for required name, email and service selection, with optional organization, phone and project overview. A label of “Work email” must not be used to silently reject legitimate non-corporate email addresses. Apply reasonable input limits and accessible validation. Only display the seed's success message after the receiving service has accepted the inquiry; never show success for a local-only action or a failed request. No response-time promise is made.

Careers directs inquiries to the supplied talent email without listing or inventing vacancies. Keep recruitment information separate from commercial inquiries.

The footer separates copyright and rights strings. The seed uses 2026, consistent with the supplied copy; the application should maintain the displayed year appropriately without adding template placeholders to this content document.

## Arabic and assets

The Arabic locale uses readable contemporary corporate Arabic with matching scope and qualifications throughout services, methodology, privacy, careers and interface messages. Have an authorized native Arabic editor approve the final copy and official company name before launch. Do not infer a verified registered Arabic trade name from the transliterated brand.

The required asset settings are `/assets/logo.png` and `/assets/team.jpg`. This content task does not create or certify those assets. The approved design's illustrative people image must not be described as proof of actual employees, clients or completed engagements.
