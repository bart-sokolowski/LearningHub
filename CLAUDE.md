# JobApplicationManager — CLAUDE.md

## Project Overview

Job Application Tracker + Learning Hub built with Blazor Web App (ASP.NET Core 10).
Multi-user: ASP.NET Core Identity with per-user data ownership.

- **Job Tracker**: Track applications with status workflow, timeline updates, kanban board, charts
- **Learning Hub**: Rich-text notes with categories, tags, pins, colors, cross-links, PDF export
- **Documents**: CV/cover-letter storage with PDF/image previews
- **Profile & AI**: Auto business card, resume extractor, JD summarizer, cover letter drafts

---

## Tech Stack

| Layer | Technology |
|---|---|
| Frontend | Blazor Web App, InteractiveServer render mode |
| Auth | ASP.NET Core Identity (cookie), static-SSR login/register pages |
| Database | SQLite via EF Core 10, `IDbContextFactory` pattern |
| PDF Export | QuestPDF (Community License) |
| Rich Text | Quill 2 (CDN) + HtmlSanitizer on save |
| Charts | Chart.js (CDN) |
| Drag & Drop | SortableJS (CDN) — timeline reorder + kanban board |
| AI | Claude API via `IAiService` (`Anthropic:ApiKey` config / `ANTHROPIC_API_KEY` env) |
| PDF parsing / QR | PdfPig (resume text), QRCoder (business card) |
| CSS | Custom utility classes in `app.css`, light/dark themes via `data-theme` |

---

## Project Structure

```
JobApplicationManager/
├── Components/
│   ├── Account/        # Login, Register, RedirectToLogin (static SSR)
│   ├── Layout/         # MainLayout, AuthLayout, NavMenu, ReconnectModal
│   ├── Pages/          # Error, NotFound
│   └── Shared/         # NoteCard, ToastHost, RichTextEditor
├── Data/
│   └── ApplicationDbContext.cs   # IdentityDbContext<ApplicationUser>
├── Models/
│   ├── ApplicationUser.cs        # Identity user + profile fields
│   ├── JobApplication.cs / ApplicationUpdate.cs / ScheduledEvent.cs
│   ├── StoredDocument.cs
│   └── LearningHub/    # Note, Category, LinkedNote
├── Pages/              # Dashboard, Applications, Board (kanban), ApplicationForm,
│                       # ApplicationDetails, NoteDashboard, NoteDetails,
│                       # Documents, Profile
├── Services/           # Interfaces + implementations
├── Migrations/         # EF Core migrations
├── App_Data/uploads/   # User files (gitignored)
└── wwwroot/
    ├── app.css         # All custom CSS incl. dark theme + kanban + auth
    └── js/             # chart.js, download.js, timeline-sortable.js,
                        # kanban.js, editor.js (Quill), theme.js
```

---

## Key Conventions

### Authentication & Multi-user
- All routable pages have `@attribute [Authorize]`; account pages are `[AllowAnonymous]` static SSR (no `@rendermode`) so cookies can be set.
- Every user-owned entity (`JobApplication`, `Note`, `Category`, `StoredDocument`) has a `UserId` FK; **all service queries filter by `ICurrentUserService`** — never query these tables without a user filter.
- The first registered account adopts legacy rows with `UserId == null` (see `Register.razor`).
- Logout is a form POST to `/account/logout` (minimal API endpoint).

### Data Access
- `AddDbContextFactory<ApplicationDbContext>` — services create a context per operation (`await _factory.CreateDbContextAsync()`). Do NOT inject a long-lived scoped context into interactive components; that caused tracking bugs.
- Reads use `AsNoTracking()`; updates load-then-mutate inside a fresh context.
- Migrations run automatically at startup (`Startup.Configure`).

### Blazor Pages
- All interactive pages **must** have `@rendermode InteractiveServer` — omitting it causes silent button-click failures.
- Routes for notes use **plural**: `/notes/{Id:guid}`; back buttons go to `/notes`.
- SSR form pages (login/register) bind with `[SupplyParameterFromForm]`; the bound property name must match the `@bind-Value` expression root (`Input.*`).

### Rich Text (Notes)
- `RichTextEditor.razor` wraps Quill via `js/editor.js`; call `GetHtmlAsync()` in the submit handler (the editor writes HTML after form validation runs, so `Note.Description` has no `[Required]`).
- HTML is sanitized in `NotesService` on save; render with `@((MarkupString)...)` inside `.rich-content`.
- Use `HtmlText.ToPlainText / Excerpt / IsEmpty` for cards, search, and PDF export.

### CSS Patterns
Custom utility classes in `wwwroot/app.css` using CSS variables (`--primary`, `--gray-*`, `--surface`, etc.).

- **Dark mode**: `html[data-theme="dark"]` remaps the variables (gray ramp inverted). `js/theme.js` loads in `<head>`; toggle button lives in NavMenu. Never hardcode `background: white` — use `var(--surface)`.
- **Cache busting**: `app.css` is loaded with `?v=N` in `App.razor`; bump when changing CSS.

| Context | Class pattern |
|---|---|
| List pages | `applications-container` > `page-header` > `controls-bar` > `applications-grid` |
| Cards | `application-card` > `card-header` > `card-body` > `card-actions` > `action-btn` |
| Detail/form pages | `form-container` > `form-wrapper` > `details-container` > `content-grid` |
| Modals | `modal-backdrop-custom` > `modal-custom` > `modal-card` (custom, not Bootstrap) |
| Kanban | `kanban-board` > `kanban-column` > `kanban-column-body[data-status]` > `kanban-card[data-id]` |

### Search & Filtering
- Text search: `@bind:event="oninput"` + `@onkeyup` for instant filtering
- Select dropdowns: `@bind:after` to trigger refresh after selection

### Services (all Scoped)
| Interface | Purpose |
|---|---|
| `ICurrentUserService` | Current user id from auth state (used by every data service) |
| `IApplicationsService` | Applications + updates + scheduled events (status changes auto-log a timeline note) |
| `INotesService` | CRUD for notes + search/filter + pin toggle (sanitizes HTML) |
| `ICategoryService` | CRUD for categories |
| `ILinkedNotesService` | Bidirectional note linking (verifies both ends owned) |
| `INotesPdfService` | QuestPDF export of notes hierarchy |
| `IDocumentsService` | File uploads to `App_Data/uploads/{userId}`, 20 MB cap, extension allowlist |
| `IBusinessCardService` | QR + printable PDF business card from profile |
| `IAiService` | Claude API: JD summary, resume extraction, cover letters (`IsConfigured` gate) |
| `IJobImportService` | Paste JD text / posting URL → heuristic parse pre-fills ApplicationForm (typed HttpClient) |
| `ToastService` | Event-driven toast notifications |

`Momentum` (static): pure week/streak/milestone math for the dashboard goal ring — unit tested, no DB.

### SortableJS Interop
- Timeline reorder: `initTimelineSortable`, re-init via a `sortablePending` flag set whenever the list reloads (fixes the "empty at first render" bug).
- Kanban: `initKanban` with `sort: false`; on drop the JS reverts the DOM move and lets Blazor re-render from state after `UpdateStatusAsync`.

### Database
- `JobApplication` (int PK, UserId) — has many `ApplicationUpdate` + `ScheduledEvent` (cascade delete)
- `Note` (Guid PK, UserId) — belongs to `Category` (restrict), optional `JobApplicationId` (set null), has many `LinkedNote`
- `LinkedNote` — `SourceNoteId` (cascade), `TargetNoteId` (no action) → delete notes via `INotesService.DeleteAsync` only
- `StoredDocument` — UserId (cascade), optional `JobApplicationId` (set null); file bytes live on disk, not in SQLite

### Minimal API endpoints (Startup.cs)
- `POST /account/logout`
- `GET /documents/download/{id}` (+ `?download=true` for attachment disposition) — auth + ownership checked
- `GET /events/{id}/ics` — single-event calendar export
- `GET /calendar/{token}.ics` — anonymous subscribe feed of all events; `CalendarToken` on the user is the secret
- `GET /u/{slug}/vcard` — anonymous vCard download, only for live public profiles

### Wiki-links & note graph
- Type `[[` in any `RichTextEditor` to autocomplete-link notes; inserts `<a href="/notes/{guid}">`.
- `NotesService` parses those hrefs on save and creates `LinkedNote` rows **additively** (never deletes — link removal stays explicit via NoteDetails chips).
- `/notes/graph` renders Cytoscape (CDN) via `js/notes-graph.js`.
- `/notes/review` is the SM-2 spaced-repetition queue (`IReviewService.GetDueAsync`), not flashcard-flagged notes: each `Note` has a `ReviewRecord` (`EaseFactor`, `IntervalDays`, `Repetitions`, `NextDueDate`); rating a card 1-5 via `RecordReviewAsync` recomputes the SM-2 schedule. `GetDashboardAsync` feeds a due-today + per-category confidence dashboard.
- `/notes?newForApp={appId}` opens the create modal pre-linked to that application.
- `/notes?draft=1` opens the create modal prefilled from `ConceptDraftService` (title/summary/body set by another page's "Save as Concept" / promote flow, then cleared after use); if `newForApp` is also present it wins (checked first in `NoteDashboard.OnInitializedAsync`).

### Gemini content assistant (second AI surface)
- `IContentAssistant` (impl `GeminiContentAssistant`) is a separate AI surface from the Claude-backed `IAiService` above — used for note-body generation, article summarization, and quick-ask. Key: `Gemini:ApiKey` config / `GEMINI_API_KEY` env. Every call site gates on `Assistant.IsConfigured` (hides buttons/UI, same pattern as `IAiService`).
- `/ai-settings` — per-user `AiSettings` (via `IAiSettingsService`) consumed by all `IContentAssistant` calls.
- `/articles/import` — paste a URL/text, `SmartReader` extracts article content, `IContentAssistant.SummarizeArticleAsync` produces a note draft.
- `/digest` — reads ingested feed items for a digest view.
- `FeedIngestionService` — hosted background service; polls RSS/Atom sources from the `Feeds` config section (`PollHours`, `MaxItemsPerSourcePerPoll`, `Sources[]`).
- Quick-ask panel (`Components/Shared/QuickAskPanel.razor`) — floating session-only Q&A widget (`IContentAssistant.AnswerQuickQuestionAsync`), answers sanitized via `NotesService.Sanitize` before render; "Save as Concept" routes through `ConceptDraftService` to `/notes?draft=1`.
- **AngleSharp version conflict**: `HtmlSanitizer` pins AngleSharp 0.17, `SmartReader` pulls AngleSharp 1.4 — CSS-property sanitization crosses into `AngleSharp.Css`. Covered by a tripwire test in `NotesServiceTests` (inline `style` survives, `<script>`/`onerror` stripped); if that test starts failing after a package bump, check for an AngleSharp version mismatch first.

### Tests
`JobApplicationManager.Tests` (xUnit): run `dotnet test JobApplicationManager.Tests`. DB tests use in-memory SQLite; a seeded `AspNetUsers` row is required (FK on `UserId`).

---

## Common Gotchas

1. **Silent button failures** — always check `@rendermode InteractiveServer` is present.
2. **Note linking deletes** — use `INotesService.DeleteAsync`; direct `DbContext.Remove` throws on the target-side FK.
3. **QuestPDF license** — Community License is set in `Startup.cs`; do not remove.
4. **DB connection** — `"DefaultConnection"` connection string or falls back to `"jobapps.db"` in the working directory.
5. **DateTime convention** — store UTC (`CreatedAt`, etc.), display with `.ToLocalTime()`. Exception: `ScheduledEvent.ScheduledFor` is local wall-clock time (datetime-local input).
6. **AI features** — hidden unless an API key is configured; never assume `IAiService` works without checking `IsConfigured`.
7. **Login/Register pages** — must stay static SSR; adding `@rendermode InteractiveServer` breaks cookie sign-in.

---

## Running the App

```bash
dotnet run --project JobApplicationManager
```

Migrations are applied automatically on startup (or run `dotnet ef database update` manually).
App runs at http://localhost:5272 (profile `http`).
