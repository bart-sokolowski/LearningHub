# App Upgrade Design — Board polish, Business card, Notes second brain, Momentum, Capture & Calendar

Date: 2026-07-06
Status: Approved (all phases, no stops between phases)

## Phase 1 — Board polish + quick wins

- **Kanban drag:** `wwwroot/js/kanban.js` — add `sort: false` so sibling cards stop
  shuffling to preview an insertion point that is discarded (server re-renders from
  state on drop). Add drop-zone feedback: toggle `.kanban-drop-target` on the hovered
  `.kanban-column-body` (Sortable `onMove` / drag events); CSS gives it a soft
  `var(--primary-light)` tint + dashed inset border. Bump `app.css?v=N`.
- **N+1 fix:** `ILinkedNotesService.GetLinkCountsAsync()` returning
  `Dictionary<Guid,int>` via one grouped query (user-filtered); replaces the per-note
  loop in `NoteDashboard.LoadLinkCountsAsync`.
- **Housekeeping:** commit current UI-overhaul tree first; untrack `jobapps.db*` and
  gitignore them; fix stale CLAUDE.md claim that kanban uses `sort: false` (it will now).

## Phase 2 — Futuristic business card

- **vCard QR:** `BusinessCardService` switches QR payload to QRCoder
  `PayloadGenerator.ContactData` (name, headline, email, phone, URL = public profile
  when enabled). Scanning adds the user to contacts, offline.
- **.vcf endpoint:** `GET /u/{slug}/vcard` (anonymous, like the profile page) serving
  `text/vcard`; "Save contact" button on `PublicProfile.razor`.
- **Restyle `/u/{slug}`:** dark-native glass card — animated gradient border, grain/mesh
  background, monogram avatar, contact chips, on-page QR. Pure CSS, no new JS libs.
- **PDF card:** restyle to match; QR encodes the vCard.
- Wallet pass: deferred (needs Apple certs).

## Phase 3 — Notes → second brain

- **Data:** no schema change for links (`LinkedNote` stays). Surface existing
  `Note.JobApplicationId` in UI; add `bool IsFlashcard` (one migration).
- **Inline `[[wiki-links]]`:** `editor.js` listens for `[[` in Quill; autocomplete
  dropdown of note titles (fetched at editor init). Selecting inserts
  `<a href="/notes/{id}" class="note-wikilink">Title</a>` (HtmlSanitizer allowlist
  updated). On save, `NotesService` parses hrefs matching `/notes/{guid}` and syncs
  `LinkedNote` rows — links in text ARE the graph edges. Multi-select link dropdowns
  in create/edit modals are deleted.
- **Backlinks panel:** NoteDetails lists connected notes via existing
  `GetConnectedNotesAsync`; manual link dropdown removed there too.
- **Graph view:** `/notes/graph` — Cytoscape.js from CDN (matches Chart.js/SortableJS
  pattern). Nodes = notes colored by category, size by link count, edges = links,
  click → navigate. One interop JS file + one service call returning nodes+edges DTO.
- **Notes ↔ applications:** "Related application" select on note create/edit;
  ApplicationDetails gets a "Notes" card + "New note" shortcut pre-filling
  `JobApplicationId`.
- **Flashcards:** "Flashcard" toggle on a note; `/notes/review` filters flashcard notes
  (optionally by category/application), shuffles, title → flip → body. Pure Blazor
  state, no JS. Spaced repetition deferred.

## Phase 4 — Momentum (gamification + nudges)

- **Streak + weekly goal ring** on Dashboard: applications this week vs goal, current
  weekly streak. Computed from `AppliedDate`; only new storage is `WeeklyGoal` int on
  `ApplicationUser`.
- **Milestone toasts:** first application / response / interview / offer, detected from
  status history, shown once (`SeenMilestones` string field on user).
- **Stale nudges:** Dashboard card listing applications with no timeline update in
  10+ days (hardcoded threshold), each with a "log follow-up" shortcut.

## Phase 5 — Capture & calendar

- **Paste importer:** box on ApplicationForm accepting raw JD text or a URL →
  heuristic parse (title/company/salary regex; `og:title`/`og:site_name` when URL is
  fetched server-side) pre-fills the form. If `IAiService.IsConfigured`, AI may parse
  instead; regex path always works.
- **iCal feed:** `GET /calendar/{token}.ics` serving all the user's `ScheduledEvent`s;
  per-user random token on profile; copy-link UI on Profile. Builds on existing
  single-event `.ics` code.

## Phase 6 — Backlog (not building)

Funnel analytics page, spaced repetition, Wallet pass, AI mock interviewer, AI fit
score, PWA shell.

## Testing

One focused check per phase: wiki-link→LinkedNote sync round-trip; vCard payload
content; streak/stale-date calculations; importer regex parse; iCal feed validity.
Board drag + graph verified by driving the running app.
