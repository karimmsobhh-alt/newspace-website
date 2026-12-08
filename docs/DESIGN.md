# Design C — Human Expertise implementation

The portal follows the previously approved Human Expertise concept rather than introducing a new design direction. A split homepage hero places editorial positioning beside a collaborative-team image. A compact navigation leads to detailed solutions, sector focus, delivery methodology, company information and consultation. The primary action is a concrete conversation rather than a vague sign-up.

## Identity and layout

The supplied New Space logo is retained as a local asset. Deep navy (`#0b2035`) provides contrast and institutional credibility; teal (`#087e87`) marks links, numbered rows and small informational accents. Warm off-white (`#f6f6f2`), pale blue-green and restrained rules keep the page calm. English headings use self-hosted Cormorant Garamond and body text uses DM Sans; Arabic uses self-hosted IBM Plex Sans Arabic. No font CDN is needed at runtime.

Solutions use numbered editorial rows rather than a wall of decorative cards. Sector and engagement sections remain easy to scan, with service-specific line icons. The closing navy call-to-action and quiet footer preserve the concept's hierarchy. Detail pages use the same typographic system, generous spacing and scope lists. The CMS is an intentionally separate working surface with a clear sidebar, overview statistics, draft toolbar, structured editor, inquiry list and explicit publication dialog.

At narrower widths the hero stacks, navigation becomes a menu, service summaries move beneath their headings, and multi-column sections become a single readable flow. Arabic sets `lang="ar"` and `dir="rtl"`, uses logical spacing, and maintains appropriate left-to-right isolation for contact addresses and numbers. The language control keeps the equivalent page and service identifier. Focus outlines, labeled inputs, a keyboard skip control, text error/success states and reduced-motion support are implemented. These source-level provisions do not substitute for manual browser/device accessibility acceptance on the deployment target.

## Content discipline

English and Arabic content are editable in parallel. Services, sectors and engagement identifiers remain stable so navigation and inquiry categorization do not change when titles are translated. The initial text is grounded in the original website-content PDF and approved editorial revisions, with overstated or unverified claims avoided. Credentials and ecosystem names remain hidden until owner review; the profile link is absent until a real approved document exists. See CONTENT-NOTES for provenance and launch review.

The hero is an original illustrative image of fictional collaborators. Both locale captions identify it as illustrative. Replace it with an owner-approved real team photograph if one becomes available; do not describe this image as actual New Space staff or project evidence.

## Editing and publication

Public visitors receive only published API content. Administrators edit a structured document rather than raw HTML, save a private draft, preview it in their authenticated tab, then explicitly publish both locales and shared settings as one version. Content validation and optimistic concurrency are enforced by the API, not merely by disabled controls in the UI.

The hash router provides robust refresh/deep-link behavior on GitHub Pages. Additional public HTML snapshots generated during the root build give static hosts meaningful initial text, but they are seed-based build-time snapshots rather than live CMS server rendering. See DEPLOYMENT for the distinction and content-synchronization procedure.
