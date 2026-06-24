# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Guidelines

- If unsure about a requirement or intended behavior, ask for clarification instead of guessing.
- Always show the implementation flow first before writing any code, and wait for confirmation before proceeding.

## Commands

```bash
# Run the app (development)
dotnet run --project SCS_Portal/SCS_Portal.csproj

# Build only
dotnet build SCS_Portal/SCS_Portal.csproj

# Run on specific URL
dotnet run --project SCS_Portal/SCS_Portal.csproj --launch-profile https
```

Local URLs: `http://localhost:5028` / `https://localhost:7162`

No test project exists in this repository.

## Architecture Overview

ASP.NET Core 10 MVC application (**.NET 10**, `net10.0`) targeting internal company use. No JavaScript framework — server-rendered Razor views with vanilla JS/fetch calls to API controllers.

### Two Database Contexts

| Context | Connection String Key | Purpose |
|---|---|---|
| `ApplicationDBContext` | `TigerE-HR` | Read-only HR data (employees, departments, positions) from legacy Tiger E-HR system |
| `S1DigitalizeDBContext` | `S1Digitalize` / `S1Digitalize-Dev` | All app-owned data: bookings, permissions, menus, scrap records, etc. |

Both use SQL Server. `S1DigitalizeDBContext` is a `partial class` split across files in `Data/DbSets/` — each domain adds its own `DbSet<>` properties there. Entity configurations live in `Data/Configurations/` and are applied via `ApplyConfigurationsFromAssembly`.

### Authentication & Authorization

- Cookie auth scheme: `SCSPortalAuth` (30-day sliding expiration). Login at `/Home/Login`.
- Session key `employee_id` (see `SessionKeys.EmployeeId`) holds the logged-in person code. A middleware in `Program.cs` restores the session from cookie if the session is empty.
- Permission system lives in `BaseController.EnsurePermsLoaded()` — called lazily on first access. It performs 4 DB queries to build two `HashSet<string>`: `AllowedPerms` and `DeniedPerms`:
  1. Tiger: fetch `PersonID`, derive role flags (IsGA, IsApprover, IsScrapChecker) from dept/position/approvegroup
  2. S1: fetch explicit `role_id` from `MasAuthorize`
  3. S1: load all `MasRolePermission` rows for all applicable role IDs
  4. S1: load `MasPersonPermission` overrides (grants and denies, including `item:X` menu blocks)
- `HasPermission(code)` → allowed if in `AllowedPerms` AND not in `DeniedPerms`.
- `OnActionExecuting` in `BaseController` enforces this automatically for every non-Home controller action by looking up `MasMenuItem` by controller+action name.

### Menu & Sidebar

The sidebar is database-driven. `MasMenuModule` → `MasMenuItem` defines modules and their items. Each item has a `menu_item_permission_code` and `menu_item_controller`/`menu_item_view` that match the MVC route. `BuildSidebar()` in `BaseController` filters items by permission and assembles `ViewData["SidebarMenu"]`.

### Controller Pattern

All feature controllers inherit `BaseController`, which provides:
- `_tigercontext` (HR DB)
- `_s1context` (App DB)
- `_config` (appsettings)
- `SetLoginNameInViewData()` — call at the top of every page action; returns `true` if the user is not logged in (redirect to Login in that case)
- `SendEmail()` — SMTP via settings in `EmailSettings`
- `NotificationService` — lazy-resolved via DI

API controllers live in `Controllers/Api/` and are protected by `ApiKeyAuthFilter` (`X-Api-Key: <ApiKeys:N8n>` header).

### Service Layer

All services are registered in `Extensions/ServiceExtensions.cs` as `Scoped`.

**Two types of interfaces:**
- `Services/ServiceInterfaces/` — shared across multiple domains (e.g. `IDataTableService`, `IEmployeeLookupService`, `INotificationService`). Never put feature-specific interfaces here.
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

**Shared services to inject — never re-implement:**
- `IEmployeeLookupService.GetEmployeeNameAsync(personCode)` — get full name from Tiger HR by person code
- `IEmployeeLookupService.GetDeptMap()` — cached `Dictionary<name, deptName>` from Tiger HR (1-hour expiry)
- `IDataTableService.Query(...)` — pagination + sorting

**Cache keys:** always use `AppConstants.CacheKeys.*` constants — never bare string literals.

**Datatable pattern — pick by data kind:**
- **Transaction data → server-side `<datatable-server>`.** The `GetDatatable` service method owns all filter logic and projection; the API/MVC datatable action is a one-liner: `Json(_service.GetDatatable(p))`. Params and response types live in `Query/GetDatatable.cs`. Use for high-volume / growing tables (bookings, scrap, sale orders, etc.). Reference: `Views/RPACS/RpaCSPrompt.cshtml`.
- **Master data → client-side `<datatable>`.** The page action passes the full list as `@model IEnumerable<TModel>` (service exposes `List<TModel> GetAll()`), rows render server-side in `<dt-tbody>`, filtering is client-side via `tableId_filter(fn)`, and CRUD does `location.reload()`. Use for small, bounded reference tables (scrap reasons, rooms, cars, equipment). Reference: `Views/ScrapRecorder/ManageScrapReason.cshtml`.

**API controllers vs MVC controllers:**
- `Controllers/Api/` — datatable queries and Odoo lookups only. One-liner per endpoint.
- `Controllers/` — page renders + CRUD actions (`[ValidateAntiForgeryToken]`). Session check at the top, delegate to service, return `Json(new { success, message })`.

**View naming:** page-render actions and their `.cshtml` views are named after the feature, **never `Index`** (e.g. `Report/CarReport`, `RPACS/RpaSO`, `Odoo/DailyDeliveryReport`). The action name must match the view file name so default view resolution works, and it must match `MasMenuItem.menu_item_view` for permission/menu lookup.

**Controllers only route.** No DTO/column/Excel-config blocks in controller bodies — that work lives in the service (e.g. `IDailyDeliveryReportService.ExportAsync()` returns `(byte[] bytes, string fileName)`; the controller just `return File(...)`).

**Page JS — Namespace Object pattern:** non-trivial view scripts are one object literal named after the feature (`const DailyDeliveryReport = { state, util, render, <actions>, init }`), not loose globals. All mutable state lives in `state`; methods are grouped into sub-objects by role (`util` pure helpers, `render` DOM building, an actions group like `report`/`actions`); `init()` runs once on `DOMContentLoaded`. Reference siblings by full path (`Feature.util.esc`) so they survive being passed as callbacks; inline `onclick=`s call thin global wrapper functions that delegate to the object. Reference: `Views/MeetingRoomBooking/ManageApproval.cshtml`, `Views/Odoo/DailyDeliveryReport.cshtml`.

**Return types:**
- Mutating operations: `Task<(bool success, string message)>`
- Query operations: strongly-typed result class — never `object?` or anonymous types from service methods
- Import preview: `Task<(bool success, List<PreviewImportRow>? rows, string message)>`

### Odoo Integration

`OdooRpcClient` in `Services/Odoo/` wraps Odoo's JSON-RPC API (`/web/session/authenticate` + `/web/dataset/call_kw`). Services under `Services/Odoo/` (Invoice, SaleOrder, Product, Customer, InvoiceReport, DailyDeliveryReport) construct an `OdooRpcClient` per request using the `"Odoo"` named `HttpClient`. Odoo credentials and base URL come from `appsettings.json` under the `Odoo` section. All date helpers assume UTC+7 (Bangkok time).

**Odoo field notes:** `sale.order.line.scs_part_product` is a `product.template` Many2one (not `product.product`) — query `product.template` for its `default_code` / `qty_available`. The delivery date lives on `sale.order.line.commitment_date` (the SO-header `commitment_date` is usually empty), so filter SO lines by date directly (see `SaleOrderService` / InvoiceViewer). A SO line `name` is `"[REF] code\ndescription"` — the description is the part after the newline; strip a many2one's `[REF]` prefix with `OdooRpcClient.StripOdooRef`.

### Static Files

Images are also served from `D:\S1_Images` on the host machine, mounted at the `/Images` request path.

### Key NuGet Packages

| Package | Use |
|---|---|
| `ClosedXML` | Excel export |
| `iTextSharp.LGPLv2.Core` | PDF generation |
| `SixLabors.ImageSharp` | Image processing |
| `Npgsql.EntityFrameworkCore.PostgreSQL` | Present in csproj but both contexts currently use SQL Server |
