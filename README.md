# SCS Portal — Developer Guide

Internal web portal for SCS employees. Built with **ASP.NET Core 10 MVC**, server-rendered Razor views, and vanilla JS fetch calls to JSON API endpoints.

---

## Table of Contents

- [Running the App](#running-the-app)
- [Project Structure](#project-structure)
- [Adding a New Module — Step by Step](#adding-a-new-module--step-by-step)
- [Models](#models)
- [Database — EF Core Conventions](#database--ef-core-conventions)
- [Database Scripts](#database-scripts)
- [Services](#services)
- [Controllers](#controllers)
- [API Controllers](#api-controllers)
- [Views & Frontend](#views--frontend)
- [Permission & Menu System](#permission--menu-system)
- [Enums](#enums)
- [Helpers & Tag Helpers](#helpers--tag-helpers)
- [Email](#email)
- [Odoo Integration](#odoo-integration)
- [Configuration Reference](#configuration-reference)

---

## Running the App

```bash
dotnet run --project SCS_Portal/SCS_Portal.csproj
```

- `http://localhost:5028`
- `https://localhost:7162`

Switch the `S1Digitalize` connection string in `appsettings.json` to `S1Digitalize-Dev` for local development.

---

## Project Structure

```
SCS_Portal/
├── Controllers/
│   ├── BaseController.cs         # All MVC controllers inherit this
│   └── Api/                      # JSON-only endpoints (AJAX + n8n)
├── Data/
│   ├── ApplicationDBContext.cs   # TigerE-HR database (read-only HR data)
│   ├── S1DigitalizeDBContext.cs  # App database (partial class, split across DbSets/)
│   ├── DbSets/                   # One file per domain — adds DbSet<> to S1DigitalizeDBContext
│   └── Configurations/           # EF IEntityTypeConfiguration<T> classes, one folder per domain
├── Models/
│   ├── Base/BaseModel.cs         # created_by, created_date, modified_by, modified_date
│   ├── Enums/                    # All C# enums used in models
│   └── <Domain>/                 # Entity models and view models per domain
├── Services/
│   ├── ServiceInterfaces/        # Interfaces only (IXxxService)
│   └── <Domain>/                 # Service implementations
├── Views/
│   └── <Domain>/                 # Razor views — folder name must match controller name
├── Helpers/                      # Tag helpers (DataModal, DataTable, SearchPicker, Excel export)
├── Filters/                      # ApiKeyAuthFilter — protects n8n API endpoints
├── Constants/                    # AppConstants, SessionKeys
└── Extensions/
    └── ServiceExtensions.cs      # All DI registrations in one place
```

---

## Adding a New Module — Step by Step

Use Car Booking as the reference implementation. Follow this order every time:

### 1. Model

Create `SCS_Portal/Models/<Domain>/<ModelName>Model.cs`. Transaction tables inherit `BaseModel`; master/lookup tables may omit it.

```csharp
// Models/WorkOrder/TrnWorkOrderModel.cs
public class TrnWorkOrderModel : BaseModel
{
    [Key]
    public int work_order_id { get; set; }
    public string work_order_title { get; set; } = string.Empty;
    public work_order_status_type work_order_status { get; set; }
    // ...
}
```

**Naming rules:**
- Transaction tables: prefix `Trn` → `TrnWorkOrderModel`
- Master/lookup tables: prefix `Mas` → `MasWorkOrderTypeModel`
- Column names: `snake_case` to match the database columns directly
- Primary key: `[Key]` attribute, named `<table_singular>_id`
- Nullable columns: use `?` (e.g. `string?`, `int?`, `DateTime?`)

### 2. EF Configuration

Create `SCS_Portal/Data/Configurations/<Domain>/<ModelName>Configuration.cs` only when you need non-default mapping (enum-to-string conversion, custom table name, indexes, etc.). Otherwise EF conventions handle it.

```csharp
// Data/Configurations/WorkOrder/TrnWorkOrderConfiguration.cs
public class TrnWorkOrderConfiguration : IEntityTypeConfiguration<TrnWorkOrderModel>
{
    public void Configure(EntityTypeBuilder<TrnWorkOrderModel> builder)
    {
        builder.Property(e => e.work_order_status).HasConversion<string>();
    }
}
```

`S1DigitalizeDBContext` calls `ApplyConfigurationsFromAssembly` automatically — no registration needed.

### 3. Register DbSet

Add to the matching domain file under `SCS_Portal/Data/DbSets/`. Create the file if the domain is new. The class must be `partial class S1DigitalizeDBContext`.

```csharp
// Data/DbSets/WorkOrder.cs
namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<TrnWorkOrderModel> TrnWorkOrder { get; set; }
    }
}
```

### 4. Service Interface

Create the interface **co-located** with the service — `SCS_Portal/Services/WorkOrder/IWorkOrderService.cs`:

```csharp
namespace SCS_Portal.Services.WorkOrder
{
    public interface IWorkOrderService
    {
        Task<(bool success, string message)> CreateAsync(TrnWorkOrderModel req, string employeeId);
        Task<(bool success, string message)> UpdateAsync(TrnWorkOrderModel req, string employeeId);
    }
}
```

> Only put interfaces in `Services/ServiceInterfaces/` if they are truly shared across multiple unrelated domains (like `IDataTableService`).

### 5. Service Implementation

Use a `partial class` split across operation files. The main file holds only the constructor:

```csharp
// Services/WorkOrder/WorkOrderService.cs
public partial class WorkOrderService : IWorkOrderService
{
    private readonly S1DigitalizeDBContext _s1context;
    private readonly IEmployeeLookupService _employeeLookup;

    public WorkOrderService(S1DigitalizeDBContext s1context, IEmployeeLookupService employeeLookup)
    {
        _s1context = s1context;
        _employeeLookup = employeeLookup;
    }
}
```

```csharp
// Services/WorkOrder/Create/CreateWorkOrder.cs
namespace SCS_Portal.Services.WorkOrder
{
    public partial class WorkOrderService
    {
        public async Task<(bool success, string message)> CreateAsync(TrnWorkOrderModel req, string employeeId)
        {
            try
            {
                req.created_by   = await _employeeLookup.GetEmployeeNameAsync(employeeId);
                req.created_date = DateTimeHelper.NowUnspecified;
                _s1context.TrnWorkOrder.Add(req);
                await _s1context.SaveChangesAsync();
                return (true, "Created successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }
    }
}
```

**Rules:**
- Use `_employeeLookup.GetEmployeeNameAsync(employeeId)` — never query Tiger HR directly in a feature service
- Use `DateTimeHelper.NowUnspecified` for all timestamps
- Never inject `ApplicationDBContext` into a feature service — use `IEmployeeLookupService` or `IDataTableService` instead

### 6. Register the Service

Add one line in `SCS_Portal/Extensions/ServiceExtensions.cs`:

```csharp
services.AddScoped<IWorkOrderService, WorkOrderService>();
```

### 7. Controller

Create `SCS_Portal/Controllers/WorkOrderController.cs`. Always inherit `BaseController`.

```csharp
public class WorkOrderController : BaseController
{
    private readonly IWorkOrderService _workOrderService;

    public WorkOrderController(
        ApplicationDBContext tigercontext,
        IConfiguration config,
        S1DigitalizeDBContext s1context,
        IWorkOrderService workOrderService)
        : base(config, tigercontext, s1context)
    {
        _workOrderService = workOrderService;
    }

    public IActionResult Index()
    {
        if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
        return View();
    }
}
```

**Rules:**
- Always call `SetLoginNameInViewData()` as the first line of every page action. It returns `true` if the user is not logged in — redirect immediately when that happens.
- Do not duplicate context fields — `_tigercontext`, `_s1context`, and `_config` already exist on `BaseController`. You can redeclare them locally if you prefer explicit injection, but it is not required.
- Keep actions thin. Move any logic with more than a handful of lines into the service.

### 8. Views

Create `SCS_Portal/Views/WorkOrder/Index.cshtml`. The folder name must match the controller name exactly.

### 9. Add to the Menu (database)

Two rows are needed in the database — one in `MasPermission` and one in `MasMenuItem`.

```sql
-- 1. Register the permission code
INSERT INTO MasPermission (permission_code, permission_name, menu_module_label, permission_isactive, created_by, created_date)
VALUES ('WorkOrder.View', 'View Work Orders', 'Work Order', 1, 'admin', GETDATE());

-- 2. Add the menu item (menu_module_id must match an existing module row)
INSERT INTO MasMenuItem (menu_module_id, menu_item_permission_code, menu_item_label,
    menu_item_controller, menu_item_view, menu_item_sort_order, menu_item_icon, created_by, created_date)
VALUES (3, 'WorkOrder.View', 'Work Orders', 'WorkOrder', 'Index', 10, 'bi bi-clipboard', 'admin', GETDATE());
```

Then assign the permission to a role in `MasRolePermission`, or grant it to a specific person in `MasPersonPermission`.

**How the link works:** `menu_item_controller` = the controller name without "Controller", `menu_item_view` = the action method name. These must match exactly — this is how `OnActionExecuting` in `BaseController` enforces access.

---

## Models

### BaseModel

All transaction models inherit `BaseModel`:

```csharp
public abstract class BaseModel
{
    public string? created_by { get; set; }
    public DateTime created_date { get; set; }
    public string? modified_by { get; set; }
    public DateTime? modified_date { get; set; }
}
```

Always populate `created_by` with the employee ID from the session (`HttpContext.Session.GetString(SessionKeys.EmployeeId)`) and `created_date` with `DateTime.Now` before saving.

### View Models

View models (not stored in DB) go in the same `Models/<Domain>/` folder. No naming convention enforced — use a `VM` suffix to distinguish them from entity models (e.g. `WorkOrderVM`).

---

## Database — EF Core Conventions

**Two contexts:**

| Context | Connection | Use |
|---|---|---|
| `ApplicationDBContext` | `TigerE-HR` | HR data (employees, departments, positions). **Read-only — never write to this DB.** |
| `S1DigitalizeDBContext` | `S1Digitalize` | Everything the portal owns. |

**S1DigitalizeDBContext is a partial class.** It is split across files in `Data/DbSets/` — one file per domain. Never put `DbSet<>` declarations directly in `S1DigitalizeDBContext.cs`.

**NoTracking:** `ApplicationDBContext` has `QueryTrackingBehavior.NoTracking` set globally. For `S1DigitalizeDBContext`, add `.AsNoTracking()` on read-only queries explicitly.

**Enum columns** stored as strings need a configuration class with `HasConversion<string>()`. Without it, EF stores the integer value.

---

## Database Scripts

There are **no EF Migrations** in this project and nothing in code calls `EnsureCreated()` or
`Database.Migrate()`. Schema is created by running T-SQL by hand in SSMS, and the scripts are
kept **outside the repository on purpose** — `.gitignore` excludes `SCS_Portal/Data/Sql/`, and no
`.sql` file is tracked anywhere here.

Ask the module owner for the scripts before deploying a module to a new database. The Budget
Control set, for example, lives in `Work/BudgetControl/File SQL/` and runs in this order:

| # | File | What it does |
|---|---|---|
| 1 | `01_create_budgetcontrol_tables.sql` | DDL for all Budget Control tables — required |
| 2 | `02_seed_pdplan_worksheet.sql` | Sale & PD Plan worksheet rows |
| 3 | `03_seed_gl_dept_mapping.sql` | `MasMapGlDept` — skip it and every Expense page renders empty |
| 4 | `04_menu_and_permission.sql` | Menu module, permissions, menu items — required, or the menu never appears |

Conventions these scripts follow, and that a new set should too:

- **Idempotent per row** (`IF NOT EXISTS` / `WHERE NOT EXISTS`), never per table — a re-run skips
  rows that already exist instead of overwriting values edited from the web UI.
- **No `USE` statement** — the database name differs per machine; pick it in SSMS first.
- **UTF-8 without BOM.** Running one through `sqlcmd` needs `-f i:65001`, or Thai text is read as
  ANSI and the insert fails with "String or binary data would be truncated":

  ```
  sqlcmd -S "(localdb)\MSSQLLocalDB" -d "<database>" -f i:65001 -i 01_create_budgetcontrol_tables.sql
  ```

  In SSMS nothing extra is needed.
- **`SET QUOTED_IDENTIFIER ON`** at the top — SSMS sets it, `sqlcmd` does not, and a filtered
  index cannot be created without it.

---

## Services

All services are registered as `Scoped` in `Extensions/ServiceExtensions.cs`.

### Two kinds of interfaces

| Kind | Location | Rule |
|---|---|---|
| Shared / cross-domain | `Services/ServiceInterfaces/` | `IDataTableService`, `IEmployeeLookupService`, `INotificationService` |
| Feature-specific | `Services/<Domain>/<Feature>/IXxxService.cs` | Co-located with the implementation — **not** in `ServiceInterfaces/` |

### One file per operation — `partial class`

For any non-trivial service, split the implementation across operation files. The main service file holds only the constructor and private helpers:

```
Services/StockCount/StockCountFG/
├── IStockCountFGService.cs         ← interface lives here
├── StockCountFGService.cs          ← partial class: constructor + private helpers
├── Query/
│   ├── GetDatatable.cs             ← params DTO, row DTO, response DTO + method
│   └── GetOdooProduct.cs
├── Create/
│   └── CreateStockCount.cs
├── Update/
│   └── UpdateStockCount.cs
└── Import/
    ├── PreviewImport.cs            ← PreviewImportRow DTO lives here
    └── ConfirmImport.cs
```

Each file is `public partial class XxxService` in the same namespace. DTOs and request classes are defined in the same file as the operation that uses them.

### Return types

| Operation type | Return type |
|---|---|
| Create / Update / Delete | `Task<(bool success, string message)>` |
| Datatable query | Typed `XxxDatatableResponse` class |
| Import preview | `Task<(bool success, List<PreviewImportRow>? rows, string message)>` |

Never return `object?` or anonymous types from service methods.

### Shared services — never re-implement

| Service | Method | Purpose |
|---|---|---|
| `IEmployeeLookupService` | `GetEmployeeNameAsync(personCode)` | Tiger HR name lookup — inject this, don't copy-paste |
| `IEmployeeLookupService` | `GetDeptMap()` | Cached `Dictionary<fullName, deptName>` from Tiger HR, 1-hour expiry |
| `IDataTableService` | `Query(query, page, pageSize, sortCol, sortDir)` | Pagination + sorting on any `IQueryable<T>` |

### Cache keys

Always use `AppConstants.CacheKeys.*` — never bare string literals:

```csharp
_cache.GetOrCreate(AppConstants.CacheKeys.TigerHRDeptMap, entry => { ... });
```

### Registering

```csharp
// Extensions/ServiceExtensions.cs
services.AddScoped<IStockCountFGService, StockCountFGService>();
```

---

## Controllers

### BaseController

Every MVC controller extends `BaseController`. It provides:

| Member | What it does |
|---|---|
| `_tigercontext` | HR database context |
| `_s1context` | App database context |
| `_config` | `IConfiguration` (appsettings) |
| `SetLoginNameInViewData()` | Loads the logged-in user, sets `ViewData["name_en"]`, `ViewData["dept"]`, etc., builds the sidebar. Returns `true` if not logged in. |
| `HasPermission(code)` | Returns `true` if the current user has the given permission code. Use this in page actions to conditionally expose features. |
| `SendEmail(...)` | Sends an HTML email via SMTP using settings from `appsettings.json`. |
| `NotificationService` | Lazy-resolved `INotificationService` for sidebar badge counts. |

### OnActionExecuting

`BaseController.OnActionExecuting` runs before every action and automatically enforces menu-level permission checking. You do **not** need to add `[Authorize]` or check permissions manually for standard page actions — just make sure the route is registered in `MasMenuItem`.

---

## API Controllers

API controllers live in `Controllers/Api/` and serve JSON to:
- Frontend JavaScript (datatable pagination, lookups)
- External automation (n8n workflows via API key)

**What belongs in an API controller:** datatable queries and external lookups (Odoo, etc.) only. CRUD actions (`Create`, `Update`, `Delete`) stay in the MVC controller with `[ValidateAntiForgeryToken]`.

**API controllers are thin** — all logic lives in the service:

```csharp
[Route("api/stockcount")]
[ApiController]
public class StockCountFGApiController : BaseController
{
    private readonly IStockCountFGService _service;

    public StockCountFGApiController(..., IStockCountFGService service) : base(...)
        => _service = service;

    [HttpGet("datatable")]
    public IActionResult Datatable([FromQuery] StockCountFGDatatableParams p)
        => Json(_service.GetDatatable(p));

    [HttpGet("odoo-product")]
    public async Task<IActionResult> GetOdooProduct(string code)
    {
        var (success, partName, message) = await _service.GetOdooProductAsync(code);
        if (success) return Json(new { success = true, part_name = partName });
        return Json(new { success = false, message });
    }
}
```

**Datatable params** use `[FromQuery]` with a typed params class (defined in `Services/<Domain>/Query/GetDatatable.cs`). No loose individual query parameters.

**Response format:** always `{ success: true/false, ... }`.

**For n8n endpoints**, add `[ServiceFilter(typeof(ApiKeyAuthFilter))]` at the class level. The caller must send `X-Api-Key: <appsettings ApiKeys:N8n>`.

**Session auth** still applies to API controllers (they inherit `BaseController`).

---

## Views & Frontend

### Layout

Views use the shared layout in `Views/Shared/_Layout.cshtml`. The sidebar is injected by `BaseController.BuildSidebar()` into `ViewData["SidebarMenu"]` — it is rendered automatically.

### AJAX Pattern

No JS framework. The standard pattern is a fetch call from the view to an `Api/` controller:

```javascript
// In the .cshtml view
const response = await fetch('/api/work-order/list?status=open');
const json = await response.json();
if (json.success) {
    // render json.data
}
```

### Page JavaScript — Namespace Object Pattern

Non-trivial page scripts are written as a **single namespace object** named after the view, instead of loose top-level functions and `let` globals. This keeps state and behavior grouped, avoids polluting the global scope, and makes the script easy to scan. See `Views/MeetingRoomBooking/ManageApproval.cshtml` and `Views/Odoo/DailyDeliveryReport.cshtml` for reference.

**Structure:**

```javascript
const FeatureName = {
    state: { rows: [], reportDate: '' },        // all mutable page state lives here

    util: {                                     // pure helpers (esc, num, date, ...)
        esc(s) { /* ... */ },
        num(d) { /* ... */ }
    },

    render: {                                   // DOM/HTML building
        rowHtml(r) { return `<tr>...</tr>`; },
        table(rows) { /* writes to the DOM */ }
    },

    report: {                                   // actions / data fetching
        load: async function (btn) { /* fetch + render */ },
        clear: function () { this.load(); },
        export: async function (btn) { /* ... */ }
    },

    init: function () { /* defaults, event listeners, initial state */ }
};

// Thin global wrappers for inline onclick handlers in the markup
function loadReport(btn) { FeatureName.report.load(btn); }
function clearFilters() { FeatureName.report.clear(); }

document.addEventListener('DOMContentLoaded', () => FeatureName.init());
```

**Rules:**
- One object per view, named after the feature (PascalCase). All page state goes in `state` — no loose `let` globals.
- Group methods into sub-objects by role: `util` (pure), `render` (DOM), and an actions group (`report`, `actions`, …). Add an `init()` and call it once on `DOMContentLoaded`.
- Reference siblings by full path (`FeatureName.util.esc`) so methods work when passed as callbacks (e.g. `rows.map(FeatureName.render.rowHtml)`); use `this` only for same-sub-object calls.
- Inline `onclick="..."` handlers in the markup call **thin global wrapper functions** that delegate to the object — the object itself stays out of the global scope.

### Tag Helpers

Custom tag helpers in `Helpers/` reduce boilerplate in views:

| Tag Helper | Usage |
|---|---|
| `<data-modal id="..." title="..." size="modal-lg">` | Renders a Bootstrap modal with header/footer/close button |
| `<data-table ...>` | Renders a table wired to an API endpoint |
| `<search-picker ...>` | Employee search/autocomplete input |

### ViewData from BaseController

`SetLoginNameInViewData()` sets these before the view renders:

| Key | Value |
|---|---|
| `ViewData["name_en"]` | Employee full name |
| `ViewData["employee_id"]` | Employee code (PersonCode) |
| `ViewData["dept"]` | Department name |
| `ViewData["profile_pic"]` | Base64 profile photo (if exists) |
| `ViewBag.employee_id` | Same as above, for JS access |

Notification counts are in `ViewBag` (e.g. `ViewBag.carNoti`, `ViewBag.scrapPendingNoti`) — check `BaseController.SetNotification()` for the full list.

### Checking Permissions in Views

```razor
@if (ViewBag.CanSomething == true)
{
    <button>Admin Action</button>
}
```

Set the ViewBag in the controller action:
```csharp
ViewBag.CanSomething = HasPermission("WorkOrder.AdminAction");
```

---

## Permission & Menu System

### How Permissions Are Resolved

On every request, `BaseController` builds two sets lazily from 4 DB queries:
- `AllowedPerms` — union of all role permissions + individual grants
- `DeniedPerms` — individual denials that override roles

A user has a permission if `AllowedPerms.Contains(code) && !DeniedPerms.Contains(code)`.

### Role IDs (seeded, do not change)

| ID | Role | Derived from |
|---|---|---|
| 1 | Admin | Manual assignment in `MasAuthorize` |
| 2 | GA | Department = "General Administration" |
| 3 | Approver | Exists in `TAM_ApproveGroup` |
| 4 | Scrap Checker | Position = Leader / Supervisor / Manager |

### Adding a New Permission

1. Insert into `MasPermission` with a unique `permission_code` (format: `Module.Action`, e.g. `WorkOrder.Approve`)
2. Assign to roles via `MasRolePermission` or to specific people via `MasPersonPermission`
3. Insert into `MasMenuItem` referencing that `permission_code`
4. Check it in the controller with `HasPermission("WorkOrder.Approve")`

### Blocking a Menu Item for a Person

Insert into `MasPersonPermission` with `is_allowed = false` and `permission_code = "item:<menu_item_id>"`. This hides the sidebar link and blocks direct URL access.

---

## Enums

Enums live in `Models/Enums/`. Use `snake_case` for enum names and values to match the stored string in the database.

```csharp
// Models/Enums/work_order_status_type.cs
public enum work_order_status_type
{
    open,
    in_progress,
    closed,
    canceled
}
```

Register the conversion in an EF configuration class so EF stores the name, not the integer:

```csharp
builder.Property(e => e.work_order_status).HasConversion<string>();
```

---

## Helpers & Tag Helpers

Tag helpers are registered in `_ViewImports.cshtml` with `@addTagHelper *, SCS_Portal` — no extra step needed to use them in views.

`ExcelExportHelper` and `ExportToExcel` in `Helpers/` provide utilities for generating `.xlsx` files using ClosedXML. Use these for any Excel export feature rather than writing raw ClosedXML code in controllers.

---

## Email

`BaseController.SendEmail()` sends a branded HTML email. Call it from any controller:

```csharp
SendEmail(
    dear: "John Doe",
    email: "john@example.com",
    cc: "",
    subject: "Your request has been approved",
    content: "Your work order #123 has been approved.",
    systemName: "Work Order System"
);
```

SMTP settings come from `appsettings.json` under `EmailSettings`. The method is synchronous — run it on a background thread or fire-and-forget if latency matters.

---

## Odoo Integration

Odoo is accessed via its JSON-RPC API. The `OdooRpcClient` in `Services/Odoo/OdooRpcClient.cs` handles authentication and requests.

### Adding a New Odoo Service

1. Create the interface in `Services/ServiceInterfaces/`
2. Create the service in `Services/Odoo/<Feature>/`
3. Inject `IHttpClientFactory` and use the named `"Odoo"` client
4. Register in `ServiceExtensions.cs`

```csharp
public class MyOdooService : IMyOdooService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;

    public MyOdooService(IHttpClientFactory factory, IConfiguration config)
    {
        _httpClientFactory = factory;
        _config = config;
    }

    public async Task<List<MyData>> FetchAsync()
    {
        var client = _httpClientFactory.CreateClient("Odoo");
        var rpc = new OdooRpcClient(client, _config["Odoo:BaseUrl"]!);
        await rpc.AuthenticateAsync(_config["Odoo:Db"]!, _config["Odoo:Username"]!, _config["Odoo:Password"]!);

        var result = await rpc.SearchReadAsync(
            "sale.order",
            new object?[] { new object?[] { "state", "=", "sale" } },
            new[] { "name", "date_order", "partner_id" }
        );
        // parse result ...
    }
}
```

### Date/Time Rules

Odoo stores all dates in UTC. The server is in UTC+7 (Bangkok). Use the helpers on `OdooRpcClient`:

| Helper | Use |
|---|---|
| `OdooRpcClient.Date(string s)` | Converts Odoo UTC datetime string → `yyyy-MM-dd` in UTC+7 |
| `OdooRpcClient.UtcStart(localDate)` | Converts local `yyyy-MM-dd` → UTC datetime string for Odoo domain filters |
| `OdooRpcClient.UtcEnd(localDate)` | Same, for the end of day |
| `OdooRpcClient.StripOdooRef(name)` | Strips `[REF] ` prefix from Odoo many2one display names |

---

## Configuration Reference

`appsettings.json` keys used in code:

| Key | Used by |
|---|---|
| `ConnectionStrings:TigerE-HR` | `ApplicationDBContext` |
| `ConnectionStrings:S1Digitalize` | `S1DigitalizeDBContext` |
| `Odoo:BaseUrl` | `OdooRpcClient` |
| `Odoo:Db` | `OdooRpcClient.AuthenticateAsync` |
| `Odoo:Username` | `OdooRpcClient.AuthenticateAsync` |
| `Odoo:Password` | `OdooRpcClient.AuthenticateAsync` |
| `EmailSettings:SmtpHost` | `BaseController.SendEmail` |
| `EmailSettings:SmtpPort` | `BaseController.SendEmail` |
| `EmailSettings:SmtpUsername` | `BaseController.SendEmail` |
| `EmailSettings:SmtpPassword` | `BaseController.SendEmail` |
| `EmailSettings:FromEmail` | `BaseController.SendEmail` |
| `ApiKeys:N8n` | `ApiKeyAuthFilter` |