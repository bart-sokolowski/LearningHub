# JobApplicationManager — CLAUDE.md

## Project Overview

Job Application Tracker + Learning Hub built with Blazor Web App (ASP.NET Core 10).

- **Job Tracker**: Track applications with status workflow, timeline updates, charts
- **Learning Hub**: Create notes with categories, cross-link notes, export to PDF

---

## Tech Stack

| Layer | Technology |
|---|---|
| Frontend | Blazor Web App, InteractiveServer render mode |
| Database | SQLite via EF Core 10 |
| PDF Export | QuestPDF 2026.2 (Community License) |
| Charts | Chart.js (CDN) |
| Drag & Drop | SortableJS (CDN) |
| CSS | Custom utility classes (no Tailwind, minimal Bootstrap) |

---

## Project Structure

```
JobApplicationManager/
├── Components/
│   ├── Layout/         # MainLayout, NavMenu, ReconnectModal
│   ├── Pages/          # Error, NotFound
│   └── Shared/         # NoteCard, ToastHost
├── Data/
│   └── ApplicationDbContext.cs
├── Models/
│   ├── JobApplication.cs
│   ├── ApplicationUpdate.cs
│   └── LearningHub/    # Note, Category, LinkedNote
├── Pages/              # All routable Razor pages
├── Services/           # Interfaces + implementations
├── Migrations/         # EF Core migrations
└── wwwroot/
    ├── app.css         # All custom CSS
    └── js/             # chart.js, download.js, timeline-sortable.js
```

---

## Key Conventions

### Blazor Pages
- All interactive pages **must** have `@rendermode InteractiveServer` at the top — omitting it causes all button clicks to fail silently.
- Routes for notes use **plural**: `/notes/{Id:guid}` (not `/note/`).
- Back buttons from NoteDetails go to `/notes`, not `/`.

### CSS Patterns
Custom utility classes in `wwwroot/app.css` using CSS variables (`--primary`, `--gray-*`, etc.).

| Context | Class pattern |
|---|---|
| List pages | `applications-container` > `page-header` > `controls-bar` > `applications-grid` |
| Cards | `application-card` > `card-header` > `card-body` > `card-actions` > `action-btn` |
| Detail/form pages | `form-container` > `form-wrapper` > `details-container` > `content-grid` |
| Modals | `modal-backdrop-custom` > `modal-custom` > `modal-card` (custom, not Bootstrap) |

### Search & Filtering
- Text search: `@bind:event="oninput"` + `@onkeyup` for instant filtering
- Select dropdowns: `@bind:after` to trigger refresh after selection

### Services (all Scoped)
| Interface | Purpose |
|---|---|
| `INotesService` | CRUD for notes + search/filter |
| `ICategoryService` | CRUD for categories |
| `ILinkedNotesService` | Bidirectional note linking |
| `INotesPdfService` | QuestPDF export of notes hierarchy |
| `ToastService` | Event-driven toast notifications |

### Database
- `JobApplication` (int PK) — has many `ApplicationUpdate` (cascade delete)
- `Note` (Guid PK) — belongs to `Category` (restrict delete), has many `LinkedNote`
- `LinkedNote` — `SourceNoteId` (cascade delete), `TargetNoteId` (no action)
- Delete notes via service (not direct EF remove) to handle target-side FK links correctly

---

## Common Gotchas

1. **Silent button failures** — always check `@rendermode InteractiveServer` is present.
2. **Note linking deletes** — use `INotesService.DeleteAsync` which handles the bidirectional FK constraint; direct `DbContext.Remove` will throw.
3. **Cache busting** — `app.css` is loaded with a version query string (e.g., `?v=1.2`); bump when making CSS changes.
4. **QuestPDF license** — Community License is set in `Startup.cs`; do not remove.
5. **DB connection** — uses `"DefaultConnection"` connection string or falls back to `"jobapps.db"` in the working directory.

---

## Running the App

```bash
dotnet run --project JobApplicationManager
```

Migrations are applied automatically on startup (or run `dotnet ef database update` manually).
