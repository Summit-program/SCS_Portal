# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Guidelines

- If unsure about a requirement or intended behavior, ask for clarification instead of guessing.
- Always show the implementation flow first before writing any code, and wait for confirmation before proceeding.

## Code Standards

### Service Layer

All services are registered in `Extensions/ServiceExtensions.cs` as `Scoped`.

**Two types of interfaces:**
- `Services/ServiceInterfaces/` — shared across multiple domains. Never put feature-specific interfaces here.
- `Services/<Domain>/<Feature>/IXxxService.cs` — co-located with the implementation for feature-specific services.

**Service structure — one file per operation, `partial class`:**
```
Services/<Domain>/<Feature>/
├── IXxxService.cs          # interface co-located here
├── XxxService.cs           # partial class: constructor + private helpers only
├── Query/
│   ├── GetDatatable.cs     # filtering logic, params DTO, row DTO, response DTO
│   └── GetXxx.cs           # other read operations
├── Create/
│   └── CreateXxx.cs
├── Update/
│   └── UpdateXxx.cs
└── Import/                 # only if the feature has bulk import
    ├── PreviewImport.cs
    └── ConfirmImport.cs
```

Each operation file is a `partial class` in the same namespace. Request/response DTOs are defined in the same file as the operation that uses them.

**Reuse shared services — never re-implement** the cross-domain services exposed under `Services/ServiceInterfaces/` (employee/department lookups, datatable pagination, notifications, etc.). Inject them instead of duplicating their logic.

**Cache keys:** always use `AppConstants.CacheKeys.*` constants — never bare string literals.

**Return types:**
- Mutating operations: `Task<(bool success, string message)>`
- Query operations: strongly-typed result class — never `object?` or anonymous types from service methods
- Import preview: `Task<(bool success, List<PreviewImportRow>? rows, string message)>`

### Datatable pattern — pick by data kind

- **Transaction data → server-side `<datatable-server>`.** The `GetDatatable` service method owns all filter logic and projection; the API/MVC datatable action is a one-liner: `Json(_service.GetDatatable(p))`. Params and response types live in `Query/GetDatatable.cs`. Use for high-volume / growing tables.
- **Master data → client-side `<datatable>`.** The page action passes the full list as `@model IEnumerable<TModel>` (service exposes `List<TModel> GetAll()`), rows render server-side in `<dt-tbody>`, filtering is client-side via `tableId_filter(fn)`, and CRUD does `location.reload()`. Use for small, bounded reference tables.

### Controllers

- **API controllers** (`Controllers/Api/`) — datatable queries and external lookups only. One-liner per endpoint.
- **MVC controllers** (`Controllers/`) — page renders + CRUD actions (`[ValidateAntiForgeryToken]`). Session check at the top, delegate to service, return `Json(new { success, message })`.
- **Controllers only route.** No DTO/column/export-config blocks in controller bodies — that work lives in the service (e.g. an `ExportAsync()` returns `(byte[] bytes, string fileName)`; the controller just `return File(...)`).

### View naming

Page-render actions and their `.cshtml` views are named after the feature, **never `Index`**. The action name must match the view file name so default view resolution works, and it must match the menu/permission lookup key.

### Page JS — Namespace Object pattern

Non-trivial view scripts are one object literal named after the feature (`const Feature = { state, util, render, <actions>, init }`), not loose globals. All mutable state lives in `state`; methods are grouped into sub-objects by role (`util` pure helpers, `render` DOM building, an actions group); `init()` runs once on `DOMContentLoaded`. Reference siblings by full path (`Feature.util.esc`) so they survive being passed as callbacks; inline `onclick=`s call thin global wrapper functions that delegate to the object.

### Notifications & sidebar badges (data-driven — "option B")

Counts are DB-driven, resolved by reflection — **adding a notification is 1 method + 1 DB row, no code wiring**:
- `notification_controller` (e.g. `VisitorRequest`) → class `VisitorRequestNotiLogic` (class name **minus `NotiLogic`**). It is **not** an MVC controller.
- `notification_action` → a `public int Method(NotiContext ctx, IReadOnlyDictionary<string,int> computed)` on that class.
- `notification_code` is the glue: the sidebar shows the count on whichever menu item has `menu_item_notification == notification_code` (the item's own controller/permission are irrelevant to the badge).
- `INotiLogic` classes are **auto-registered** by an assembly scan in `ServiceExtensions` — do **not** add a manual `AddScoped<INotiLogic,…>` line.
- **Module badges auto-sum** their visible child items' counts (`BaseController.BuildSidebar`) — don't create aggregate methods or assign `menu_module_notification` (it's a hidden legacy fallback only).
- **Dispatch** (`/api/notification/dispatch` → `BuildResponsibleEmails`) ignores `permission_code` entirely (system mode); recipients come from `MasNotificationResponsible` / `MasNotificationResponsibleDept`, filtered to **company (`scseira`) emails only**.

### Email

`BaseController.SendEmail(dear, to, cc, subject, content, systemName)` wraps `content` in the shared branded shell `BuildEmailHtml(dear, content)` and sends via SMTP (`EmailSettings:*`). Domain code passes only the inner `content`; never duplicate the shell. Sends are best-effort (`try/catch` + `writeEventLog`) so a mail failure never fails the operation. For a browser preview of an email, return `Content(banner + BuildEmailHtml(...), "text/html; charset=utf-8")` — **`charset=utf-8` is required** or Thai renders as mojibake.

### Config & DI

Config-bound registrations (`Configure<TOptions>`, `AddHttpClient`) live in `ServiceExtensions.AddProjectServices(IConfiguration)`, **not** `Program.cs`. Keep `Program.cs` to the single `AddProjectServices(builder.Configuration)` call.

### Tiger HR data access (`ApplicationDBContext` / `_tigercontext`)

Read-only HR source. Key tables (model name → real table): `PNT_Person`, `PNT_PersonDetail` (`Email`), `PNM_Dept` = `PNM_Cmb2` (`Cmb2ID`/`Cmb2Code`/`Cmb2NameT`), `PNM_Group` = `PNM_Cmb4` (`Cmb4ID`/`Cmb4NameT`), `TAM_ApproveGroup` (`groupcode` → `personid1`). On `PNT_Person`: `deptID` = `Cmb2ID`, `GroupCode` = `Cmb4ID`. **Active employee = `ResignStatus == true && ChkDeletePerson == true`.** Company addresses **contain `scseira`** — filter recipient/count queries by `Email.ToLower().Contains("scseira")`.

### Scheduled jobs

No in-app scheduler/`BackgroundService`. Recurring work is a Windows Task Scheduler `.bat` that `curl`s API endpoints authed with header `X-Api-Key` (`ApiKeyAuthFilter`): notification dispatch, employee sync, and the visitor LINE digest (`/api/visitor-digest/visitor-notify`). `VisitorDigest:RunTime` is only a **logical marker** of that scheduled time (used by `ClassifyTiming` + cancel-notify), not an actual scheduler — keep it in sync with the Task Scheduler time. LINE push is **per-group dry-run** (logs, no send) whenever the token or that group's `GroupId` is empty.

### Build note

`dotnet build` reports `MSB3027`/`MSB3021` (locked `apphost.exe`/`.exe`) when the app is already running — that's **not** a compile error. Check real errors with `... | Select-String "error CS"`.
