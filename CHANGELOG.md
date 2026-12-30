# Changelog

This changelog begins at the NubArca product baseline. Earlier development
happened under a different product name; that history is preserved in the
originating repository and is deliberately not reproduced here.

## 0.4.30 — 2026-12-30

- Party hosts can see and copy the six-digit access code for a co-organizer
  or director in the collaborator panel. The same code works if email is off
  or delivery fails. An owner can retrieve the current code for a pending
  invite without replacing the personal link.

## 0.4.29 — 2026-12-22

- Releases publish again: GHCR answered the image push of 0.4.27 and 0.4.28 with "unknown blob", so neither release was signed. Every release workflow now pushes through `scripts/ghcr-push.sh`, which repeats only the push of the already verified image (up to four times), so the published digest is still the verified one. This release carries 0.4.27 and 0.4.28.

## 0.4.28 — 2026-12-22

- Laboratory → Lithophanes now also makes flat monochrome photo panels for
  backlighting. Choose proportional or exact outside dimensions, crop and
  rotate the photo, adjust tones and thickness, and optionally add a dark
  border. Inspect transmission and relief before generating the binary STL.
  The lamp frame stays separate.

## 0.4.27 — 2026-12-14

- Subalbums: an album can be divided into any number of subalbums (Natale, Capodanno, …). A subalbum belongs to its album, never to the library: it is not a tag, it never appears in global search, and it has no link, QR or permission of its own — whoever sees the album sees its subalbums. Within one album a photo sits in at most one subalbum, like a folder; deleting a subalbum deletes no photo. The album page shows a row of subalbum chips (plus "Senza sottoalbum") and the multi-select menu gains "Sposta in sottoalbum"; editors curate, viewers only filter. Shared albums, visual search and "similar" stay inside the open subalbum. A duplicated party keeps the host's subalbums, and an accepted album copy rebuilds them as the recipient's own. Every subalbum write of an album is serialized on the album's row; the database keeps one case-insensitive name per album and only lets a photo name a subalbum of its own album; the previous release can still delete albums that have subalbums.
- Party photos sent before the party: the host chooses how many photos/videos each guest may send from the invitation (0 = off, at most 50), through both the personal invitation and the generic link. Everything sent lands in the album's system subalbum "Inviate prima della festa" and always waits for approval, in its own simple list with "Approva tutte" (which carries on past a failure, reloads and offers to retry what is left). The budget is claimed inside the upload's own transaction, under the party link's row lock and against the budget, link and phase as they stand at that moment: a lowered budget, a revoked link or the party starting stops a batch in progress, and a failure or cancellation consumes nothing. The generic link limits a browser session, not a person, like its other per-guest quotas; the existing per-IP upload rate limit, size caps, server-side media check and mandatory approval bound it.
- Party slideshow source: during the party the regia picks what the slideshow plays: photos sent before, photos of the party, or both alternated in proportion to how many there are of each (50 against 1 is not 1:1). "Sent before" is the photo's provenance for that party, not its subalbum, so filing or deleting the subalbum never changes the slideshow, and a re-approved photo returns to it. The order is computed by the server, so web and TV follow it without an app update. The host and the delegated regia (a Party Crew role with `screens.manage`) choose the source; the per-guest budget stays with whoever configures contributions.

## 0.4.26 — 2026-12-09

- Lithophane engine versions: projects, pixel maps and checkpoint strips now record the engine that drew them. A generation resumed across an update discards checkpoints of another engine (keeping the map only when provably identical) instead of joining strips of two engines; finished STLs are never touched. History and saved previews show the STL's real size and triangle count, and an older project's preview says it is indicative. New STLs name their engine in the header, and a pinned fingerprint test forces a new engine number for any future geometry change.
- Lithophane millimetre fields: an empty, unfinished, non-numeric or out-of-range value now blocks the preview and the STL (Enter included) and says so, instead of silently sending the previous number.
- TV speech bubbles: transparency now applies to the fill only. At 100 % the outline, the tail and the cloud's puffs stay fully visible, as on the web and in prints, and the TV draws exactly the same rectangle, tail and cloud geometry.
- Laboratory Cutout: rendering the bubble, copying, downloading and saving reuse the cutout already shown instead of running the AI again, so what is saved is exactly what was seen. The result is kept briefly in server memory, per owner and photo version, and every reuse re-checks the photo is still yours. The Cutout and Lithophane waiting lists no longer count trashed or hidden photos towards their 200-photo limit; restored photos return to their place.

## 0.4.25 — 2026-12-08

- Backend full verification is green again: two PostgreSQL migration tests read documents through today's corpus code on a database stopped at an August migration, before the October `SourceKind` column existed. They now prove the August backfill on the historical schema, carry the same seeded library on to the latest migration (the real upgrade path, which works) and only then read it with today's code.
- Pull-request CI compiles the real Fire TV bundle (Metro + Hermes) whenever the TV app, the shared contracts or the TV bundling inputs change, so a break like the 0.4.22/0.4.23 OTA failure now fails the pull request instead of the release. It uses no signing material and publishes nothing. The check that refuses runtime imports from outside `tv/` now reads the syntax tree, so multi-line imports, re-exports, `export *`, dynamic `import()` and `require()` are caught too.

## 0.4.24 — 2026-12-08

- TV OTA bundle builds again: the TV's speech bubble imported its cloud geometry from the shared contracts package, which the TV bundler cannot reach, so the 0.4.22 and 0.4.23 OTA bundles failed. The TV now keeps its own copy, checked against the contract by a test, and a test refuses any non-type import from outside `tv/`.

## 0.4.23 — 2026-12-08

- Standing plug tube without the collar: a 1.6 mm ring inside the sphere carries the tube's bore up and returns to the shell at 45°. Near the opening the sphere's floor is almost flat, so before the tube and the sphere shared only one or two printed layers and the tube came off cleanly. The outside is unchanged, the bore stays clear and nothing overhangs more than 45°.
- Lithophane photo height: a new "Height on the sphere" slider raises or lowers the photo from the equator (−60° to 60°). The photo is now laid with a projection centred on itself, so it keeps its shape wherever it sits and its edges narrow far less (with the default frame the middle of the top and bottom edges keeps about 83% of its width, against 56% before). The slider stops before the photo, corners included, reaches the opening, and words above or below the photo move with it. New projects use it; existing projects keep their original drawing until the slider is used.

## 0.4.22 — 2026-12-08

- Speech bubbles everywhere (owner and party prints, album photo text, guestbook memories, Laboratory cutout, TV): the bubble can now be the existing rectangle or a classic comic cloud with two trailing puffs on the tail side, and its white fill has an adjustable transparency (0 % solid to 100 % outline only). The outline and the words stay fully visible. Saved designs keep the opaque rectangle.

## 0.4.21 — 2026-11-30

- Standing plug tube without the collar: the sphere is now cut where its inner surface reaches the tube's bore, so the shell rests on the tube's whole wall and the two print as one fused piece. Before, the tube met the sphere only on the circle of the opening, held by a sliver a few tenths of a millimetre thick. Projects with a collar-free tube get the new joint when regenerated.

## 0.4.20 — 2026-11-28

- Lithophanes: the millimetre fields (diameter, LED opening, walls, surface step, plug tube, text height) accept both "20,5" and "20.5" and no longer trip the browser's whole-number check when the STL is generated. An unfinished decimal is never reset to zero while typing.
- Soft ("Ovattata") finish: irregular, organic padding — rotated fractal noise read through a second warping field, so tufts vary in size and shape and never form a repeating pattern. Projects that use it get the new surface when regenerated.

## 0.4.19 — 2026-11-28

- Lithophanes: the LED opening is entered in tenths of a millimetre.
- Standing plug tube: it now leaves the sphere's own rim, without the wider collar ring in between (the collar stays available as an option), and can end in a removable 0.16 mm × 5 mm first-layer brim so the sphere stands on the bed while printing. Projects made with 0.4.18 keep their geometry.
- The soft ("Ovattata") finish stays off by default; a test now pins that, when chosen, it covers the transparent part of a cut-out photo around the subject as well as the background.

## 0.4.18 — 2026-11-25

- Lithophane studio: adjustable soft shell texture, transparent-source coverage, 0.4 mm shell with internal fit, signed text angles, collapsible design controls, enlarged preview and separate project history.
- Lithophane standing base: optional plug-in tube under the collar, with its own length and wall thickness. Its outside equals the opening; its bore is the opening minus twice the wall. Projects without it keep their settings and mesh unchanged.
- Laboratory Cutout: independent permission and owner-private photo queue, shared speech-bubble editor, standard PNG ingestion and direct transfer of the saved file to Lithophanes.

## 0.4.17 — 2026-11-24

- Party album photographs keep one membership and their immutable originals, with optional album-local text or a positioned speech bubble. Guests edit only their own uploads; the organizer edits any eligible album photograph. The guest gallery marks “Caricata da te” independently of edit privileges.
- “Testo e fumetto” opens from the party photo viewer and the organizer’s album content actions. Saved edits refresh the web and native TV slideshow in place; optimistic versions refuse stale overwrites.
- Party, owner and verified share printing choose the original or the decorated photograph, then optionally add personal text or another bubble to that print only. Source versions and personal composition are checked before reserving paper; idempotency distinguishes changed compositions.
- Published guestbook memories print through the existing party printer and budgets, keeping their photograph, dedication, signature, framing and bubble together. The book’s visibility and moderation still apply; printing creates no album item and survives removal of the source album photograph.
- Decorated party photographs are rendered once per version and kept in a bounded in-memory cache; browsers keep the current version like any other derivative and revalidate an older one.
- A guestbook memory can be printed even when it is older than the book's most recent page.
- A print bubble on a halved 20x15 is placed by its photographs' orientation; a text position without words no longer changes an owner print's digest.
- Additive migration: nullable album text/layout, a defaulted album text version and a nullable party print request fingerprint. Existing photos, memories and jobs retain their previous behavior.

## 0.4.16 — 2026-11-24

- Litofanie: testo centrato sulla sfera, con spostamenti orizzontali e verticali in gradi; anteprima e STL usano le stesse coordinate. I progetti precedenti conservano le posizioni originali.
- Foto e guestbook: testo sotto la foto, sovrapposto o in un fumetto; posizione e dimensioni regolabili, trascinamento e tasti freccia nell’anteprima. La composizione viene conservata nel book e resa sulla stampa, anche dagli album condivisi abilitati.
- Guestbook: le nuove composizioni vengono mostrate anche sulle TV web e Fire TV aggiornate. Migrazione additiva di una colonna nullable per la posizione del testo.

## 0.4.15 — 2026-11-24

- Fix the PostgreSQL game/guestbook concurrency test's reset sequence: after
  revealing the next activity, start it before opening its vote. A deterministic
  regression repeats the game-winner path and verifies the return to the
  slideshow; the CI gate requires it to run and pass.
- Browser TV end-to-end tests wait for Chromium’s announced DevTools endpoint
  on an OS-assigned port, with a bounded startup deadline and diagnostic output
  on early exit or timeout. Browser restart still reuses the display profile.
- Owner print test photographs use a unique EXIF identifier instead of random
  corner pixels, preserving the uniform colours used to verify full bleed.
- Direct AI preload checks its monotonic deadline after each native stage and
  before readiness, so a delayed cancellation timer cannot accept an overdue
  preload or start another model after the budget is spent.

## 0.4.14 — 2026-11-19

- **Hanging lithophanes keep their spherical outline.** New hanging projects
  replace the flared sacrificial foot with a 1 mm internal collar, 2 mm deep,
  and a matching straight cap spigot. The cap continues the original sphere;
  there is no projecting pedestal or bayonet. Fit still needs a print trial.
- **Inward brims on both parts.** An optional 0.16 mm first-layer annulus is
  included in the body and cap STLs, extending only inward (5 mm on the body,
  3 mm on the cap). Remove both thin brims before assembly to restore the
  chosen clear opening. The exterior and fitting surfaces are not widened.
- Saved projects retain their existing anchor/lip geometry and resumable
  output. The new options are omitted when false; no migration is required.

## 0.4.13 — 2026-11-18

- **Frame the photograph before placing it on the sphere.** A square or
  rectangular 2D crop uses drag, keyboard and zoom. A separate size slider
  scales the selected area without cropping it again; angular coverage is
  derived from its proportions and kept clear of the opening.
- **External lithophane relief** is the new editor default. The inner sphere
  stays regular and photo/text thickness varies on the outside. The diameter
  describes the background sphere; thick photo areas may project beyond it.
- **Standing and hanging spheres.** Standing keeps the tested pedestal.
  Hanging prints opening-down, with photo and words upright after turning the
  sphere over, plus an optional broad sacrificial anchor with a cut groove.
  A separate full cap STL restores the sphere's curve, with a 0.8 mm locating
  lip for an adhesive joint, a 4 mm cable bore and lateral thread windows.
  The preview distinguishes assembled appearance and printing orientation.
  Cap downloads are owner-private, permission-checked and available only once
  the project is ready. No partial/test-section export is added.
- Previously saved settings, persisted maps, retry checkpoints and STLs retain
  their geometry. No database migration is required. Fit, foot removal, bond
  strength and the illuminated seam need physical printing acceptance.

## 0.4.12 — 2026-11-17

- **Vertical pedestal for spherical lithophanes.** New projects start with a
  short, wider annular collar, scaled to the LED opening: a 20 mm opening has
  a 2 mm high base with at least 28 mm outer diameter. The clear bore continues
  through the foot, which joins the sphere in one closed mesh and appears in
  the preview. The option can be switched off; previously saved projects keep
  their geometry and resumable generation. Photo thickness and the dome are
  unchanged. No migration is required.
- **Lithophanes: the parameters are always there.** The editor no longer waits
  for a photo to be chosen: it opens straight away (as a words-only lithophane
  until a photo is picked from the waiting list), so the shape, thickness and
  text controls are visible even when no photo has been sent to Lithophanes.

## 0.4.11 — 2026-11-15

- **Photos reach Lithophanes the way they reach Plates.** Select photos in the
  Library, a list or an album and choose *Add to → Lithophanes*. They wait in
  Laboratory → Lithophanes, in the order sent, until a generation uses them or
  the owner removes them; the page's own search grid is gone. The waiting list
  is owner-private, holds references only (no bytes are copied), shows small
  thumbnails, and a trashed photo drops out of it. Albums now offer *Add to →
  Plates* as well.
- **Independent background wall.** A new *Background thickness* (0.4–2 mm,
  default 0.8) sets the sphere's wall outside the photograph, while minimum and
  maximum thickness stay for the photo alone; a white photo pixel still uses
  the minimum. Only the inner surface moves, the outside stays a perfect
  sphere, and the photo's edge blends into the background over about 2 mm so
  the wall never steps. The preview shows the actual wall. Projects saved
  before keep their exact geometry.
- **Words on lithophanes, or words alone.** A lithophane can carry one or two
  lines of the owner's text (up to 60 characters), below the photo, above it or
  on its foot, with a letter height in mm (3–30, default 8). The letters are the
  thickest wall, so they read dark when lit, and they keep their shape on the
  curve. *Create a text-only lithophane* makes a sphere of words without any
  photo. Words are drawn into the same map as the preview and the STL, so the
  preview is what prints. Projects without text are stored exactly as before.
- **A choice of typeface for the owner's own words**, shared by lithophanes and
  the line in a framed print's band: NubArca (the band's face until now, still
  the default), Elegant (DM Serif Display), Handwritten (Kalam), Marker
  (Caveat Brush) and Script (Dancing Script) — all SIL Open Font License, the
  same files in the browser preview and on paper. Album-share prints offer it
  too.
- Additive migration `AddLithophaneQueue` (new table only).
  See [Lithophanes](docs/lithophanes.md).

## 0.4.10 — 2026-11-14

### The TV update follows every release on its own

- **A release that changes the TV publishes its OTA by itself.** The Release
  workflow now calls `TV OTA release` whenever no published OTA is still the
  bundle of the new commit, so nobody has to run it by hand before
  **Install** works.
- **A release that does not change the TV reuses the last OTA.** A TV bundle
  built from an earlier commit is accepted when nothing the TV is built from
  (`tv/` and the two TV release workflows) changed since
  (`scripts/lib/tv-bundle-source.sh`). The updater looks for it, and both TV
  importers check the same rule before installing it. Before, every release
  after a TV change waited for a TV build of its own exact commit.
- A change to the TV importers alone no longer counts as a TV change.

## 0.4.9 — 2026-11-13

- Laboratory now includes owner-private spherical lithophanes: choose an existing
  photo, adjust sphere dimensions, LED opening, framing and tones, inspect an
  orientable illuminated preview, and generate/download a binary STL in mm.
- Generation uses the existing priority-aware worker, immutable strip checkpoints,
  cancellation, retry/lease recovery and bounded streaming assembly. Originals
  are untouched; generated artifacts participate in storage ownership/cleanup.
- Adds the composite Laboratory permission, additive schema and Member grant,
  four-language UI, geometry/topology, workflow, privacy and recovery tests.
- A sphere too large for the triangle budget at the chosen surface step now says
  so and offers the finest step that fits, instead of a generic invalid-values notice.
- After an STL is ready its assembly strips are released, roughly halving a
  finished project's storage. A retried creation stays idempotent after the
  source photo is purged. A preview says when the zoom is below the point where
  it changes the photo, and numbers follow the app's language.
  See [Lithophanes](docs/lithophanes.md).

## 0.4.8 — 2026-11-12

### Mail becomes a real mail application

- **The Mail view fills the page and every pane scrolls on its own.** Folders,
  list and reader are independent scroll boxes inside a workspace sized to the
  room the NubArca shell leaves; a long list, open filters or a very long HTML
  message no longer turn the page into a long document. Documents and Imports
  keep their ordinary scrolling page.
- **Three layouts**, picked from the mail toolbar: reading pane on the right
  (the default), reading pane below, and list only (the message opens on its
  own and closing it returns to the same row, scroll position and filters).
  The choice and the panel sizes are remembered in the browser
  (`nubarca.mail.layout.v1`), never in the URL.
- **Draggable dividers** between folders, list and reader: mouse, touch or
  keyboard (arrows, Shift for big steps, Home/End, Enter or double click for the
  default), clamped so no pane drops below its minimum, re-clamped when the
  window or the NubArca navigation changes width.
- **Responsive by the workspace's own width**: folders become an overlay when
  there is no room for them (a modal panel: focus inside, Escape closes it from
  anywhere), "below" or "list only" take over when two panes do not fit, and a
  phone gets the list full screen and a dedicated reading view. Whether a
  layout fits is judged on the workspace's own box, so a layout that hides the
  toolbar can never flip itself back.
- **List**: compact rows in a narrow column, a table with columns when the list
  is wide; clear selected/hover/focus states, readable dates, explicit
  placeholders for a missing sender, subject or date, a count of the loaded
  messages, Up/Down/Home/End between rows. Paging stays 50 at a time.
- **Search**: a "Filtri" button that shows how many criteria are in force; the
  panel has a height ceiling so it never pushes the reader off screen.
- **Reader**: compact header (sender, recipients, date) with the rest under
  "Dettagli", attachments as cards, a sticky action bar, each new message
  starting at its top while the list keeps its place. The HTML body keeps the
  same sandbox, CSP and sanitisation; its frame now re-measures when its pane
  is resized.

## 0.4.7 — 2026-11-10

### A custom logo on printed sheets

- **An album can have its own logo for prints** (album settings, and the
  party's "Schermi e stampa" for its main album): an image uploaded into the
  owner's library, referenced like a party cover and re-checked on every use,
  so a logo sent to Trash or into the Private Vault simply stops being offered.
  A party inherits its main album's logo. Migration `AddAlbumPrintLogo` adds
  the nullable `albums.PrintLogoFileItemId` and `albums.PrintLogoOptional`
  (default false); automated and compatible with the previous application.
- **Whoever prints chooses the logo**: the NubArca mark, the album's logo
  (preselected when there is one) or none. The album's logo takes the mark's
  place — before the name on "Sulla foto", where the wordmark stands in a
  band — in its own colours and proportions.
- **At a party a logo stays mandatory** unless the owner switches on "Alla
  festa si può stampare senza logo". The owner's own print and a share's print
  could always leave the mark out, and still can.
- Previews are small derived PNGs (`/api/albums/{id}/print-logo/image`,
  `/api/party/{printToken}/print/logo`, `/api/album-share/{token}/print/logo`):
  never the original, never the file's id on a public surface.

## 0.4.6 — 2026-10-22

### Help assistant and system RAG removed

- **The Help assistant is gone**: the "Ask NubArca" page (`/help`) and its
  menu link, `/api/help/ai/*`, the product-help corpus built into the API image
  (`help-knowledge build`), `Assistant__HelpModel`, the `help-default` Compose
  profile and the legacy `ExternalHelp__*` settings. The document assistant and
  the Assistant substrate stay, still off by default.
- **The system RAG index is gone**: the `product-help` and
  `nubarca-repository` domains, the Git repository reader, the system indexer,
  its cache and evaluator, and the `rag` CLI. Document search keeps its own
  tables and does not change. `rag seed-profiles` and `rag validate-model` are
  now `documents seed-profiles` and `documents validate-model`.
- **Semantic document search needs its per-domain keys.** The installation-wide
  `Rag__SemanticEnabled` / `Rag__TextEmbeddingProfileKey` are removed; they were
  never inherited by `user-documents`, so nothing that worked stops working.
  The document assistant's bounds moved from `Assistant:Help:*` to
  `Assistant:Bounds:*`; a bound still set under the old name keeps applying
  (the new name wins), so an upgrade never loosens a configured limit.
- **The late-interaction visual reranker is gone** (the ColVision seam,
  `MaxSim`, the `LateInteractionEnabled` / `LateProfileKey` settings and the
  multi-vector ceilings). It was measured and never promoted; dense visual
  retrieval is unchanged.
- **The AI tags/captions skeletons are gone**: `Ai__TagsEnabled`, the
  `ai-tags-generate-backfill` job and the tagging/captioning backend seams. The
  migration closes any queued or running job of that type as cancelled.
- **The documents status endpoint moved** from `/api/assistant/documents/status`
  to `/api/documents/status`, with the same `document-search.access` check.
- **Migration `RemoveSystemRagIndex` drops** `rag_sources`,
  `rag_domain_sources`, `rag_chunks`, `rag_chunk_embeddings` and the
  `rag_chunk_embedding_vectors_384` mirror, and cancels leftover AI tags jobs.
  Its Up/Down runs on PostgreSQL in the CI merge gate. It deletes only the system index,
  which held product documentation and repository code, never user data. It is
  not an automatic migration: it runs through the manual, backed-up path.

## 0.4.5 — 2026-10-22

### Aesthetics Lab removed

- **The experimental Aesthetics Lab is gone**: the web page (`/lab/aesthetics`),
  the gallery action that added photos to it, the TV Beauty Lab with its QR
  phone upload, the `laboratory.aesthetics` permission and the HumanAesExpert
  sidecar with its install script, Compose overlay and `HumanAesExpert__*`
  settings. The Laboratory keeps Plates.
- **Migration `RemoveAestheticsLab` deletes what the lab stored.** Before
  dropping its six tables it gives back the blob references the lab held: a
  photo that was also in the library keeps its library reference, while an
  image or rendition only the lab used drops to zero and is reclaimed by the
  blob janitor after the usual grace period. It also removes queued lab
  analysis jobs and the retired permission from every role. It is not an
  automatic migration: it runs through the manual, backed-up path.
- **Older TV builds**: until the TV receives the OTA that removes the Beauty
  Lab entry, choosing it there reaches endpoints that now answer 404.

## 0.4.4 — 2026-10-22

### Mail and document search are enabled per role

- **Two new permissions** in the role editor: **Posta** (`mail.access`) and
  **Ricerca documenti** (`document-search.access`). Until now MailArchive and
  the document search and assistant were open to every signed-in user.
- **Document search is its own decision.** `document-search.access` is
  separate from **Ricerca semantica** (`semantic-search.access`), which keeps
  covering photos and videos only: enabling one never opens the other.
- **Without Posta**: the Posta entry and the "Origine email" panel disappear,
  every `/api/mail` route answers 403, and an import already running stops at
  its next slice as *cancelled*, resumable once the permission is back.
- **Without Ricerca documenti**: the Documenti page, document search, the
  indexing status and the document assistant are refused, and automatic
  indexing skips that owner. Granting it later indexes the documents the
  owner already holds, without a manual backfill.
- **Nobody loses anything on upgrade.** Member receives both permissions,
  Administrator always holds every permission, and Restricted and custom roles
  get them only when an operator adds them.

## 0.4.3 — 2026-10-22

### Search inside your documents

- **Documenti** (`/documents`): search your own documents by words and, when
  enabled, by meaning. Results are grouped by document, with a short excerpt,
  the section and the exact place: PDF page, slide, sheet or section. Nothing
  is ever shown from another person's files, the Private area or the trash.
- **Pages that only look like the search** (a chart, a table, a diagram) are
  listed apart, as places to look, with a message that says no text confirms
  them (or that text search is not available yet) rather than "nothing
  found". They are never used to answer in the Assistant: the chat still
  answers only from text that says it.
- **Indexing is a background job per document**, with progress and per-step
  state, started automatically on upload and restore when document AI is
  enabled. It is off by default; `documents backfill` and `documents progress`
  are the operator commands.
- **A replaced document answers only from its new content.** From the moment
  a file is replaced, its old text no longer appears in search or in the
  Assistant, even before it has been read again.
- **Ready for other sources.** The index is keyed by source, so a later source
  such as imported mail can be searched the same way without touching files.
- **Benchmark harness** (`scripts/document-bench`) for choosing the text
  embedding, OCR and visual models on the target server, offline and
  reproducible. No model changes in this release: photos, video and their
  models are unchanged.
## 0.4.2 — 2026-10-21

### MailArchive: Outlook PST archives

- **Import an Outlook PST** you have uploaded to Files from **Posta →
  Importazioni**. The import runs in the background, shows its progress and
  failures, can be stopped and resumed, and never imports a message twice.
- **Read your mail** in the mail view (folder tree, message list, reader) or
  as documents, and **search** by sender, recipient, subject, dates and
  attachments. The quick search also looks in the message text, including
  forwarded messages, by word beginnings («fattur» finds «fatture»); mail
  imported before text search existed is indexed in the background, and the
  search says so until it is done. HTML
  mail is cleaned and shown without scripts or remote images.
- **Attachments become normal files** under `Posta/<archivio>/…` in Files,
  with the usual dedup. A file opened from Files shows the email it came
  from.
- **Imported mail cannot be changed**, only read, searched and deleted.
  Deleting a message keeps its attachments, and importing the same PST again
  does not bring it back.
- **A PST that cannot be fully read** ends "completed with errors" and lists
  the unreadable folders; the next import reads it again and picks up what
  has become readable.
- **The PST is parsed in a sandbox**: as an unprivileged user, with no
  inherited settings, no network, no other programs, access only to its own
  copy of the PST and its work folder, and memory and CPU limits. What it
  produces is read back without following links, so it cannot point
  NubArca at any other file.
- **PSTs written by other tools keep their recipients.** Some files (the
  public Enron mailboxes, for one) store recipient tables in a form the PST
  reader used to reject, so To/Cc/Bcc were missing; they are now read.
- Everything stays private to the owner. Operations and limits:
  `docs/mailarchive/operations.md`.

## 0.4.1 — 2026-10-20

### Every release has its own version number

- **The version goes up with every release.** Each merge into `main` is a
  release, so each one raises the patch (0.4.1, 0.4.2, …); the minor goes up
  (0.5.0) only for a more important release. The administration page's update
  screen therefore always shows a different version for a different release.
- CI refuses a pull request into `main` whose version is not above `main`'s
  (`scripts/check-release-version.py`), so the bump cannot be forgotten.

## 0.4.0 — 2026-10-20

### Selection, lists and album order

- **Tapping a photo always opens it**, even while selecting. The round control
  on each tile, Ctrl/Cmd, Shift ranges and long press select; the viewer has
  its own select toggle (and the `x` key). The selection survives tab, album,
  filter and page changes, and the count opens a tray of the picks.
- **One selection per account, on every device.** The server keeps it, so what
  is picked on the laptop is picked on the phone, the browser TV and the
  Fire TV / Android TV Personal Area.
- **Lists** (`/lists`): named sets of your own photos that you can create,
  rename, duplicate and delete. A photo can sit in many lists, and a list is
  references only, never copies. A list opens in the usual workspace, with
  album, Trash, Vault and Print actions plus «Rimuovi dalla lista».
- **On TV**, OK in the grid opens a photo and OK in the photo selects it.
  LEFT/RIGHT move, PLAY/PAUSE runs the slideshow, and UP opens an action bar.
  BACK closes the bar, then the viewer, and returns to the same tile.
- **Print picker:** a tap shows the photo whole, with zoom and next/previous,
  and it can be chosen from there. With more photos than the format takes,
  the studio asks which to print instead of choosing for you.
- **Personal picks in shared albums**, visible only to you and kept on your
  other devices. From them you can withdraw your own contributions. Party
  guests can pick photos for printing on the hub, and the picks start the
  print sheet.
- **Albums follow the date taken**, newest first, and the owner can turn an
  album around («Ordina dal meno recente / più recente»). Members, TV and the
  party wall see the same order. Su/Giù reordering is gone.
- **«Imposta come copertina dell'album»** is the last action of the viewer
  inside an album, for the owner and for editors.
- Three additive migrations (`AddMediaLists`, `AddAlbumScopedSelections`,
  `AddAlbumSortDirection`), all compatible with the previous image.
  `PUT /api/shared-albums/{id}/order` and `POST …/items/{id}/move` are removed.
  The TV app changes arrive with the next TV OTA.

### Printing: a 20x15 of two 10x15 is two 10x15 files in one print job

- **Two 10x15 photos are no longer always framed.** Each one takes the style
  a single 10x15 takes: to the edges (the default) or framed.
- **Each 10x15 has its own date.** With the date turned on, each of the two
  photos prints its own date, and the preview shows both.
- **Each 10x15 is its own file.** The server renders each 10x15 on its own,
  exactly as it prints alone; for the four strips that means two twin
  strips. The Print Box downloads each file separately and hands both to one
  CUPS job, which the DNP driver joins on the 6x8 sheet and cuts.
- **Needs Print Agent 0.11.0.** An older box is not handed these prints: they
  wait in the queue until the box updates.

### Printing: two 10x15 and four strips on 20x15 paper

- **With 20x15 in the printer, the owner's print studio offers two more
  formats.** **Two 10x15 photos** puts two photos on one sheet, which comes
  out as two 10x15. **Four strips** puts four photo strips on one sheet: four
  different strips (16 photos) or the same strip four times (4 photos). Both
  are framed like a 10x15, and the preview shows the whole sheet.
- **It is the DNP DS-RX1HS's own way of doing it.** The Print Box sends the
  sheet as one print job of two 10x15 pages. With 6x8 media loaded,
  Gutenprint's DNP driver joins the two pages on one sheet and the printer
  cuts it in two, or, through the strip queue's 2-inch cut, into four strips.
- **Needs Print Agent 0.10.0 on CUPS.** A box offers these formats only when
  its driver has the DNP's cut 6x8 sizes. A Windows agent and an older box
  never report them, so the studio does not offer them there.

### Copy subject: lift a photo's subject off its background

- **✂ in the photo viewer** cuts the subject out of one of your photos, like
  "Copy Subject" on an iPhone: a transparent PNG you can **copy**,
  **download**, or **save to NubArca** as a new file next to the photo. The
  original is never touched.
- **The same ✂ in the mobile app viewer**: **Share** sends the PNG through the
  system share sheet (to a chat, Google Photos or any other app), and
  **Save to NubArca** files it beside the photo. It uses only modules the app
  already ships, so it asks for no new permission; it reaches phones with the
  next mobile build.
- **Tap a subject to keep only that one**, on the web and in the app: with
  two people in the cutout, tap one and the other goes. **All subjects**
  goes back, and copy, share and save act on what is shown. It uses SAM 2.1
  tiny (Apache-2.0) to tell which subject was tapped, while the edges stay
  BiRefNet's. It is a separate opt-in
  (`Ai__SubjectCutout__PointSelection__Enabled=true`, model exported with
  `scripts/export-sam2-point-onnx.py`).
- **Print "Esce dalla foto" (Pop out)**: a new style for a single photo in
  the owner's print studio. The photo sits in a frame with deep paper above
  it, and the subject breaks out over the frame's top edge with a soft
  shadow. NubArca proposes the framing that makes it break out, the owner can
  retouch it, and the preview shows the sheet as it will print. The printed
  subject uses the original's own pixels, so it continues across the edge
  without a seam. Owner's own prints only: never through an album share or a
  party.
  With tap-a-subject on, **tap the one person who should pop out**: the
  print sends only that point and the server lifts the same person again.
- Photos a phone stored turned (EXIF orientation 6/8) are cut out upright, and
  their pop-out lines up with the printed photo. A tap on the background now
  selects nothing, even when the model proposes a nearby person; a tap on
  hair or a soft edge still selects its subject. The first cutout after a
  restart gets 240 s (`Ai__SubjectCutout__TimeoutSeconds`) to compile the
  models. The SAM export script refuses an unpinned `sam2` checkout or a
  checkpoint whose SHA-256 is not Meta's.
- Runs on your own server with BiRefNet-lite (MIT), on request only. Off by
  default; the operator places the model and sets
  `Ai__SubjectCutout__Enabled=true` (see
  `docs/model-deployment/subject-cutout.md`).

### Printing: a print held up by the network goes out in seconds

- **A queue no longer stalls for two minutes** when the Print Box loses the
  network for a moment. A print it had already taken is tried again a few
  seconds later, before any other, and still prints once. A print whose
  hand-over to the box was lost goes back to the queue after 30 seconds
  instead of 2 minutes.
- **The Print Box keeps its Wi-Fi awake.** The installer turns Wi-Fi power
  save off, which made the box's requests to the server stall or fail. It
  comes with Print Agent 0.9.1: a box already on 0.9.1 or later keeps it on
  every update, an older box gets it by running the printer page's
  **Update instructions** once.
- **A Print Box whose Wi-Fi stops carrying anything reconnects by itself.** A
  Wi-Fi can stay connected while nothing gets through it, not even to the
  router. When the server has not answered for 90 seconds over Wi-Fi, the box
  joins its network again, at most every 5 minutes. Over a cable nothing
  changes.

### Printing: photographs print in their own colours

- **Photos shot in a wide colour space print as they were shot.** A Display P3
  photo from a recent phone or an Adobe RGB photo from a camera used to be
  read as sRGB and came out dull and shifted; every print (owner photo, party
  sheet, strips) now converts it to sRGB from the profile it carries. sRGB
  photos and photos without a profile print exactly as before.

### Updates: install a new release from the administration page

- **Administration › Updates** checks whether a newer release exists and
  shows what it would change on this server: components, database
  migrations and the commits included. **Install** installs it with every
  gate of the guided deploy: the migration policy, a backup before
  migrations, smoke checks and rollback. A failed install restores the
  previous release whole (checkout and Compose files, image pins, containers)
  and checks that it is healthy again. The page follows the restart and
  shows the outcome. The server also checks on its own every few hours, and
  never installs by itself.
- **Every release is signed.** Each push to `main` publishes a release
  manifest naming every image by digest, signed by NubArca's own Release
  workflow (keyless, or with a NubArca key for a private repository). A
  server installs nothing whose signature or content does not check out. A
  new signing key is accepted only through a release the previous signer
  also signed, so keys can be rotated without touching any server.
- **One-time setup per server:** `deploy/updater/install-updater.sh`
  (see `docs/system-updates.md`). Lean CPU-only installations and
  installations without TV are supported (`NUBARCA_API_VARIANT`,
  `NUBARCA_TV_ENABLED`).
- **Print Boxes follow the server.** From Print Agent 0.9.0 a Linux Print
  Box installs the agent the server publishes when its owner or an
  administrator asks, one box or all at once. A request installs exactly the
  bundle published when it was made. The box installs between prints,
  checks the bundle against the server's hash, and goes back to the previous
  version if anything goes wrong after the swap. Update each box by hand once to
  0.9.0. Windows agents keep the manual update.

### Printers: a simulated DS-RX1HS for testing, as real as it gets

- **Any Print Box printer can be switched to simulation** from its page: it
  stays the same printer for NubArca — paper, cut strips, queue — but every
  sheet goes through the real CUPS queues and Gutenprint driver into a file
  instead of onto paper, with 100 prints always left. Jobs already queued keep
  going where they were meant to go, and if the simulated printer goes missing
  its prints wait or fail — they never go to paper. Only the owner switches it
  back.
- **The simulated sheets are on the printer's page**, to look at, download or
  clear (which clears exactly that printer's sheets on the box too). "Simulated" is shown wherever the
  printer can be chosen.
- **A simulated-only printer** can run where there is no printer at all, such
  as the server (`install-simulated-printer.sh`).
- **Print Agent 0.8.0.** Re-run `install-print-box.sh` to add the simulated
  queues.

### Printers: erase a revoked printer for good

- **A revoked printer can be erased with everything it left** — its prints,
  rendered sheets, loans and codes. The page says how many prints and parties
  are concerned and asks once; parties keep their budgets and numbering. The
  security log keeps its earlier entries and records the erase, in the same
  step: if that record cannot be written, nothing is erased.

### Printers: connect a Print Box in a few copied commands, on a page made for the phone

- **The printers page is a list of compact cards** — name, state, paper,
  prints left — and each opens its printer, section by section.
- **Add printer** asks a name and then shows how to connect the Print Box from
  its terminal, with every command filled in and a copy button: download,
  check its hash, install. The activation code is typed only when the
  installer asks for it, never into a command, and the page says when the box
  has connected. **Update instructions** do the same for a box already
  connected, keeping its station, credential, Wi-Fi and queues.
- **The Print Agent is handed out by NubArca itself:** an administrator turns
  its download on or off on the printers page.
- **Each printer says how its agent stands:** an older agent keeps working and
  is only told an update is available; one too old to be served is said to
  be, and a build that is not the published one is marked as unofficial.
- **Print Agent 0.7.0** reports the build it was made from.
### Printing: one place to turn the sheet, and a fresh start for each print

- **The sheet is turned where the photo is framed,** and only there: the
  preview shows the orientation chosen, and going back is how to change it.
- **Another format, or a print sent, starts the sheet's choices again** —
  Piena or Cornice, the line, the mark and the date for your own prints, the
  look for a party's. Going back to fix a photo or the order keeps them.

### Print Box: Wi-Fi from the cable, and a setup page without a port

- **On its setup network the Print Box's page is at `http://10.42.0.1/`,** no
  port to type; the connectivity checks phones and laptops make are sent to it.
- **Plugged into the cable, the page can set up the Wi-Fi** while the Wi-Fi is
  free. A wrong password changes nothing else: the cable stays up and no setup
  network opens. A Wi-Fi counts as joined only with a gateway, so it really can
  take over when the cable goes. A Wi-Fi already in use is never changed from
  the page, and the page says why when it cannot offer the form.
- **Print Agent 0.6.0.** Re-run `install-print-box.sh`: it adds `nftables` and
  gives the box instance alone the capability the port-80 redirect needs.

### Uploads: one engine for Files and albums, resumable and never doubled

- **Uploads keep going while you move around the app.** A tray in the bottom
  right shows every file, speed and time left; pause, resume, cancel and retry
  per file or for all. Losing the connection waits instead of failing.
- **A retry never stores a file twice,** and a big file (64 MB and more) goes
  up in pieces: after a dropped connection or a reload it continues where it
  stopped instead of starting over.
- **A name already taken is renamed** (`IMG_0001 (2).jpg`) instead of refused.
- **Drag files or whole folders anywhere on a folder page, or paste them.**
- **Albums have their own "Carica".** Photos and videos land in the album and
  in your folder `Album/<album name>`; one you already have is added to the
  album without a second copy. Contributors can upload into shared albums too.

### Album links: let the people you invited print

- **A protected album link can now let its visitors print.** On a link that
  asks for an emailed code, the owner turns on *Allow printing*; a visitor who
  has verified their address then sees *Print* on the album and gets the same
  print studio and options as the owner — formats, orientation, framing,
  style, date — on the owner's printer. The job is the owner's, in the owner's
  queue.
- **A public link never prints.** The switch is not offered there, and the
  server refuses a print from a public link, from a visitor who has not
  verified, or once the owner turns the switch off, even if the page is
  bypassed.

### Party prints: a number you can read, the logo beside the name

- **The number on a party print is half again as large** — under a photo, under
  four photos and on the strips — so the collection desk reads it at a glance.
- **Under a photo or four photos, the party's name and the host's line are a
  touch larger, and so is the NubArca logo.** On the strips the words keep
  their size and the logo grows a little within its row.
- **On the photo, the NubArca symbol now stands just before the party's name,**
  on the same line, instead of alone in the top corner; the name and the host's
  line are a little smaller. The number keeps its size.

### Printing: the prints left, your own photos on paper, the whole photo

- **See how many prints are left on the printer.** A Linux Print Box with a
  DNP reports the count the printer itself gives (for example 187), in Print
  stations, on a printer lent to you, in the party's printer choice, in the
  print dialog and on the box's own page. It is the printer's estimate: when
  the printer gives no number NubArca says *Number not available* instead of
  guessing, and while the printer is offline it shows the last reading with
  its time. It is never a limit — a printer that says 0 still gets the job.
  Party guests never see it. It is shown apart from a loan's *Shared quota*
  and a party's budget, which are different numbers.
- **Print a photo straight from your library or one of your albums.** Select
  one photo and press *Print*: choose your printer or one lent to you, see the
  paper and the prints left, turn the sheet, place the photo, and optionally
  add its date in small type bottom-right — your corrected date, else the
  camera's, else today; never the upload date. The preview is the print. No
  party, no logo, no extra text. Pressing *Send* twice prints one sheet.
- **Zoom out to the whole photo, everywhere you frame one.** The party print
  (one photo, four photos, both strips), the party's section photos and the
  guest book now offer *Fit*, *Fill* and *Center* and a zoom that goes down to
  the whole photograph. Beside it the sheet shows its own paper (the party
  theme's colour; white on your own prints and on the party's pages; the
  design's frame in the guest book), never black bars. Every framing made
  before keeps exactly how it looked.
- **The guest book on the TV draws zoomed-out photos too** — both the browser
  `/tv` and the Fire TV, which needs the TV update (OTA) that ships with this
  release.
- **Print Agent 0.5.0** reads the count on the Linux Print Box; the installer
  adds `cups-ipp-utils`. Re-running the installer keeps the station, its
  credential, the Wi-Fi and the queues.

### The guest book, live: on the guests' phones and on the TV

- **The party's control room has a Guest book card.** One switch decides
  whether guests may open and read the book from the party; it never changes
  who may write, how many memories each guest may leave or how they are
  approved. While it is off, a guest reads only the memories they wrote.
- **Guests get "See the guest book"** in the party hub while the switch is on,
  and lose it when it is turned off — without reloading the page.
- **The guest book can go on the party's TV.** *Show the guest book on the TV*
  shows one memory at a time — the photo as its author framed it, the whole
  dedication with its line breaks, the signature, the design it was published
  with — for 12 seconds, 18 for a long dedication. New approved memories join;
  hidden ones leave; when nothing visible is left the TV goes back to the
  slideshow. *Back to the slideshow* ends it.
- **The game and the guest book never share the TV.** While the game is on
  screen the book cannot be shown, and the card says why; while the book is on
  screen the game cannot take the TV back, and the game's control room says
  why. Two people pressing both at once get one winner and the other an honest
  refusal with the current state.
- **Party Crew** can use the same controls: the reading switch with
  *moderate contributions*, the TV with *manage screens*.
- **A Fire TV and a browser `/tv` show the same thing.** Both need the TV
  update (OTA) that ships with this release.

### The guest book becomes a book of photographs

- **A memory in the guest book is a photograph with words.** A guest taps
  *Leave a memory*, picks one of the party album's photos (never a video),
  and sees the memory straight away. They can choose one of four designs —
  NubArca, Polaroid, Editorial, Celebration — move and zoom the photo if they
  want, write a dedication and sign it. The dedication can have paragraphs.
  The signature is now required.
- **The photo stays with the memory.** If the host later removes the photo
  from the album, or deletes it, the memory still shows it. The memory keeps
  its own hold on the same stored photo; nothing is copied.
- **A photo removed while somebody is writing** sends them back to choose
  another, with their words and design kept. A network failure keeps the
  whole draft and offers to try again.
- **Hosts and Party Crew see each memory as guests will**, photo and design
  included, before approving it.
- **Upgrading deletes the old text-only dedications** and resets every
  guest's guest book allowance. The migration is not automatic: it needs the
  manual, backed-up path (see `deploy/migration-policy.json`).
- The party layout check no longer leaves a browser profile in `/tmp` for
  every measurement.

### Lending a printer, and paper that cannot be wrong

- **A printer can be lent to another NubArca account**, by email, from the
  *Sharing* section under it on the Print stations page. The person sees only
  that printer, under *Printers shared with you*. They can change its paper,
  print a test page and choose it for their parties, where it shows as
  "shared by …". Colours, pause and sharing stay with the owner. Several people
  can borrow the same printer.
- **Each loan can have a sheet ceiling**, one number from 1 to 5000. It counts
  every sheet accepted for that loan, test pages included. When it is used up,
  that person's parties stop accepting prints and say why. Lending the printer
  again starts a new count.
- **Ending a loan** stops new prints at once. What is already queued still
  prints. Revoking a station ends the loans of its printers too.
- **A guest keeps following a print already sent**, even after the party's
  printing closes or the loan runs out. A print's progress can be read only
  through the party that sent it.
- **A print that is never sent costs nothing.** If a photo cannot be read, the
  sheet cannot be composed, the same print was already sent, or the guest
  leaves while it is being prepared, the guest's own allowance, the party's
  budget and the lent printer's sheet all go back. Before, the guest's
  allowance stayed spent in those cases.
- **A sheet made for another paper waits for it.** If the roll is changed while
  sheets are queued, the printer skips the ones for the old paper. They print
  as soon as that paper is back in. The Print stations page shows them as
  waiting for that paper, and the guest's phone says the staff need to change
  it.
- **The Print stations page shows the queue**: what is waiting, who sent it,
  and a button to cancel anything not yet at the printer. It also shows who last
  changed the paper and when, and **sheets per person** under each printer, for
  its whole history.
- In the party's print settings, a printer that is no longer available (a loan
  that ended, a station removed) is now reported, instead of the list simply
  showing nothing chosen. A party with only *four photos on a sheet* turned on
  is now shown as ready, not as having no format.

### Three papers, four photos on a sheet, and the twin strip

- **The printer's paper is chosen on the Print stations page:** 10×15, 13×18
  or 20×15, whichever roll is in the printer. Guests are offered only what that
  paper can make, so nobody has to know which combination is valid. If the
  Print Agent cannot print the loaded paper yet, the page says so.
- **Four photos on one sheet**, two by two, on any of the three papers. The
  first goes top left, the second top right, then the two below. Each photo is
  framed on its own. It is lying on 20×15 and standing on the other two. It has
  its own switch and budget in the party's print settings, beside the single
  photo and the strips.
- **The twin strip is two strips of four photos**, cut apart by the printer.
  It exists only on 10×15 and only on a printer that cuts. The guest now sees
  the eight photos as the two strips they will be, and no sheet carries marks
  to cut along.
- **Print Agent 0.4.0 learns 13×18 and 20×15.** It prints them on the same queue
  with the right page size, and 10×15 goes out exactly as before. Until an
  installation's agent is updated, it keeps printing 10×15 as it always has.
- If the paper is changed while a guest is composing, nothing is printed or
  spent. The guest is shown what the new paper can make.

### Framing on a phone, and a clearer signature on the prints

- **Framing a photo works on a phone.** The frame now fits the visible
  screen. It scrolls into view when you open a photo, so its bottom edge can
  be seen and worked on. The zoom slider below it is easier to hit with a
  thumb.
- **In *On the photo*, the logo is in the brand's colours.** *Light* is the
  mark in Cloud White, cyan and blue; *Dark* is the mark in navy and blue.
  Before, both were a single flat colour. The logo and the party's name are
  also a little smaller, so the photo stands out more.
- **On strips, the NubArca logo prints sharp.** It is larger and scaled more
  carefully, so the ark in the symbol can be seen instead of a smudge. The
  guest's number is a size larger too.

### *On the photo* keeps the photograph

- **The photograph is printed as it is.** *On the photo* no longer lays the
  invitation's shading over the whole picture, and the foot of the print is no
  longer covered in navy or white. The only shading is a faint shadow behind
  the words, at most about a fifth as dark. It starts just above them and is
  only as tall as they are. The letters also get a soft halo.
- **The text and the logo are now separate choices.** The party's name, the
  host's line and the guest's number can be white, black or red. The NubArca
  symbol can be light or dark.
- **The guest's number always keeps its own space.** It is a touch larger than
  the host's line. A long line shrinks, then shortens, and never runs under
  the number.
- **What the preview shows is what prints.** It cuts a long party name exactly
  as the print does. The bottom line keeps room for the widest possible number
  (the real one is only known once the print is sent).
- The choices under the preview are now buttons with a colour swatch, sized for
  a thumb. The other looks and the strips have not changed.

### Guests move through the album, and Continue stays in reach

- **Swipe, tap ‹ › or use the arrow keys** to go from one photo (or video) of the
  party album to the next, without closing the viewer — the same controls as the
  app's own viewer.
- **Choosing photos to print, Continue is always on screen**, pinned at the
  bottom like the invitation's reply button, instead of waiting at the end of a
  long album.

### The party's name on the photo, and two different strips

- **A new look for single photos: *On the photo*.** The photograph fills the
  whole sheet, and the party's name and the NubArca symbol are printed on it.
  The framed looks stay exactly as they were.
- **A strip sheet is now two different strips.** Guests choose eight photos —
  four for each strip — instead of four printed twice, so the two keepsakes on
  one sheet are not copies.

### Adjust a printer's colours from NubArca

- **Prints too dark or too light? Fix it from the Print stations page.** Each
  printer has *Adjust colours* — midtones, brightness, contrast, saturation —
  and every sheet NubArca renders for it, guest photos and strips included,
  follows. No driver settings, no commands on the print box; it works for the
  Windows station and the Linux Print Box alike.
- **The test page is now a real test page**: a grey scale from black to white
  and colour and skin patches, printed with the printer's adjustment, so each
  change can be judged on paper.
- The guests' preview does not change: this corrects the printer, not the
  picture.

### A small Linux box can be the print station

- **A headless NubArca Print Box.** A Linux computer with no screen or
  keyboard, a USB cable to the DNP DS-RX1/RX1HS and one Wi-Fi adapter prints
  NubArca's photos and strips through CUPS and Gutenprint: photos on one queue,
  strips on a second queue of the same printer set up with the 2-inch cut.
- **It finds a network by itself, or asks a phone for one.** At power-on it
  uses Ethernet or a known Wi-Fi; with neither for 30 seconds it opens its own
  setup network, `NubArca-Print-XXXX`. Join it from a phone, open the setup
  page, pick the venue's Wi-Fi and type its password: the box joins it and the
  setup network disappears. A wrong password brings the setup network back
  instead of leaving the box unreachable, and at the next boot the saved network
  is used by itself.
- **The setup page shows only what you need** — network, printer, CUPS, whether
  NubArca is reachable, the networks in range, one form — and never a password.
- **One command sets it up**, on Ubuntu Server 24.04 LTS or later (or Debian 12
  or later): it finds the DNP on USB and creates its photo and strip queues
  itself, hands the network to NetworkManager, and asks only for the setup
  Wi-Fi password and the enrollment token. The agent does not run as root: it
  may manage Wi-Fi through NetworkManager and nothing else.
- Print Agent `0.3.1`. The Windows service and the simulator are unchanged; the
  bundles are larger because they now carry the web runtime the Print Box page
  uses.

### The browser no longer translates NubArca over itself

- **NubArca already speaks your language, so Chrome is told not to.** The whole
  application is marked as not to be translated, which stops Google Translate
  and similar browser features from rewriting the page under React — the cause
  of broken party and guest pages when a guest accepted the offer.
- **The page states its real language from the first byte.** `<html lang>` is
  set before the application loads, from the same choices NubArca makes itself
  (`?lang=`, your saved language, your browser's languages, then Italian),
  instead of claiming English until the app starts. The language picker works
  exactly as before.

### Photo-booth strips, cut by the printer

- **A DNP DS-RX1HS hands out two real 2×6 strips.** Give the Print Agent a
  second Windows queue on the same printer with the driver's *2inch cut*
  enabled (`StripPrinterName`), and a guest's four-photo strip comes out as two
  separate strips — one to keep, one to give away — while single photos stay
  uncut on the ordinary queue.
- **No marks under the blade.** A sheet the printer cuts carries no cut ticks,
  and the guest's preview shows it without them too. A printer that cannot cut
  prints strips exactly as before: one sheet, ticks at the ends of the gutter.
- **You can see it before spending paper.** *Print stations* now says, for each
  printer, whether strips are cut by the printer or by hand.
- Print Agent `0.2.4`. Only the configured printer can report the cut, and a
  cut job that reaches any other printer fails instead of printing one uncut
  sheet.
- Print Agent `0.2.5`: the Windows installer runs on the PowerShell Windows
  ships (5.1). It asked for an encoding only PowerShell 7 knows, and stopped
  before enrolling the station.
- Print Agent `0.2.6`: on that same PowerShell the installer now also starts
  the service it created, instead of failing on its last line with the station
  already enrolled. And a print fills the sheet on a printer whose driver
  defines 4×6 lying down, as the DS-RX1 does: a portrait photo no longer comes
  out shrunk onto a sideways page, and a strip is cut between its two strips.

### The guest console's numbers are its filters, and a nicer RSVP

- **Tap a number to see who it counts.** In *Invitati* the numbers — in lista,
  confermati, da rispondere, non presenti, da invitare; and during the party
  attesi, arrivati, mancano, altri arrivi — are the filters themselves. The one
  pressed is what the list shows; tap it again for everybody. *Da invitare* now
  has its number too. The *Live* section's numbers open the same lists.
- **Answering an invitation looks like part of the invitation.** "Ci sarò" and
  "Non ci sarò" are two wide buttons per person, the questions are tidy choices,
  and the send button is the same blue as the one that opened it. Once sent, the
  reply is a short receipt — a tag per person, the answers, and *Modifica* —
  instead of a card as tall as the form.

### Any browser can be a NubArca TV

- **A mini-PC under the television is a NubArca TV.** Open `/tv` in Chrome,
  Chromium or Edge, pair it from your phone as you would a Fire TV, and it
  appears in *TV Devices* like any other television: point it at a party or
  back at the general experience, and it follows by itself — no second
  pairing, no refresh, nobody at the keyboard.
- **The whole party, not a preview.** Photographs on the party's own timing,
  real videos, guest uploads as they arrive, the greetings band and the
  promoted greetings, the challenge that holds the wall, a guest's "show these
  photos on TV", and the game taking the screen and handing it back.
- **It stays paired until you remove it or its TV session expires.** A reload,
  a browser restart, a network that drops, a server that restarts, a machine
  that slept: none of them unpairs it, and the screen comes back to the party
  it was showing. What ends the pairing is removing it from *TV Devices*, or
  its TV session reaching its expiry — exactly as for a Fire TV.
- **Built for a screen nobody is standing next to.** The screen is kept awake
  where the browser allows it, the cursor hides itself, fullscreen is one click
  (or a kiosk), and a video the browser will not play with sound plays muted
  rather than freezing.

### Somebody can help you run the party without a NubArca account

- **"Chi ti aiuta", in Impostazioni.** Add a person by name and email, say what
  they look after — *Co-organizzatore* or *Regista* — and NubArca gives you one
  link to send them however you already talk to them. They never get a NubArca
  account, never see your library, your albums or your other parties, and their
  access ends the moment you take it away.
- **A link is not enough to get in, on purpose.** Opening the link asks for a
  six-digit code, and the code goes to the address *you* chose. A link forwarded
  in a chat, screenshotted, or sitting in somebody's browser history opens
  nothing on its own — and the code is useless in any browser but the one that
  asked for it, so reading it over a shoulder gets nobody in either. You are
  never woken up to approve a device.
- **Two devices each, said out loud.** Their phone and their tablet, and the
  panel shows *1/2* or *2/2* so you know why a third will not connect. A third
  device is not turned away with an error: it is shown the two that are
  connected, and dropping one finishes the job without asking for the code
  again. You can disconnect one of somebody's devices without taking their
  access away — losing a phone and leaving the party are different things.
- **They get the party, not the product.** The same workspace you use, with only
  the sections their job needs: a *Regista* runs the photographs, the activities
  and the screens and never sees your guest list at all — not a hidden page, no
  request for a single name is ever made. A *Co-organizzatore* runs the guest
  list and the invitations too. Nobody but you can rename the album the party
  draws on, duplicate the party, close it down, or add another helper.
- **Changing your mind is immediate.** Change somebody's role, change their
  email, or remove them, and it takes effect on their very next tap — no
  waiting, nobody signing out, no new link. Changing their email disconnects
  every device they had, because those devices were checked against an address
  that is no longer theirs. And the record of what happened at your party says
  who did it: your co-organizer's name on their decisions, not yours.

### "Ospiti" becomes a console, and invitations go out on WhatsApp

- **A guest console instead of a long list.** "Ospiti" now opens on the few
  numbers that matter, one search and the filters of the moment — *Da rispondere,
  Confermati, Declinati, Da invitare* before the party, *Da arrivare, Arrivati,
  Inattesi* during it. Each invitation is a card: who is in it, how they
  answered, where their invitation stands, and three things to do with it: the
  action we suggest next, *Dettagli*, and a menu for everything else. *Dettagli*
  is always there on the card — never hidden behind the ⋮ — and opens everything
  about that group, beside the list on a big screen and as a full screen on a
  phone. Back returns to exactly the search, filter and place you left. When the
  suggestion is an email it says which email it is: *Invia invito* the first
  time, *Invia di nuovo via email* once that invitation has already gone out.
- **It stays quick with a thousand invitations.** The search, the filters and the
  order are the server's; the page reads the list as you scroll rather than all
  at once, and keeps only the cards you can actually see, so opening "Ospiti"
  and scrolling it cost the same for ten groups and for a thousand. Searching
  finds people by name, invitation name, email or phone — "nicolo" finds Nicolò,
  and "333 444" finds +39 333 444 5555.
- **What you search for stays between you and your party.** Searching a guest
  list means typing somebody's name, address or number, so NubArca keeps it out
  of the web address entirely: nothing to read over your shoulder, nothing left
  in the history of a shared computer, nothing carried into a link you paste.
  The trade is deliberate and small — your search survives opening and closing a
  group, and is forgotten when you reload the page.
- **Invitations on WhatsApp, and by copied link.** The same personal invitation
  can now go out three ways: email as before, WhatsApp, or a link you copy and
  send however you like. With the group's number written internationally
  (+39 333 123 4567) WhatsApp opens that chat directly with the message ready;
  otherwise WhatsApp asks you whom to send it to. The first invitation you share
  publishes the party, exactly as the first email did, and replacing a group's
  link stops every copy of it — however it was sent.
- **NubArca hands you the link; you send it.** A share is recorded as *WhatsApp
  condiviso* or *Link copiato* — never as "sent", "delivered" or "read", because
  that is not something NubArca can know. Emails keep saying what they really
  are: inviata, non partita, or esito non confermato. Each card says the latest
  of those in one line.
- **At the door.** While the party is on, the same cards become the check-in:
  find a person in a couple of letters and record their arrival in one tap, or
  register somebody who is not on the list — they appear at the top of the list
  straight away. Nothing changes about what an arrival means: it never alters
  anybody's reply, and scanning the QR still never counts as arriving.
- **Built for a phone.** One column, targets big enough for a thumb, menus and
  forms that slide up from the bottom edge, nothing that needs hovering, and no
  sideways scrolling — at 320 px as at full width.
- **For operators.** This release's database migration is additive and classified
  as safe to apply through the guided update: it adds the invitation ledger's
  channel (existing rows are emails), widens its statuses to include *shared*,
  and adds the search index the console reads by.

### Who arrived: attendance for open and invited parties

- **"Ospiti", not "Invitati".** The tab is now called "Ospiti", because a party
  can be open and invite nobody. It holds the guest list and replies when there
  are any, and — once the party is on — who has arrived. There is no party type
  to choose: a party with no invitation is an open party, one with a guest list
  is an invited party, and recording somebody who was not on the list simply
  makes it a mixed one.
- **An open party works exactly as before.** Its QR, page, photos, game,
  printing and television need no guest list at all. Before it starts, the tab
  says the party is open to anyone with the QR, and offers the guest list as an
  option rather than asking for one. While it is on, the host can record people
  by hand under "Presenze registrate" — and the page says plainly that this is
  who was recorded, not a count of everyone there.
- **At an invited party: Attesi, Arrivati, Mancano, Altri arrivi.** Each person
  shows what they answered and whether they arrived — "Aveva declinato · Arrivo
  alle 20:14" is a perfectly good row. One search covers names, invitation names
  and other arrivals, with the filters Tutti, Da arrivare, Arrivati and Inattesi.
  A +1 is checked in on their own. "Aggiungi persona" records somebody who was
  not on the list; a double tap still records them once.
- **"Sono qui" on the personal invitation.** While the party is on, each group
  can mark its own people as arrived from its invitation link, and take back its
  own mark. It sees only its own people; an arrival recorded at the door is left
  to the host. The host's "Segna l'arrivo" and "Annulla check-in" remain for
  everybody else, and after the party the host can still correct the list.
- **"Entra nel Party".** From the invitation, a live party's own page is one tap
  away — the same page, powers and limits as scanning the QR in the room. It
  appears only when that page is actually open.
- **Arriving is its own fact.** It never changes anybody's reply, scanning the
  QR never counts as arriving, and arriving does not tie a name to a phone.
  Arrivals appear on no public page, television, game, print, preview or other
  guest's invitation. Duplicating a party copies none of them; deleting a party
  deletes them.
- **For operators.** This release's database migration also needs the manual
  review path rather than the guided update: after it, rolling back to the
  previous server version is not guaranteed to be able to delete parties or
  guests.

### Guest list, personal invitations and RSVP

- **An "Invitati" tab in every party.** Between "Prima" and "Live", the host
  keeps the guest list: a person, a couple or a family per invitation, each with
  the address the invitation goes to, an optional phone number for the host's own
  records, and how many companions (+1) they may bring. At the top: Invitati,
  Risposte mancanti, Confermati and Persone attese. The list can be searched by
  name, email or phone.
- **A personal invitation by email.** "Invia invito" sends the group its own
  link, from the installation's usual mail server. It opens the party's own
  invitation — cover, date, "Dove", "Dress code", "Menù" — with the group's reply
  in it. No NubArca account is needed. The first invitation sent publishes the
  party; sending never starts it.
- **Replies person by person.** Each person answers "Ci sarò" or "Non ci sarò",
  with allergies or dietary notes; a family may answer in parts and change its
  mind until the party starts. The group adds its companions by name, within the
  host's limit. The host may ask up to 20 questions — short text, single choice,
  or yes/no — and a required one is required only of those coming. A question
  that has been answered can be deactivated but not reworded.
- **Resend and reminders.** "Invia di nuovo" resends the same link; "Invia
  promemoria" appears only for a group that received its invitation and still has
  somebody who has not replied. A double click never sends two emails, a failed
  delivery says so and changes no reply, and an attempt whose outcome was never
  confirmed is shown as exactly that.
- **The link is personal, and stays so.** It opens that group's invitation and
  nothing else: no uploads, no game, no printing, no greetings, and nobody
  else's names. Changing the address, or "Genera un nuovo link", makes the old
  link stop working at once. Once the party is on, the invitation shows the reply
  and takes no new one; once guest access has closed and only the photos remain,
  the party's QR still opens them and the invitation link opens nothing.
- **For operators.** Personal invitations are signed with
  `Party__InvitationTokenSecret`, or with `Party__TokenSecret` when that is set;
  with neither, the server does not start. Setting only the new one leaves
  existing party QR codes unchanged. This release's database migration needs
  the manual review path rather than the guided update: after it, rolling back
  to the previous server version is not guaranteed to be able to delete
  parties.
- **The party's QR is unchanged.** Guests who scan it at the party are the same
  anonymous browsers as before; answering an invitation does not sign anybody in
  or link the two. Duplicating a party copies its questions and none of its
  guests; deleting a party deletes its guest list.

### A party's link shows its own card; clearer section titles; words on a photo

- **Sharing a party's link shows the party.** In WhatsApp, Telegram and other
  chats, a party's link is drawn with the party's own name, a line such as
  "Sei invitato · 10 febbraio 2027", and the photo its page opens on — instead
  of the NubArca card. A link that no longer opens a party shows the plain
  NubArca card. Chats keep a preview they have already drawn, so a cover
  changed afterwards may take a while to appear there.
- **Section titles stand out.** "Dove", "Dress code", "Menù" and the info's own
  title are larger, bold and always centred, above the section's photo, so it
  is clear where a new section begins.
- **A section's words can sit on its photo.** With a photo shown in the page,
  "Testo della sezione" offers "Sotto la foto" or "Sopra la foto": the words
  then run across the lower part of the picture, on a dark shade, like the
  cover — and the photo keeps its frame. The menu keeps its card.

### Section photos keep their shape, or sit where you put them

- **A photo in a section is shown whole.** Every section photo — invitation,
  location, dress code, menu, info, thank-you — used to be cut into a
  landscape band, so a portrait photo lost its top and bottom. It now appears
  whole, at its own proportions.
- **Or choose its format, as in the photo print.** Under the photo, "Formato
  della foto" offers Intera, Verticale or Orizzontale. With a fixed format you
  drag the photo (or use the arrow keys) and zoom to choose what shows — the
  same frame the photo print uses.
- The invitation and party covers, and photos shown full screen, are
  unchanged.

### Two covers: one for the invitation, one for the party

- **The invitation has its own cover.** In the Invito tab, "Copertina
  dell'invito" chooses the photo at the top of the invitation — the full-width
  picture with "Sei invitato", the party's name and its date on it. It can come
  from the album or be uploaded, and choosing it adds nothing to the album.
  Without one, the album's chosen cover is used, as before.
- **The party can open on a different one.** In the Live tab, "Copertina della
  festa" chooses the photo at the top of the page while the party is on, and in
  the memories. Without one, the invitation's cover carries on, then the
  album's.
- **The invitation's own photo stays with its words.** The photo added to the
  Invito section no longer becomes the cover: it sits in its section above the
  text, and can be shown full screen, exactly like every other section.
- **A copied party keeps both covers.**
- **For parties that already exist:** where the Invito section's photo used to
  be the cover, it now appears in the section. Choose it as "Copertina
  dell'invito" to put it back at the top.

### A copied party works at once, and you choose how its words sit

- **A duplicated party is ready to share straight away.** Its new guest link
  used to answer "album not found" until the copy was published — which looked
  like a link into the party you had just copied, especially right after
  deleting it. The copy is now published with its own new link and QR, exactly
  like a party you switch on yourself; nobody has that link until you share it.
- **Info saves with just a title or just a text.** It used to need both, and
  said only that it could not save. The fields that really are required — the
  venue's name and address, the dress code's title — are now marked with \*,
  and a refused save tells you to fill them in.
- **Every block of text can be left-aligned or centred.** Each part of the
  invitation — invitation, location, dress code, menu, info, thank-you — has an
  "Allineamento del testo" choice. Until you pick one, everything looks exactly
  as it did.
- **The invitation opens on its photo the way the party does.** The
  invitation's photo (or the album cover) now fills the top of the page and
  fades into it, with "Sei invitato", the party's name and its date on the
  picture — and your invitation text right below.

### A picture can be the page, not just on it

- **Every part of the invitation can now choose how its photo is shown.** Keep
  it in the page as before — photo on top, your words underneath — or show it
  full screen. Pick "A schermo intero" and the Party shows a line like
  "Menu ›"; tapping it opens the picture whole.
- **That means a menu you designed elsewhere finally reads properly.** A tall
  1080x1920 graphic is shown entire instead of being cropped into a strip, and
  guests can pinch to zoom in and read it.
- **Back closes the picture and keeps you in the party** — the phone's own Back
  gesture included. You land exactly where you were.
- **Your text is never lost.** Switching to full screen hides it from guests;
  switching back restores it exactly as you wrote it.
- **The invitation's own photo still leads the page when it is shown in-page.**
  Chosen as full screen instead, it is no longer cropped as the header: the
  album's cover leads, and "Invito ›" opens the picture. The thank-you works the
  same way.
- Guests still only ever see a preview — no download, no original, no location
  data — and a picture you move to the Trash simply stops being offered, with no
  broken image and no dead link.

### The party takes over the television by itself

- **Assign a television to a party and it switches within seconds** — no remote,
  no menu. A television that was already assigned starts straight in its party
  when it is switched on, and one that powers up before its Wi-Fi keeps its
  pairing and simply waits for the network.
- **The photos when there is no game, the game when there is.** The screen shows
  the party's own slideshow — photos, videos, guests' uploads and greetings —
  and hands over to the game's lobby, with its join code, as soon as the host
  has a game ready and the party is live. When the game ends, the closing card
  stays up for a moment and the slideshow comes back on its own; start the game
  again and the lobby returns.
- **A much bigger join code.** The lobby now starts at the top of the screen with
  its words at the same size as before, and the code fills all the space that
  is left — about three times larger on a Fire TV — with its white margin intact
  and nothing reaching the edges of the screen.
- **A party screen is a party screen.** An assignment takes over whatever the
  television was showing, including somebody's Personal Area, which is locked on
  the way out. A party that has been switched off says so; it never falls back
  to the menu or to another party.
- **Long evenings look after themselves.** The screen's permission renews itself
  before it runs out, a stage that freezes, crashes or never starts is replaced
  automatically, the join code and activity photos are fetched again after a
  network hiccup, and several televisions can show the same party
  independently.
- **"Last seen" in your device list stays current** for televisions showing a
  party.
- The takeover is JavaScript on NubArca TV's current native runtime
  (`nubarca-tv-native-12`): it needs the server and web update first, and no
  new APK.

### The party's game, on the television in the room

- **Point a paired television at a party and it shows the game.** No second QR
  code, no PIN, no walk to the television: the host assigns the screen from the
  web, and the show appears on it. Changing which party a screen shows — or
  ending the evening — reaches it within a few seconds.
- **It is the same show a browser or a projector puts up.** One stage, one set
  of scenes, one activity card, so a preview really does predict what the room
  sees and two screens in the same room cannot tell two different stories.
- **The screen is a screen, not a guest.** It never joins the party, so it never
  counts as somebody who answered, and it cannot browse the album, upload,
  print or search for faces. It shows the lobby's QR code as a picture, so the
  room can scan it and the television cannot use it.
- **Un-pairing a television, or pointing it somewhere else, takes effect at
  once** rather than when a credential would have expired.
- **A party on screen keeps the television awake**, exactly as a slideshow does,
  and a renderer that stops responding is restarted rather than left frozen on
  its last frame.
- NubArca TV **1.0.11** (`versionCode` 13, runtime `nubarca-tv-native-12`).
  Hosting the stage is a native change, so it arrives as an APK rather than an
  over-the-air update.

### Curating a large album stays fast

- **An album's Content panel opens straight away, whatever the album's size.**
  It reads the album a page at a time as you scroll, and only the rows on screen
  exist. A thousand-item album no longer builds a thousand rows, thousands of
  buttons and a thousand gallery-size thumbnails before you can start.
  Positions still read "37 of 520".
- **Each item has one ⋯ button.** Move up, down, to the start or to the end,
  make it the cover, or remove it from the album — all behind it, and all still
  usable from the keyboard, by touch and with a screen reader.
- **Moving an item sends just that item.** "To the end" works even when you
  have not scrolled to the end, and the list does not reload after your own
  move. If somebody else changed the album in the meantime, you are told and
  shown the current order; nothing is retried behind your back.
- **Row thumbnails are small icons** made for this list, instead of the
  gallery's thumbnails.
- **The gallery behind the panel is set aside while you curate**, for owners and
  Editors alike, and comes back showing the new order when you close it.

### A photograph on the menu

- **Every part of the invitation can carry a picture.** The invitation, where it
  is, the dress code, the menu, a note and the thank-you can each show one. The
  menu becomes a card — the dish on top, the courses below.
- **The picture does not have to be in the party's album.** Pick one of the
  album's photos, or upload a new one: a menu graphic, a map, a poster. An
  uploaded picture goes into your library like any other file and is never added
  to the album, so it never turns up in the slideshow or in the guests' gallery.
- **The invitation can have its own cover.** When it has one it leads the
  invitation; otherwise the album's chosen cover does, as before.
- **Games can use any of your pictures**, not only the album's, and the
  television shows them too.
- Guests see a picture only on the part of the page it belongs to, and only as a
  preview — no download, no original, no location data. Knowing the address of
  any other file gets them nowhere. A picture you move to the Trash simply
  disappears from the page, and so does one you move out of your media library —
  a file that is out of the library is out of the party too. Deleting a picture
  for good leaves the menu or the game in place, without the picture; and
  tearing a party down never deletes them — they are yours.

### One QR code, from the invitation to the memories

- **The same QR is the invitation, the party, and the photographs afterwards.**
  Guests scan it once. Before the evening it reads as an invitation — the name,
  the date, where it is, what to wear, what there is to eat. When the host starts
  the party it becomes the party. When they end it, it becomes the memories.
  Nobody has to be sent a second link.
- **A party can say things.** Six things, each with its own small form:
  invitation, where, dress code, menu, a note, and a thank-you. The host chooses
  which of them guests see before the party, during it, and afterwards. It is
  deliberately not a page builder — a party has a handful of things to say, and
  saying them well beats being able to say anything.
- **The photographs can outlive the party.** "Guest access ends" closes the
  party; "the photos stay available until" is a separate date that can run
  longer. When it does, the QR keeps working and shows a thank-you and the
  album — and when the photos have gone, it says so rather than offering a
  button that leads nowhere.
- **The party starting under a guest doesn't yank the page away.** Somebody
  reading the invitation gets "the party has started" and a way in, when they're
  ready.
- Before the party there is no gallery, no upload, no game and no printing — and
  not merely hidden: those addresses are closed until the party is running.
- **A finished party can be tidied away without losing the album.** The
  photographs guests were allowed to see stay exactly where they are; the ones
  the host never let through go to the Trash, where they can still be recovered.
  Afterwards the album is an ordinary album.

### Parties have a place of their own

- **Party is a destination now.** There is a Parties entry in the sidebar, a
  list of every party you are hosting, and a workspace for each one — Overview,
  Live and Photos. Setting up a party no longer means opening an album, finding
  Settings, and scrolling past everything else in it.
- **A party is made before its photographs.** Give it a name and, if you know
  it, a date. That is the whole form: no album, no television, no game, no
  printing, no quotas. Everything else is a decision you take later, in the
  party's own workspace.
- **The album is something you link, and it can be swapped** — right up until
  the party publishes its first QR code. After that it is fixed, and the
  workspace says so plainly: the guests, greetings and prints of that evening
  belong to the album they were made in.
- **Naming a party is naming the party.** Renaming it no longer renames the
  album, and renaming the album no longer renames it.
- The evening's own controls — guest contributions, the moderation queues, the
  slideshow, the game and its activities, printing — are the same ones as
  before, moved to where the party lives. Album Settings keeps a short line
  saying which party an album belongs to, and a way in.

### The Party is the party

- **A party is now a thing of its own**, rather than an album with a switch on
  it. It has a name, a lifecycle — being prepared, announced, running, over —
  and it keeps its identity across every QR code it hands out: revoking a link
  and printing a new one is still the same evening, not a new one.
- **A party can draw on more than one album.** Only its main album is used
  today, but the shape is there, which is what makes "the photographer's album
  as well" a decision rather than a rebuild.
- **A party no longer needs a television.** Turning party mode on used to switch
  the album onto the host's TV, and turning the TV off used to silently revoke
  every QR code the guests were holding. The two are now separate decisions:
  Show-on-TV means what it says for the ordinary TV experience, and a party runs
  with or without a screen in the room.
- **Party is a permission, and so are its four capabilities** — guest
  contributions, games, printing and "find your face". They can be given to a
  role and taken away, and taking one away reaches guests who are already at the
  party on their next tap, with no new QR and nobody signing in again. A
  capability somebody may not use is simply not there: no greyed-out tiles, on
  the host's settings or on the guests' phones.
- Existing parties are carried across the upgrade with their links, tokens,
  guests, photos, greetings, prints, games and searches untouched. **Party is
  briefly unavailable while the upgrade runs**; the rest of NubArca is not.

### Print orientation, and a guest who can see their own share

- **A photo can be printed portrait or landscape**, defaulting to the
  photograph's own orientation. Following the picture is a good default rather
  than a rule — a portrait subject in a landscape frame is a choice somebody may
  want, and the crop editor is what makes it work. The four-photo strip takes no
  such choice: two strips side by side on a portrait sheet *is* the product.
- **The studio shows a guest their OWN remaining prints.** Somebody allowed two
  on a party of forty was being told forty, and discovered their limit only by
  being refused. The smaller of the two ceilings is now what they see, and when
  it is their own share that is spent the page says so rather than claiming the
  party has run out — which it can see through the moment somebody else collects
  a print.

### NubArca TV — one pairing, two uses

- **A television is paired once and can be pointed anywhere.** Alongside the
  ordinary NubArca TV experience, a paired TV can be assigned to one specific
  party. Moving it between the two — or between two parties, or back — costs no
  new PIN, no new QR code and no trip to the television: pairing answers who the
  device is and never changes, while what it shows is ordinary state the owner
  edits from the web.
- **The choice is offered where it is wanted, twice.** Right after a pairing is
  approved ("Come vuoi usare questa TV?"), and afterwards from TV management,
  which now shows and changes each television's use beside its status.
- **Every television paired before this keeps working exactly as it did.** The
  default is the general experience, so the upgrade changes nothing until an
  owner chooses otherwise.
- **A party a television was pointed at can end, and the television says so.**
  Revoking a party leaves the TV reporting "that party is no longer available"
  rather than quietly becoming a general television — and re-enabling party mode
  mints a new party rather than adopting the screen back into it.
- **A party is named by its ALBUM across the whole API.** The internal party link
  id is never accepted from a client and never leaves the server, and both the
  television and the album are re-matched against the calling owner, so a device
  from one account and a party from another can never meet.

### Party Game

- **A party now has a hosted game.** The owner conducts it from a control room,
  the room follows a television, and guests answer on their phones. The server
  owns every bit of it: `PartyGameSession` and `PartyGameRound` are the
  performance, `PartyChallenge` stays the content, and no client holds state the
  server cannot reproduce — so a refresh, a locked phone, a walk out of Wi-Fi
  range and a television somebody unplugged all recover the same way, by reading
  the snapshot again.
- **A read of the game never starts one.** A game that has not begun has no row
  at all; the lobby is synthesized at version 0. A television polling a party
  before the host arrives must not begin it for them.
- **Every command quotes the version on screen, and a refusal hands back the
  truth.** A stale command gets a `409` carrying the current state, so a second
  tab, a second device or an impatient thumb produces one advance plus a correct
  re-render — never a duplicate, and never a follow-up fetch somebody has to
  remember to make.
- **The control room offers exactly what is legal.** The transition matrix is a
  pure function on the server, and the owner snapshot carries its answer, so an
  illegal command is ABSENT rather than present-and-disabled — and adding a
  phase changes that screen without a line of TypeScript.
- **One answer per guest per round, held by the database.** A unique index on
  `(round, participant)` means two taps arriving together cannot both count, and
  changing your mind while voting is open replaces your answer rather than
  adding one. A vote names the round it answers, so a phone that fell behind
  cannot land last round's verdict on this round's activity.
- **Nobody learns the result early.** How many have answered is safe at any
  moment; the yes/no split reaches the host the instant voting closes, because
  the host decides when to reveal it, and the room only once it is revealed.
- **An activity is prepared, not administered.** The composer is three steps —
  what it is, how it is played, how it will look — with a photo picker showing
  the album's own pictures instead of a list of filenames, and a preview drawn
  by the same renderer the television uses. Its rules are columns: a duration,
  a voting mode and an optional question, never text smuggled into the
  instructions. Existing activities keep their title, body, kind and photograph
  and become ordinary voted ones.
- **An activity nobody votes on takes the shortcut it should.** With
  `votingMode: none` the host goes straight from running it to showing the
  result, and "open voting" is not offered at all.
- **One renderer draws an activity everywhere.** The composer preview, the
  television and the control room are the same component in three modes,
  emitting the same markup — so a preview predicts what the room will see, and
  720p and 1080p produce the same physical type on the same panel.
- **The television is a display.** Not one button, link or focusable element,
  at any point in the evening; it only reads. It says it is a screen, which is
  what lets the control room honestly report whether one is showing the game.
- **Deleting an activity asks in the product**, naming what is being lost, and
  unsaved work in the composer survives a stray Escape.
- **A finished game can be played again, on the same party link.** The control
  room's action at the end of an evening is "Ricomincia il gioco": the rounds
  and votes of the game that just ended are discarded and the whole deck becomes
  playable again, while the party URL, the QR code on the table, the guests and
  their photographs, greetings, prints and remaining allowances are all
  untouched. Nobody rescans anything, and the host never leaves the control
  room. The confirmation names both halves, because deleting a room's votes
  should never be one tap away.
- **A restart moves the version forward, never back.** Recreating the game from
  scratch would have reset the command token to zero and made every command
  written during the finished game quotable again — a second tab could then have
  moved a party it was no longer looking at. Version 27 becomes 28 across the
  restart and 27 stays spent, and two restarts racing on the same version elect
  one winner at the database *before* either deletes anything.

### One anonymous guest per party

- **A browser is one guest at a party, not one guest per link.** The cookie used
  to be scoped to the path of whichever capability minted it, so the same phone
  became a separate participant — with a separate allowance — for uploading,
  viewing, printing and playing. There is now one identity, derived per link
  from a browser secret so two parties can never share a counter, and the raw
  token is never stored: a stolen database cannot impersonate a guest.
- **Joining mints an identity. Voting never does.** Both voting systems now
  resolve an existing guest and refuse without one, because presenting a cookie
  is a claim and a claim the server never issued must not become a vote.
  Minting there meant a fresh cookie was a fresh voter, so the right to change a
  party's result was available to anyone who could set a header.
- **A guest carried across the upgrade keeps everything, once.** An old row is
  folded into the canonical guest — its votes, greetings, photographs and
  counters all move — and the retirement is the claim, so however many requests
  see the same old row, exactly one moves it. Nothing is duplicated and nothing
  is zeroed in the middle of somebody's evening.
- **A folded guest is one guest everywhere.** Their already-cast votes come with
  them, so a challenge they voted stays voted rather than becoming votable
  again, and the room count stops seeing them twice.
- **The host can bound greetings per guest**, claimed atomically like every
  other party quota, so two simultaneous messages cannot both take the last slot.
  A refusal says the guest has had their share rather than that the party is
  closed.
- **The print studio's "your share" now means your share of the party.** It was
  counting a print-scoped identity, so a guest who had been uploading and
  playing all evening met a different self at the printer. The number is the
  same rule; it is now about the right person.
- **Face search is deliberately NOT attached to this identity.** It is a
  privacy-sensitive domain, and uniformity is not a reason to link a face to
  everything else a guest did.

### Party print polish

- **Photographs are no longer sideways in the guest album.** Stripping metadata
  removed the EXIF orientation tag without first applying it, so a portrait
  photograph shot on a phone was served as the landscape pixels it is stored as.
  Stripping now turns the picture upright before dropping the tag that said to —
  removing metadata must never change what an image looks like.
- **A landscape 10x15 shows the party name again.** The footer was a fraction of
  the sheet height, and the height is what flips when the sheet follows the
  photograph: 11.7mm instead of 17.5mm, with the type shrinking inside it. It is
  now measured against the short edge, which is 10cm whichever way the picture
  faces.
- **The wordmark is the same lockup on light and dark paper**, and a quieter one.
  The light sheets were reaching for a different artwork entirely — 1516x1024
  against 960x269 — so it rendered a visibly different size. It now sits
  bottom-left, at half its former width.
- **The guest's queue number is printed on the sheet** as `#n`, bottom-right, so
  a stack of prints on the collection table can be matched to the people waiting
  for them without reading a name off anybody's photograph.
- **Prints can be limited per guest, not just per party.** Both ceilings apply
  and the guest's is claimed first, so somebody who has had their share never
  spends one of the party's remaining sheets on the way to being told no — and
  they are told it is their own allowance, not the party's.
- **Submitting a print says how long the wait is** — how many sheets are ahead of
  it on that printer, rather than only that it is "in the queue".


### Party printed keepsakes

- **Guests at a party can now print what they are in.** A print card appears on
  the guest hub, and the studio behind it composes either a 10×15 photograph or
  a strip of four different photographs — printed as **two identical strips on
  one sheet**, so a single 10×15 yields one to keep and one to give away. Three
  print styles are offered; only the party's name, the line the host configured
  and the approved wordmark ever reach the paper.
- **The two budgets are the host's, and they are separate.** Photo prints and
  strips have their own limits, their own counters and their own "prints left" —
  they are never added together, and a party out of one can still print the
  other. Reserving a print and issuing the guest's queue number happen in one
  atomic step, so two guests can neither overspend a budget nor be handed the
  same number.
- **A double tap cannot become a second sheet.** Every submission carries an
  idempotency key minted for that composition, so retrying a failed send returns
  the print already queued rather than starting another.
- **Printing has its own capability token.** It composes and prints; it cannot
  browse the album. Guests choose from the same metadata-stripped previews the
  album serves, through the same serving boundary, while the server composes at
  300dpi from its own copy — the browser never receives an original.
- **The card is shown only when a sheet would really come out.** Configured,
  enabled, on a live station whose printer does 10×15, with budget left: change
  any of those and the offer withdraws on the guest's next load.
- The owner panel gains a print section — station, printer, per-product switch
  and budget, and the line to print — validating the printer when it is chosen
  rather than leaving the first guest to discover it cannot do 10×15.


### Linux print-station simulator

- Print Agent `0.2.3` keeps one authenticated API client across heartbeat,
  claim, artifact download and result acknowledgement. A claimed job can no
  longer reach the execution coordinator through a second, unenrolled client.
- Print Agent `0.2.2` adds self-contained `linux-x64` packaging and isolated,
  multi-instance systemd fake stations. Every instance has its own Unix account,
  credential, journal and fake-output directory for safe protocol development.
- Linux enrollment and systemd startup explicitly load that instance's JSON
  configuration, so neither path can fall back to Windows storage defaults.
- The shared configuration directory remains root-owned and traversable while
  each instance file stays restricted to that instance's group, so installing a
  later simulator cannot break earlier simulators after restart.
- `cups` is a reserved future adapter contract; no physical Linux printing is
  claimed until a real-device acceptance path exists.

### Headless print stations

- **NubArca can now deliver a real server-rendered 10×15 test page to a remote
  Windows print station.** The owner dashboard creates, pauses, resumes and
  revokes stations, discovers their printer queues and shows server-derived
  status, queue depth, current job and bounded error state.
- **The print PC holds no owner login.** A short-lived one-shot token enrolls a
  dedicated station credential; only digests persist on the server and Windows
  protects the local credential with machine DPAPI. The credential can report
  printers, claim that station's work, download only the claimed artifact and
  report its result.
- **A lost acknowledgement cannot produce a second physical copy.** A local
  SQLite journal records the moment before driver submission. Definite failures
  are retryable by explicit owner policy; ambiguous crashes or driver outcomes
  become `delivery-unknown` and are never automatically resubmitted.
- **Packaging is independent and reproducible.** A manual main-only GitHub
  workflow tests and publishes self-contained x64/ARM64 Windows Service bundles
  with installer scripts and checksums. The fake printer path is automated; DNP
  DS620 through its Windows spooler driver remains an explicit physical test.

### Safer production updates with database changes

- **One reviewed command path now covers additive database migrations.** The
  production updater validates an explicit migration compatibility policy,
  checks backup capacity, creates and verifies a PostgreSQL dump, applies the
  schema with the immutable candidate API image and verifies migration history
  before changing any application pin.
- **Unsafe migration shapes still stop.** Rewriting migration history, omitting
  the compatibility declaration or introducing a schema that the previous
  application cannot use leaves production untouched and requires a separately
  reviewed manual plan.
- **Migration classification is now complete before release.** From the tracked
  policy boundary onward, CI requires every migration to be classified, even
  when automation is explicitly refused. The first production jump governed by
  this policy now includes the additive document-derivation, visual-retrieval
  and Party challenge migrations instead of discovering the two document
  entries only when the server checks the release.
- **Rollback has an argument, not a hope.** An old application image is restored
  after a failed smoke test only for migrations reviewed as compatible with it;
  the verified pre-migration backup and its checksum remain available throughout.

### Videos play the same way everywhere

- **Videos play on Android again.** The phone app used to decide for itself
  whether a video was playable by looking at the content type the server
  happened to label the stream with — and a stream labelled anything other than
  `video/...`, or not labelled at all, was written off as unavailable even
  though the server had already authorised it and was serving it. That check is
  gone. If the server says here is your video, it is your video.
- **One contract, three players.** The web viewer, the phone and the television
  now read the `/video` answer with the same rules, from the same file: the same
  test matrix runs in all three and fails in all three if any one of them starts
  to disagree. Before this, each had grown its own slightly different idea of
  what the same response meant, which is why a video could play on a television
  and refuse on a phone.
- **A slow conversion is no longer mistaken for a broken one.** When a video is
  still being prepared for adaptive playback, every client now waits the same
  way — quickly at first, then backing off, and never longer than the server
  asks for. The phone used to give up after ten tries and show an error for a
  video that was simply taking a while; it now waits for as long as the work
  actually takes, and stops the moment you leave the screen.
- **A momentary network hiccup no longer looks like a missing file.** A dropped
  connection or a busy server is retried quietly a few times before anything is
  said, instead of replacing your video with an error the next attempt would
  have cleared. A file that really is gone, a session that has expired and a
  server that is briefly unhappy stay three different things.

### Find a document by how its pages look

- **Your documents can now be found by their layout, not only by their words.**
  A table of quarterly costs, a form with fields to sign, a slide, a spreadsheet
  grid, a heading hierarchy: these are what a document IS, and they are exactly
  what a text search flattens away. NubArca now renders your documents' pages,
  looks at them locally with the same image model the photo library already
  uses, and uses what it sees to decide **which document to read**. What it then
  says still comes from that document's text, with the same evidence rules as
  before — so a page that merely looks right, and says nothing useful, produces
  no answer at all rather than a confident guess.
- **Nothing leaves, and no page is kept.** Rendering, looking and searching all
  happen on your own server. A page is drawn, looked at, and dropped — no copy
  of it is stored anywhere — and no image is ever sent to a language model. The
  model that writes the answer still receives only bounded text, exactly as it
  did before.
- **Word, Excel and PowerPoint are laid out in a sealed container.** Working out
  where things sit on a page of a `.docx` means running a real office suite over
  a file somebody uploaded, so NubArca does it somewhere that has no network
  connection, no database password and no idea whose document it is holding. It
  is handed bytes and told only what format they are; it can be asked nothing
  else. Without that container deployed, PDFs and notes still get visual search
  and Office documents keep working from their text.
- **A citation still points where the document says, not where the renderer
  broke the page.** A rendered page number for a Word file is an artefact of the
  layout engine — a different version puts the table somewhere else — so answers
  keep citing the section, sheet or slide the document itself declares. A real
  PDF page stays a real PDF page.
- **An incomplete reading is never published.** If page 13 of a twenty-page
  contract cannot be drawn, none of that contract's pages become search results.
  A document that reads as whole and is not is worse than one that is simply
  unavailable.
- **Off until you turn it on.** Enabling it re-draws and re-reads every document
  in every library, which is real time and real disk, so it is a decision an
  operator makes rather than one an upgrade makes for them.
  `documents visual-index`, `visual-status` and `visual-evaluate` do the work
  and report what it cost. Existing text search is completely unaffected by all
  of this, before or after.
- **Measured, and reported honestly.** On a mixed set of thirteen questions the
  visual pass takes Recall@5 from 0.833 to 0.917 and MRR from 0.778 to 0.917,
  recovering one question and regressing none. With the real image model in
  place it identifies the right document first for eleven of those thirteen
  questions.
- **A newer class of "late interaction" model was tried, and turned down.**
  `colSmol-500M` was run against the same questions on the same pages: it
  changed the results by nothing at all, while needing 97× the storage per page,
  four times as long to index, three gigabytes of memory and an extra
  eighth of a second per question. So it is not enabled. The measurement, the
  numbers and the tooling to repeat it with a different model all ship —
  turning a switch on without having looked would have been a guess wearing a
  version number.

### Party guest messages

- **Guests can now leave a short written greeting as well as photos and videos.**
  The public Party upload page presents two explicit contributions — *Foto o
  video* and *Messaggio* — and a message is at most 120 characters plus an
  optional 40-character name. Both limits are counted in **Unicode code
  points**, the one unit .NET and a browser measure identically, so the live
  counter under the box can never disagree with the validator that decides. The
  server normalizes before it measures: line endings and whitespace collapse to
  single spaces, and bidi overrides, zero-width padding and soft hyphens are
  removed, while the joiners that hold emoji families and Persian/Indic text
  together are kept. Text stays plain end to end — no HTML, no Markdown, no
  interpreted links — and message bodies never reach an application or security
  log.
- **Approval is optional and set per Party.** With it off a greeting is live
  immediately; with it on it waits, and the guest is told so. It is independent
  of the photo/video approval switch, and it governs new submissions only —
  turning it off does not publish a backlog somebody declined to approve.
- **An owner can delegate message moderation, and only that.** A new per-member
  capability, *Può gestire i messaggi Party*, lets one member approve, reject,
  hide, restore and Hero-promote guest messages. It is not a role: the album's
  `editor` gains nothing, and the delegate gains no Party governance — no
  tokens, settings, slideshow timing, pairing, face-search, photo/video
  moderation or member management. Only the owner may grant it, and clearing it
  or revoking the membership takes effect on the very next request.
- **Messages belong to one event.** They are scoped to the Party link rather
  than the album, so re-enabling Party mode starts a silent wall instead of
  resurrecting last year's greetings, and revoking a Party empties the feed
  without rewriting a single row.
- **A revoked delegation cannot come back with a re-invitation.** Membership
  rows are reused when the same person is invited again, so the capability is
  now cleared explicitly on both revoke and re-invite: a new invitation
  lifecycle always needs a new decision by the owner. The runtime check is
  unchanged and still the enforcement — an accepted, unrevoked membership
  carrying the flag — so this is defence in depth rather than a new gate.
- **Moderation is a state machine in the domain.** The five moves the product
  offers — approve, reject, hide and the two ways back through restore — are the
  only ones the backend permits; `visible → rejected`, `pending → hidden` and
  the idempotent-looking no-ops are refused with `400 invalid_transition`. The
  UI and the API now expose exactly the same set, and an audit line can no
  longer describe a decision nobody made. Authority is still checked first, so a
  stranger attempting an impossible move gets a generic not-found rather than a
  400 confirming the message exists.
- **Deleting an album that has hosted a Party works again.** Every Party table
  carries a restricting foreign key to the album and none of them was cleaned
  up, so deleting such an album failed on the constraint — a defect that
  predates guest messages and that the new table would have added to. Album
  deletion now removes its Party state in foreign-key order, exactly as it
  already removed its shares. Guest photos are untouched and stay in the owner's
  library.
- **Fire TV shows them two ways.** An *Elegant Ribbon* holds one message at a
  time in a still, high-contrast band across the bottom — never a ticker — and
  steps aside while the MENU/QR overlay is up. A *Hero* card, promoted only by
  the owner or their delegate, appears full-screen roughly every ten media
  transitions in a genuinely autoplaying slideshow: it holds the current item
  rather than moving the index, waits for the boundary a video was going to
  reach anyway instead of truncating it, and is suspended entirely while a guest
  is running a Party face filter. Older TV builds are unaffected —
  `TvAlbumItem.mediaType` is still `image | video`, and the message feed is a
  separate endpoint they never call.
- **A Hero card cannot strand the wall or talk over a video.** The advance a
  card postpones is now an explicit ledger with a single function able to spend
  it, so a card withdrawn early still hands the wall on — a finished clip can
  raise no second boundary — and a card timing out as the poll withdraws it
  advances once rather than twice. A paused wall keeps the owed advance and takes
  it on resume; a face filter or manual navigation discards it, because the
  index then belongs to whoever just chose it. A card raised at a video's
  configured cap also withholds playback for its duration, so the clip no longer
  keeps running, audio included, behind an opaque card.

### Mobile Android

- **Physical Android HLS probing no longer discards the response type before
  classifying it.** The bounded Range probe snapshots status and `Content-Type`
  before aborting the body transfer. This preserves React Native's native
  response head and prevents a real HLS `200` from becoming the false “Video
  non disponibile per la riproduzione” state. Mobile advances to `0.2.7`
  (`versionCode` 8) for physical playback acceptance.
- **Long viewer sessions no longer drift after mixed portrait/landscape use or
  falsely retire playable videos.** Pager geometry now comes from the list's
  measured layout rather than the window notification that precedes it;
  rotation re-anchors by direct pixel offset, and a scroll completion is
  accepted only when it belongs to a user gesture begun at the current width;
  the correction repeats when native content reaches its new size, so a
  high-index landscape target cannot be clamped against the old portrait width.
  Only the focused video probes the server, it refreshes the manual session
  cookie when focus returns, and exhausted preparation, rate limiting, server
  faults or transport timeouts surface as retryable playback failures instead
  of the permanent “video unavailable” verdict. Mobile advances to `0.2.6`
  (`versionCode` 7) for sustained physical viewer acceptance.
- **The media viewer now preserves the selected item through rotation and waits
  for real native video readiness.** Full-screen photos and fallback posters use
  contain without changing thumbnail crop behavior; a width change re-anchors
  the mounted pager to its current logical index without becoming a fake swipe.
  Video status starts from `player.status`, follows replacement-player events,
  and mounts the native surface only at `readyToPlay`, leaving probe,
  preparation, loading, unavailable and error states explicit. Mobile advances
  to `0.2.5` (`versionCode` 6) for physical acceptance of the completed viewer.
- **The full-screen media viewer now owns a real pager viewport.** The pager
  fills the available height and gives every photo/video cell exactly one device
  width. Back navigation leaves first and clears the viewer sequence on route
  unmount, while render-time index clamping prevents stale positions from
  dereferencing an absent slide. Mobile advances to `0.2.4` (`versionCode` 5)
  for physical acceptance of the viewer fix.
- **Authenticated images no longer stop globally after sustained browsing.**
  The six-request image semaphore now transfers an occupied permit directly to
  a queued fetch without incrementing its active count. Diagnostics expose only
  aggregate active/queued counts, and regression coverage proves liveness after
  queued bursts, permanent failures and logout generation changes. Mobile
  advances to `0.2.3` (`versionCode` 4) for physical acceptance of the fix.
- **The signed APK now reaches the login screen instead of closing from the
  Android splash.** The release had autolinked `expo-font` 57 beside Expo SDK
  54's `expo-modules-core` 3, producing a native `NoSuchMethodError` before
  JavaScript could start. `expo-font` is now an explicit SDK-owned dependency,
  every autolinked Expo Android module is checked against the SDK 54 version
  map, and both PR CI and the signed release run cold-launch the generated APK
  in an Android emulator. Mobile advances to `0.2.2` (`versionCode` 3).
- **Cold start on a fresh installation no longer initializes authenticated
  sync storage before login.** The SQLite ledger now uses Expo's database-name
  contract, its parent is created synchronously by Expo, and an optional sync
  initialization failure cannot take down the gallery. SecureStore reads are
  bounded so a native storage fault cannot leave the restore screen spinning
  forever. The Expo status-bar package is aligned with SDK 54. Mobile advances
  to `0.2.1` (`versionCode` 2) so the corrected signed APK can update the first
  test build in place.
- **Device-media synchronization ships.** The mobile client is a first-class
  authenticated gallery; it ingests locally stored photos and videos one-way into
  the owner's private library via the owner-scoped `POST /api/files` path. Sync is
  explicitly opt-in (off by default), defaults to new-media-only via a per-account
  baseline, and is driven by a per-account SQLite ledger with a 16-byte CSPRNG
  operation id sent as the `Idempotency-Key` (operation identity, never a SHA-256
  content hash — blob dedup stays server-side). Uploads default to Wi-Fi only and
  background execution is best-effort.
- **Signed Android release pipeline.** A manual, protected-main workflow emits a
  signed direct-test APK and a Play-ready AAB from one release variant and one
  upload key, pinned by `mobile/release-contract.json`; Google Play App Signing is
  the store boundary.

### TV client

- NubArca TV advances to `1.0.10` (`versionCode` 12) with OTA runtime
  `nubarca-tv-native-11`. OTA bundles are published through the protected-main
  GitHub workflow as signed immutable artefacts that production pulls by digest;
  the ordinary OTA signer never contacts production or rebuilds the APK on the
  server.

### Identity & Access

Authorization moved from a single `IsAdmin` boolean to roles and feature
permissions, and password recovery by email arrived alongside it. No public
registration was added.

The model is deliberately `USER → ROLE → PERMISSIONS`, with nothing in between:
a user holds exactly one role, the role owns its permissions, and there is no
per-user exception anywhere. When a different combination is needed, the
operator creates another role — a thing they can name, describe and reason
about — rather than an invisible exception on one account.

- **Roles are rows** — created, renamed, described, duplicated and deleted by an
  administrator. Three are built in and cannot be deleted: `Administrator`,
  `Member`, `Restricted`. `Administrator` is immutable and always holds the
  whole catalogue. `Member` carries every non-administrative permission by
  default, because that is what every pre-role non-admin account became:
  existing users keep exactly the access they had. A role's identity is an
  immutable server-generated key, so renaming one never re-points a single user.
- **Permissions** — one catalogue of fourteen feature-surface keys
  (`people.access`, `semantic-search.access`, `laboratory.access` and its two
  sections, `cloud-functions.access`, `private-vault.access`, `tv.manage`,
  `cast.access`, and five separate administration permissions). The catalogue is
  authoritative: an
  unknown key is rejected server-side and never stored, and so is a Laboratory
  section without the Laboratory shell.
- **No privilege escalation** — `admin.roles.manage` can only ever be held
  through the Administrator role, assigning that role requires holding it, and
  any other role may only be assigned by somebody who already holds everything
  it grants. A user manager therefore runs ordinary accounts and can never
  promote anybody — including themselves.
- **Server-side enforcement** — People, semantic search, the Laboratory and its
  sections, Cloud Functions, the Private Vault, TV device management and each
  administration surface are gated by ASP.NET Core policies. Frontend hiding is
  UX only. Ordinary search, files, media, albums, sharing and trash stay open to
  every authenticated user, so a Restricted account keeps the whole core
  personal cloud — and semantic search is refused without disabling the media
  endpoint that also supports it.
- **Immediate effect** — the authorization handler reads current database state
  per request, so assigning a role, or editing one, applies to every affected
  user on their next request, with no re-login and no second session subsystem.
- **Session versioning** — a credential change (self-service, admin reset, or a
  completed recovery) increments `User.SecurityVersion` in the same transaction
  as the new hash, invalidating sessions opened with the old password. Changing
  your own password signs out your other devices, not the browser you used.
- **Password recovery by email** — opt-in and OFF by default. The request
  endpoint answers one generic message for every case, so it discloses nothing
  about which addresses exist; it is rate limited per source IP and per
  normalized email. Tokens carry 256 bits of entropy, are stored only as a
  SHA-256 digest, are single-use with a short expiry, and travel in the URL
  fragment so they never reach a reverse-proxy log. A reset does not sign the
  user in. With mail unconfigured, authentication is unaffected and the
  administrator's manual reset remains the recovery path.
- **Richer profiles** — first/last name, time zone, last login and
  password-changed-at, editable by the user and by an administrator. Email
  remains the login and recovery identity and is not editable from either.
- **Admin user management** — a list of accounts with one way in, instead of a
  row that grew a button per capability. Creating a user opens a real modal over
  the page; managing one opens a side sheet whose Profile / Access / Security
  are tabs, so Security is never behind a long scroll. Access offers the role
  and a read-only preview of what it contains, read from the role itself:
  choosing a different role explains it immediately, before anything is saved.
- **Roles administration** — a first-class `/admin/roles` destination behind its
  own permission. Grouped, described check cards rather than a technical table;
  every change is a draft until one deliberate Save, applied atomically with
  optimistic concurrency; enabling a Laboratory section enables the Laboratory
  with it; a role in use says how many people a change affects, and cannot be
  deleted until they are reassigned.
- **Operator CLI** — `users set-role --email <addr> --role <role>` assigns any
  role this installation has, by key or by name, and refuses to demote the last
  active administrator. `users revoke-admin` now returns an account to `Member`
  rather than removing its feature access.

Migration `AddRolesPermissionsAndPasswordRecovery` adds `RoleKey`, backfills
`Administrator` from `IsAdmin` and `Member` for everybody else, then drops
`IsAdmin`. `MakeRolesFirstClass` then creates and seeds the role tables, reads
the per-user exception rows, turns every distinct effective permission set into
a real role — reusing an existing role where one already matches, and one
`Migrated access N` role for every user who resolved to the same set — and only
then drops the table. Both orderings are deliberate and covered by PostgreSQL
integration tests: for every account, the permissions in force after the upgrade
equal the permissions in force before it. `isAdmin` survives only as a computed
compatibility field on `/api/auth/me` and the admin import user picker; nothing
stores it.

### Ask NubArca

An optional assistant that explains NubArca **as a product**. It is off until an
operator configures a model, and it answers from the documentation shipped with
the running release — never from the library.

- **Protocol and trust are separate.** An endpoint speaks the OpenAI-compatible
  chat format whether it is a hosted provider or the operator's own model
  server, so the format says nothing about who holds the bytes. Each named model
  profile states `Trust=External` or `Trust=LocalTrusted`, and NubArca **never
  guesses it from the URL** — `localhost` is what a reverse proxy in front of a
  cloud API looks like, and a trusted GPU server on another host is not on this
  LAN. An unknown, empty or numeric value is invalid rather than "probably
  local", and no browser request can choose or override it.
- **Local means eligible, not powerful.** Effective capability is
  `model trust ∩ feature policy ∩ caller permissions`. A trusted local model is
  eligible for private context and read tools; Help gives it neither, because
  Help's own policy is public product knowledge. Configuring a local model makes
  Help local — it does not make Help able to see anything new. No trust level
  grants write tools or unconfirmed execution.
- **The boundary is structural.** The Help service's constructor holds a
  text-only model runtime, a retriever, the model resolver and a logger — no
  database, no storage, no people, no albums, no search. The outbound request has
  no `tools`, `functions` or `tool_choice`, absent rather than empty, and the
  runtime interface has no optional parameter reserving one. The chat request
  has no field for a file, album, person, search, URL or retrieval domain.
- **Answers are grounded, or there is no answer.** Product knowledge comes from
  an explicit manifest of approved documents, each classified by audience,
  intent and kind, replacing "every `docs/**.md`" — which let an operations
  runbook outrank the guidance somebody asking "how do I use faces?" needed.
  Retrieval is local and deterministic: section-aware chunks, one shared
  Italian/English stopword set, a feature-alias catalogue, field-weighted
  ranking, and an evidence gate. Below the gate NubArca makes **no model call at
  all**, rather than paying a boundary crossing for an answer improvised from
  irrelevant paragraphs.
- **Faces guidance** was written for the assistant, in Italian and English, and
  is held against the interface it describes: a test fails if a tab is renamed
  without the guidance following.
- **The disclosure tells the truth about which model answered** — distinct copy
  and a distinct badge for external and local, and deliberately no claim that a
  local endpoint has no internet egress, because NubArca does not run that
  process and cannot prove it.

Conversations are not stored: they live in the browser, and a bounded slice
rides with each request. See
[docs/help-assistant.md](docs/help-assistant.md).

### Local retrieval platform

The retrieval behind Ask NubArca became a general capability. Product Help is now
one **domain** on it rather than its shape — and the same substrate now carries
owner-private documents and a local assistant, with no redesign.

- **Domains carry a privacy policy, defined in code.** `product-help` is public
  and may ground an external model. `nubarca-repository` — NubArca's own approved
  tracked source, for development and diagnostics — is system-internal and
  **never** reaches an external model. That holds even though NubArca is public
  on GitHub today: public hosting is a fact about this month, not a property of
  the domain, and the rule has to stay right for an installation carrying local
  patches or a private fork. The policy is a compiled table, so no database edit,
  admin endpoint or restored backup can widen it — and the check runs over the
  evidence itself, before a prompt exists.
- **One source, many domains.** A document that is both repository knowledge and
  approved product help is stored once, chunked once and embedded once, with a
  membership row per domain. Each domain keeps its own classification of it.
- **Retrieval is hybrid, and lexical stays first-class.** Optional local ONNX
  text embeddings, a dimension-scoped pgvector index and Reciprocal Rank Fusion
  join exact matching rather than replacing it — an identifier, a configuration
  key or a file name is a permanent use case that vectors are worse at. The
  fusion works on ranks rather than scores, because BM25 and cosine are not
  calibrated to the same scale.
- **Embeddings are local, and there is no hosted alternative.** Embedding is how
  NubArca decides what to send; routing that through a third party would send the
  whole corpus somewhere in order to work out what may leave. Model weights are
  never committed and never downloaded — a missing model degrades retrieval to
  lexical with a reason, and nothing becomes unhealthy.
- **Semantic retrieval is off by default and fails soft.** Disabled, no profile,
  missing model, missing pgvector and an unsupported dimension all fall back to
  lexical and say which. Product Help keeps working with no database index at
  all, from the corpus in the image.
- **Operator diagnostics** — `rag domains`, `status`, `index`, `coverage`,
  `query`, `evaluate`, `seed-profiles` and `validate-model`. `rag query` shows
  what retrieval found and how each path ranked it, and never calls a generative
  model: "retrieval found the wrong thing" and "the model wrote something wrong"
  are fixed in different places. `rag evaluate` reports Recall@5, MRR and
  top-3-expected-source against a golden set, with no LLM judging anything.
- **Query text, passage text and vectors are never logged, returned or sent.**

Hardening found by reviewing the pushed implementation, before anything private
is introduced:

- **A partial index run no longer deletes what it did not look at.**
  `--limit N` used to reconcile as though it had seen the whole snapshot, so a
  command asking for less work removed every membership past the cap.
- **Repository bytes are read from the commit, not from the working tree.** The
  indexer resolves a revision and then reads Git objects at it, so an index can
  no longer stamp a commit SHA onto whatever was half-edited on disk. Tracked
  symlinks are refused rather than followed, so no target outside the checkout
  can be imported.
- **Content identity and domain snapshot are separate, so two domains sharing a
  source upgrade one at a time.** A source row is one content interpretation
  `(SourceKey, ContentHash, IndexFormatVersion)`; the **membership** records
  which snapshot its own domain reads that content at. A file unchanged between
  two revisions is the same row, so the second domain's upgrade moves one
  revision forward and re-derives nothing — identical content, chunks and
  embeddings are reused. A row only one domain uses is rewritten in place, so an
  ordinary edit still costs one embedding; a row another domain is serving forks
  instead, and the old one is deleted when its last membership leaves. The
  predecessor kept the revision on the source row: advancing the repository
  rewrote what Product Help was serving, that conflict was refused — correctly —
  and Help could not go first for the same reason, which left a release
  lifecycle with no legal first step.
- **A domain holding two revisions refuses to answer** until a reindex
  converges, instead of picking a "most common" revision that means nothing.
- **Reclassifying a document now invalidates the cached index.** All the ranking
  metadata lives on the membership row, so a running server used to keep serving
  the old classification until it restarted.
- **A slow embedding model can no longer exceed its configured concurrency.**
  The inference slot is released when the native call actually stops, not when
  NubArca stops waiting for it, and a timeout is a sanitized resumable reason
  rather than a crash.
- **Improving a chunker now rechunks what is already indexed**, instead of
  applying only to files somebody happens to edit afterwards.
- **A benchmark question may not appear in the corpus it is measured against**,
  enforced by a test — which immediately caught one that had been line-wrapped
  back into the documentation.
- **An oversized tracked file is refused before it is read.** `ls-tree -l`
  carries each entry's blob size, so the verdict comes from the tree entry
  rather than from reading the object — size used to be learned by loading the
  thing being refused, which made a tracked multi-gigabyte file an
  `OutOfMemoryException` inside a service. Underneath it, the `cat-file` session
  enforces its own ceiling from the object header before allocating, because
  that number arrives from a subprocess and a caller who forgot to check must
  not be able to turn it into an allocation.
- **A dead `cat-file` session is killed, never resynchronized or reused.** Every
  blob read is time-bounded. The stream is a single conversation, so anything
  that abandons a response leaves those bytes queued and the next read would
  parse blob content as a header, returning every later object as somebody
  else's; resynchronising would mean consuming exactly the work being refused.
  The process is killed instead, the session faults, and every later call fails
  immediately with a sanitized reason.
- **Cancelling an index run is no longer reported as a repository timeout.**
  A delay linked to the caller's token completes the instant a run is cancelled,
  so the race read "the delay won" as "Git was too slow" and gave a
  permanent-looking failure to something the operator did on purpose.
  Cancellation now reaches the caller as itself; only the reason differs.

Media metadata, People and Faces did not become retrievable knowledge. See
[docs/rag-platform.md](docs/rag-platform.md).

### Owner-private document knowledge

`user-documents` is NubArca's first **OwnerPrivate** retrieval domain: the first
knowledge in the system that belongs to a person rather than to the product. A
supported native text document in somebody's library becomes extracted text,
chunks and local vectors, and a LocalTrusted model answers questions from it —
with nothing of anybody else's in the request, and nothing at all leaving the
installation.

- **Extraction and chunking are local and native.** A supported text document is
  read, extracted and chunked on the installation's own hardware; no document,
  and no fragment of one, is sent anywhere to be understood.
- **Text embeddings are local and profile-scoped.** Private vectors are produced
  by the same local ONNX embedding path as the rest of the platform and keyed by
  profile, so a profile change re-derives rather than silently mixing
  dimensions. There is no hosted embedding alternative here either.
- **Retrieval is owner-scoped before ranking, not after it.** The lexical index
  is built from one person's rows for that request, and semantic retrieval is
  exact cosine over that owner's eligible vectors. An approximate index with an
  owner predicate would not be an owner-prefiltered search — the traversal would
  cover everybody and the filter would only decide what surfaced, which silently
  gives a person with few documents fewer and worse results. Owner scoping
  therefore happens before ranking and before any limit is applied.
- **Derived rows are not authority; the live `FileItem` is.** A `DocumentText`
  records an extraction that happened in the past, and the file may since have
  been deleted or moved into the Private Vault. Every private read joins the
  live `FileItem`, so a chunk whose file no longer qualifies is not in the
  corpus at all. Cleanup is housekeeping: a boundary that only holds once a
  sweeper has run is broken for as long as that sweeper is behind. Blob identity
  is never knowledge authority — two owners holding the same deduplicated bytes
  have two independent extractions.
- **Private storage is separate, not symmetric.** Private content lives in
  `document_texts` / `document_chunks` / `document_chunk_embeddings`, which are
  owner-scoped by schema, and never in `rag_sources`. Forcing it through the
  system tables for symmetry would put a person's text in the table every system
  domain reads, one forgotten `WHERE` away from a cross-owner answer. What the
  two share is the contracts: chunking, embedding, fusion, the evidence gate and
  domain policy.
- **Only a LocalTrusted model may receive private evidence, and only a bounded,
  approved slice of it.** The policy is the intersection of model trust with
  domain policy, enforced over the evidence itself before a prompt exists. For
  an owner-scoped domain it also requires the authenticated owner, and every
  piece of evidence must carry it: unstamped evidence is refused as firmly as
  wrong evidence, because treating "null" as "probably fine" is exactly how a
  system domain's chunk would reach a private prompt.
- **An External model receives zero calls for the private-documents operation.**
  `Assistant__PrivateKnowledgeModel` must resolve to `LocalTrusted` with no
  fallback; an External configuration produces no provider call at all, so the
  question itself never leaves either. The operation derives the owner from the
  request's identity and the domain from a constant, and its request shape has
  no field for an owner, a domain, an object id, a model or a trust level — a
  client cannot redirect it, because there is nowhere to put the instruction.

Owner-private document knowledge is now supported through the dedicated
`user-documents` boundary. This does not add Assistant tools, actions, arbitrary
filesystem access, cross-owner retrieval, or External private generation.

### Rich document ingestion

A person can now put a PDF, Word document, Excel workbook or PowerPoint
presentation in their library and ask NubArca about it. A scanned PDF is
recognised locally. Citations keep a location a person can turn to — a page, a
heading path, a sheet, a slide.

Nothing about the privacy boundary moved. Rich extraction changes WHAT can become
eligible document text; it does not change who owns it, who may retrieve it,
which model may see it, or how that model is authorized.

- **Format is decided from the bytes.** The declared content type and the
  filename answer one question — is opening this file worth doing — and never
  what it is. An Office package must declare its own main part, and a filename
  that contradicts the declaration is refused rather than resolved in either
  direction: a DOCX renamed `.xlsx` reaching the spreadsheet parser is untrusted
  input arriving somewhere written for a different structure. Legacy binary
  Office, macro-enabled packages and password-protected documents are refused by
  name — legacy and encrypted share their first eight bytes, so without looking
  further every protected file would be reported as a 1997 Word document.
- **Packages are treated as hostile structured input.** Entry count, per-entry
  size and total uncompressed size are read from the archive DIRECTORY and
  enforced before the Open XML SDK is handed the package, so a compression bomb
  is refused on the strength of what it claims about itself, before a byte is
  expanded. Nothing is extracted to disk; traversal-shaped entries are refused
  anyway; external package relationships are never dereferenced. **Parsing means
  reading visible document information — it never means executing document
  behaviour.**
- **Word keeps what the document says.** The heading path comes from the
  document's own outline levels, tables are rows rather than loose cells, and
  deleted tracked-change text is excluded: somebody who struck a clause and sent
  the file for review has said that clause is gone. A hyperlink contributes its
  display text and never its target. No page numbers, because Open XML does not
  describe pages — pagination is a layout-engine result and any number here would
  be invented.
- **Excel is read, never run.** A formula is extracted as its expression plus the
  value the workbook last stored, and NubArca does not recalculate it or claim it
  did. Hidden sheets are not ingested: that is where lookup tables and scratch
  work live, and importing them would surface material the author took out of
  their own view. Rows carry their headers, because the relationship between a
  label and its value is the only reason the table exists.
- **PowerPoint keeps slide boundaries, and speaker notes are ingested** as their
  own block — the slide says "Pilot" and the notes say why the date moved.
  Hidden slides are not.
- **PDF renders only what it cannot read.** Page text first; a page is recognised
  only when its own text is unusable, judged by a bounded deterministic heuristic
  rather than by a length check that a scanner's header stamp passes and a
  broken-font page passes too. A page needing recognition that cannot get it
  makes the whole extraction unavailable rather than publishing a document
  quietly missing its scanned pages.
- **OCR is local, off by default, and a child process.** A managed wrapper binds
  native code into the API where a hang cannot be interrupted; a child can be
  killed, which is what makes the page timeout a bound rather than a report. The
  page travels on stdin, so no private page is written to a temp file. Stdout is
  read under a hard cap because it is untrusted process output. Nothing is
  downloaded — a language that is not installed makes OCR report not-ready, and
  an installation with no engine boots normally with affected PDFs reported
  retryable rather than permanently refused. Tesseract is the baseline behind a
  provider seam, not a claim about final OCR quality.
- **One reading of a file is authority.** `DocumentText.IsCurrent`, with a
  filtered unique index and the shared eligibility boundary requiring it.
  Resolving that by timestamp or query order would let a clock decide which
  interpretation of somebody's document answers them, and every such answer looks
  correct. When bytes change the old reading stops being authority before the
  replacement is attempted; when bytes are unchanged and a newer parser fails,
  the working reading keeps it.
- **Location is typed, and `Page` stays a real PDF page.** Slides, sheets and
  Word sections live in `LocatorKind`/`LocatorIndex`/`LocatorLabel`, because a
  field meaning "page-like thing" cannot be read without knowing the format and
  the reader that forgets renders "Page 4" for a spreadsheet.

No visual or page embeddings, no reranker, no query rewriting and no retrieval
tuning: rich text becomes ordinary passage text and flows through the retrieval
that already existed. No Assistant tools or actions were added, no legacy or
macro-enabled Office is parsed, and images embedded in documents are not
recognised.

### Google Cast

A video can be sent to a Chromecast, a Google TV, an Android TV or any other
certified Google Cast receiver, from Chrome on a desktop or on Android. The
browser stays a real remote control, and changes made on the television flow
back into it. See [docs/google-cast.md](docs/google-cast.md).

The television has no NubArca session and cannot be given one, so NubArca
authorises *before* playback instead of trying to authenticate the receiver.

- **A temporary, single-video grant** — 256 bits of CSPRNG entropy, returned once
  and held only in the sender tab's memory; the database stores the SHA-256
  digest and nothing else. It reaches one file, for one user, for six hours by
  default (`Cast__GrantLifetimeMinutes`, clamped to 30–720). Never written to web
  storage, browser history, a log or an audit payload.
- **A grant is not standing authority** — every Cast request, including every HLS
  segment, re-reads the grant, the account, the permission and the file. Removing
  `cast.access` from a role or disabling an account stops the *next* segment,
  with no re-login: the same "permissions change on the next request" contract
  every other endpoint has. Every failure answers one indistinguishable `404`.
- **`cast.access`** — a fourteenth catalogue key, *Trasmissione su TV*. Held by
  Administrator and Member (the migration adds it to an existing Member role);
  never granted to a custom role an operator built themselves.
- **The existing video contract is untouched** — `/api/files/{id}/video` and its
  ladder routes stay cookie-only and owner-scoped. Cast is a separate route
  family that reuses the same HLS pipeline, with no second transcoder and no
  second copy of the media. The Cast master *and* every variant are rewritten to
  signed grant-scoped URLs, because HLS resolves a relative URI against the
  playlist's URL and discards the query — an unsigned variant would stall the
  receiver on its first segment. Every URI is validated against the storage
  layer's own whitelist and a playlist with one bad URI is rejected whole.
- **CORS is not enabled globally** — one policy, attached to the Cast media
  routes and nothing else, echoing only the exact origins an operator configured.
  Never a wildcard: these URLs carry a bearer secret.
- **The secret stays out of logs** — it must ride in a URL, so it rides in the
  query string, and `deploy/nginx.conf.example` ships a token-free access-log
  format for `/api/cast/media/`.
- Videos only. Google's Default Media Receiver, so no custom receiver and no Cast
  Developer Console registration. Chrome on iPhone and iPad is not supported by
  the Google Web Sender — every iOS browser is WebKit underneath.

### Albums

There is now exactly ONE way to choose photos and videos for an album: the
Media Library, with the multi-selection it already had. The shared-album flow
used to carry a second, smaller picker of its own — a photo-only grid with no
tabs, no search, no filters and no videos — so which media a user could reach
depended on which page they had started from.

- **One destination picker** — "Add to album" opens a single dialog listing
  *your albums* and, separately, the *shared albums you may contribute to*, each
  with the cover mosaic the album card already returns. The two groups are never
  flattened together: a shared row names the owner and the role held there,
  because that difference is real. A Viewer's album is not offered at all —
  a destination the server would refuse is worse offered than absent.
- **The endpoint distinction is ours, not the user's** — one *Add* button files
  into an owned album through the ordinary bulk membership route, and into a
  shared album through a new bulk contribution route. Contribution semantics are
  unchanged: a reference to media the contributor still owns, no copy, no
  transfer, still withdrawable.
- **`POST /api/shared-albums/{id}/contributions/bulk`** — up to 1000 ids, the
  same ceiling the owned-album bulk routes use, sharing one definition of
  "contributable" with the single-item endpoint rather than restating it. A
  Viewer is refused outright; everything per-file becomes counts, because naming
  a skipped id would say whether it exists. Duplicated, already-present, foreign,
  deleted, excluded, vaulted and non-media ids are skipped, never a reason to
  discard the valid ones. Each item that lands leaves the same audit row a single
  contribution would have.
- **A shared album's "Add from library"** goes to `/media` carrying the album as
  transient router state — not a URL, because "I am filling this album" is a
  moment in a session and not an addressable place. The Library stays the
  ordinary Library: every tab, search, filter, sort and the normal grid, plus a
  notice naming the album and a way back. The picker simply opens with that album
  already chosen.
- **Videos work** — media now comes from the library selection rather than a
  photo-only list.

An album is an album. "Shared with me" used to be a second primary destination,
which made somebody else's album read as a different product: a different list,
a different card, a bespoke wall and a bespoke lightbox. Ownership and role
decide WHAT a person may do with an album — never whether it looks and behaves
like a different thing.

- **One Albums destination** — `/albums` holds the user's own albums and the
  ones other people have shared with them, in one grid with one search and one
  sort, filtered by *All / Mine / Shared*. The collection lives in the URL, so
  `/albums?scope=shared` is a real address; the old `/shared-albums` list
  redirects to it and `/shared-albums/{id}` is untouched, because that is the
  RECIPIENT's album and owner and recipient must never resolve to one route.
- **Ownership stays unmistakable** — every card says whose album it is and, for
  a shared one, what the membership may do. A shared card carries no Delete at
  all: an action this caller may not perform is absent rather than disabled. The
  two collections remain two API shapes and are normalised only at the
  presentation boundary.
- **A pending invitation is not an album** — invitations keep their own compact
  section above the grid, and a received *copy* keeps its own, because accepting
  an invitation gives you a view of somebody else's album while accepting a copy
  gives you an album of your own that nobody can revoke.
- **The recipient gets the real browser** — All / Photos / Videos with the
  album's own counts, the same justified wall geometry as the library, and the
  same full-screen viewer. The bespoke shared lightbox is gone. The viewer now
  takes its media SOURCES explicitly: an album-scoped item uses only URLs the
  server built, and there is no branch that falls back to `/api/files/{id}`.
- **`GET /api/shared-albums/{id}/items` pages and filters** — `kind`, `cursor`
  and `limit`, in an envelope that also carries the album's per-kind counts. It
  used to serve a whole album on every open. `kind` is the only filter a shared
  album gets, and it is safe because it is nothing new: it is answered from the
  media category the item shape already carried. Filename, People, capture date,
  GPS, favourites and ratings stay absent — a filter that needed owner-private
  metadata to answer would BE that metadata, leaked one question at a time.
- **Album Play** — an explicit ▶ Play on owned and shared albums alike. It walks
  the current sequence (the active tab, search and filters), holds a photo for a
  bounded moment, waits for a video to end, pages as it goes and stops on the
  last item with an offer to run it again. It mutates nothing, which is why a
  shared Viewer gets the identical control. It is not Party and not
  Show-on-TV: those remain the owner's publication settings.
- **Nothing else moved** — download stays independently permission-gated per
  item, withdrawal stays the caller's own contribution only, curation stays the
  server's `canEdit` rather than the role label, and revocation still takes
  effect on the very next request, cursor in hand or not.

## 0.3.0

NubArca `0.3.0` is the consolidated product baseline: one coherent identity
across source, runtime, database and clients.

### The product

A self-hosted, local-first personal cloud for a single operator and their users,
running on one server through Docker Compose.

- **Storage** — originals are immutable and content-addressed by SHA-256, so
  identical content is stored once. Folders, albums, moves and renames are
  database-only operations that never rewrite a byte. Reference accounting is
  exact, and physical deletion happens only after the last reference is released
  and a configured grace period has elapsed.
- **Files** — owner-scoped files, folders, search, rename, move, Trash and
  restore. Missing and foreign resources are indistinguishable in responses.
- **Sharing** — revocable share links with expiry and download limits; albums
  with viewer, contributor and editor roles, plus detached album copies.
- **Media** — photo and video galleries with small thumbnails, medium previews,
  posters and metadata; a full-screen viewer; HTTP Range video streaming and
  optional adaptive fMP4 HLS.
- **Photo organization** — date-based foldering through previewable, cancellable
  background jobs. Moves are logical: originals, derivatives, metadata and
  shares survive intact.
- **Ingestion** — resumable staged browser uploads and resumable server-side
  imports with persisted per-item manifests, progress, cancellation and
  diagnostics.
- **Jobs** — a durable PostgreSQL-backed queue with leases, heartbeats, retries,
  bounded slices, priorities and cooperative cancellation.
- **Local AI** — semantic text-to-photo and text-to-video search, image
  similarity, face detection/embedding/clustering and owner-level People,
  including faces in videos. Everything runs locally and is disabled by default.
  Every derived artifact belongs to the owner of the file it came from.
- **Living room** — NubArca TV for Fire TV and Android TV: QR pairing,
  remote-first albums and slideshows, personal videos, and Party Mode refresh.
- **Laboratory** — Plates and the experimental Aesthetics Lab, owner-private and
  isolated from the main library. Disabled by default.

### Identity

One product name, applied everywhere it can be applied:

- solution, projects, assembly and namespaces are `NubArca.*`;
- operator configuration is `NUBARCA_*`;
- the PostgreSQL database and role are `nubarca`;
- Docker images, containers, network, named volumes and the Compose project are
  `nubarca-*`;
- container and host filesystem paths are `/var/lib/nubarca`, `/srv/nubarca`,
  `/mnt/nubarca`, `/var/cache/nubarca` and `/opt/nubarca`;
- backup archives are `nubarca-<timestamp>`;
- browser storage keys are `nubarca.*` and the photo-export folder is
  `NubArcaExport`;
- persisted logical container keys are `__nubarca_plates_` and
  `__nubarca_aesthetics_` (migration `RenameLogicalContainerKeyPrefixes`).

`scripts/check-nubarca-identity.sh` asserts this as a positive contract, and
`NubArcaIdentityTests` runs it inside `dotnet test`. The contract states what the
product is — solution, assembly, namespaces, package identifiers, cookie prefix,
Compose resource names, release version — so any drift fails, and it carries no
compatibility allowlist.

Installation-specific values are operator configuration rather than source
constants — the public origin, the PostgreSQL credentials, the hash peppers and
the TV signing material all live outside Git. Where a source constant previously
pinned the production origin, the pin is preserved and still fails closed: a
production TV build or an OTA publication with the origin unset is refused rather
than defaulted.

### Breaking changes

- **Every web user is signed out once.** The authentication cookie is now
  `NubArca.Auth`.
- **Every paired television must be paired again once.** The TV session cookie is
  now `NubArca.TvSession`. An Android `applicationId` cannot be renamed and the
  released APK is not rebuilt, so a single re-pair was accepted rather than
  carrying the former cookie name forward indefinitely.
- **The one-shot browser-preference migration is removed.** Theme, language and
  navigation preferences already moved to `nubarca.*` keys; a browser that has
  not loaded the app since then returns to the defaults (dark theme, Italian,
  expanded navigation).
- **The unadvertised pre-rename APK download alias is removed.** The canonical
  artifact is `/download/tv/nubarca-tv.apk`, with `/tv.apk` as a
  remote-friendly short alias.
- **Operator configuration is renamed.** Every environment variable that carried
  the former product prefix is now `NUBARCA_*`, with no fallback read of the old
  spelling. `.env` must be migrated before the new images start, or configuration
  silently reverts to defaults.
- **The PostgreSQL database and role are renamed** to `nubarca` by an in-place
  rename. Connection strings and backup/restore configuration must match.

### Native clients

Native clients version independently of the server and were not advanced:

| Client | Version | Runtime |
| --- | --- | --- |
| NubArca TV | `1.0.1` (`versionCode` 2) | `nubarca-tv-native-2` |

The released TV package `it.littlefly.nubarca.tv`, its signing certificate, its
OTA runtime contract and its published APK are unchanged.

### Verification

- **Browser end-to-end gate.** `tests/e2e` drives real browser engines against
  an ephemeral, self-contained stack that needs no credentials and never
  contacts an installation. The release gate is 72 Chromium tests across
  desktop, mobile and effective-200% layout, run against the *production-built*
  frontend behind a same-origin nginx front door rather than a development
  server. A run counts as passed only when the Playwright exit code, the JSON
  report's own totals and the required test count all agree.

### Fixed

- **Login on an installation served from a non-default port.** A reverse proxy
  configured from `deploy/nginx.conf.example` forwarded `Host $host`, which
  drops the port. The CSRF origin check then compared the browser's `Origin`
  against an inferred port 80/443, disagreed, and rejected every state-changing
  `/api` request with `403` — so the login form appeared to do nothing at all.
  Both the example proxy and the E2E front door now forward `$http_host`. An
  installation on `:443` was never affected. The check itself is unchanged: it
  was being given a host that had lost the port, not applying the wrong rule.
