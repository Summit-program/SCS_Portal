using SCS_Portal.Services.CarBooking;
using SCS_Portal.Services.Home;
using SCS_Portal.Services.CarReport;
using SCS_Portal.Services.Dashboard;
using SCS_Portal.Services.MeetingRoomBooking;
using SCS_Portal.Services.ScrapRecorder;
using SCS_Portal.Services.ServiceInterfaces;
using SCS_Portal.Services.SharedServices;
using SCS_Portal.Services.SysAdmin;
using SCS_Portal.Services.Odoo.Invoice;
using SCS_Portal.Services.Odoo.SaleOrder;
using SCS_Portal.Services.Odoo.InvoiceReport;
using SCS_Portal.Services.Odoo.DailyDeliveryReport;
using SCS_Portal.Services.Odoo.EmployeeSync;
using SCS_Portal.Services.Odoo.Product;
using SCS_Portal.Services.Odoo.Customer;
using SCS_Portal.Services.StockCount.StockCountFG;
using SCS_Portal.Services.StockCount.StockCountWip;
using SCS_Portal.Services.RPA_CS;
using SCS_Portal.Services.BudgetControl.CommentAi;
using SCS_Portal.Services.BudgetControl.Executive;
using SCS_Portal.Services.BudgetControl.Expenses;
using SCS_Portal.Services.BudgetControl.Gl;
using SCS_Portal.Services.BudgetControl.GlAccount;
using SCS_Portal.Services.BudgetControl.Ot;
using SCS_Portal.Services.BudgetControl.PdPlan;
using SCS_Portal.Services.BudgetControl.History;
using SCS_Portal.Services.BudgetControl.DeptScope;
using SCS_Portal.Services.DummyTracking;
using SCS_Portal.Services.PMCheckSheet;
using SCS_Portal.Services.Notification;
using SCS_Portal.Services.Notification.Manage;
using SCS_Portal.Services.VisitorRequest;
using SCS_Portal.Services.VisitorRequest.Digest;
using SCS_Portal.Services.Dropdown;

namespace SCS_Portal.Extensions
{
    public static class ServiceExtensions
    {
        public static void AddProjectServices(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddScoped<IHomeService, HomeService>();
            services.AddScoped<ICarReportService, CarReportService>();
            services.AddScoped<IMeetingRoomBookingService, MeetingRoomBookingService>();
            services.AddScoped<ICarBookingService, CarBookingService>();
            services.AddScoped<IDataTableService, DataTableService>();
            services.AddScoped<IEmployeeLookupService, EmployeeLookupService>();
            services.AddScoped<IHolidayService, HolidayService>();
            services.AddScoped<INotificationService, NotificationService>();
            services.AddScoped<IDashboardService, DashboardService>();
            services.AddScoped<IScrapRecorderService, ScrapRecorderService>();
            services.AddScoped<ISysAdminService, SysAdminService>();
            services.AddScoped<IInvoiceService, InvoiceService>();
            services.AddScoped<ISaleOrderService, SaleOrderService>();
            services.AddScoped<IProductService, ProductService>();
            services.AddScoped<IProductTemplateService, ProductTemplateService>();
            services.AddScoped<ICustomerService, CustomerService>();
            services.AddScoped<IInvoiceReportService, InvoiceReportService>();
            services.AddScoped<IDailyDeliveryReportService, DailyDeliveryReportService>();
            services.AddScoped<IEmployeeSyncService, EmployeeSyncService>();
            services.AddScoped<IStockCountFGService, StockCountFGService>();
            services.AddScoped<IStockCountWipService, StockCountWipService>();
            services.AddScoped<IRpaCSPromptService, RpaCSPromptService>();
            services.AddScoped<IBudgetHistoryService, BudgetHistoryService>();
            services.AddScoped<IExecutiveSummaryService, ExecutiveSummaryService>();
            services.AddScoped<IBudgetScopeService, BudgetScopeService>();
            services.AddScoped<IExpensesService, ExpensesService>();
            services.AddScoped<IPdPlanService, PdPlanService>();
            services.AddScoped<IOtService, OtService>();
            services.AddScoped<IGlService, GlService>();
            services.AddScoped<IGlAccountService, GlAccountService>();
            services.AddScoped<IDummyTrackingService, DummyTrackingService>();
            services.AddScoped<IPMCheckSheetService, PMCheckSheetService>();

            // Notification logic — one class per controller (data-driven binding, option B).
            // NotificationService resolves notification_controller -> class, notification_action -> method.
            // Auto-registered: any *NotiLogic class in this assembly is picked up (add a class = it just works).
            foreach (var t in typeof(ServiceExtensions).Assembly.GetTypes()
                         .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(INotiLogic).IsAssignableFrom(t)))
                services.AddScoped(typeof(INotiLogic), t);

            // Notification admin CRUD (manage notifications + responsibles)
            services.AddScoped<INotificationAdminService, NotificationAdminService>();

            // Visitor request (create / approval / gate) + daily LINE digest
            services.AddScoped<IVisitorRequestService, VisitorRequestService>();
            services.AddScoped<ILineService, LineService>();
            services.AddScoped<IDigestService, DigestService>();
            services.Configure<VisitorDigestOptions>(configuration.GetSection("VisitorDigest"));
            services.AddHttpClient("Line", c =>
            {
                c.BaseAddress = new Uri("https://api.line.me");
                c.Timeout = TimeSpan.FromSeconds(30);
            });

            // Generic configurable dropdowns (cascading groups/items)
            services.AddScoped<IDropdownService, DropdownService>();

            // Named client + AddScoped rather than AddHttpClient<TClient, TImplementation>:
            // the typed-client overload registers the service as Transient, and every service
            // in this project is Scoped.
            services.AddScoped<ICommentAiService, CommentAiService>();
            services.AddHttpClient(CommentAiService.AiHttpClientName, c =>
            {
                c.Timeout = TimeSpan.FromSeconds(30);
            });

            // GL account names and group ranges are fetched while Summary / Expenses / GL
            // Management are loading, so they get their own short-leashed client instead of
            // sharing the app-wide "Odoo" one, whose 2-minute timeout exists for the far
            // heavier invoice queries the sync flows run. With this, a slow or sleeping Odoo
            // costs the page ten seconds and it falls back to bare account codes, rather than
            // leaving the user staring at a spinner for minutes.
            services.AddHttpClient(GlAccountService.OdooHttpClientName, c =>
            {
                c.Timeout = TimeSpan.FromSeconds(10);
            });
        }
    }
}
