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
using SCS_Portal.Services.DummyTracking;
using SCS_Portal.Services.PMCheckSheet;
using SCS_Portal.Services.Notification;
using SCS_Portal.Services.Notification.CarBooking;
using SCS_Portal.Services.Notification.MeetingRoomBooking;
using SCS_Portal.Services.Notification.ScrapRecorder;
using SCS_Portal.Services.Notification.DummyTracking;
using SCS_Portal.Services.Notification.PMCheckSheet;
using SCS_Portal.Services.Notification.Manage;

namespace SCS_Portal.Extensions
{
    public static class ServiceExtensions
    {
        public static void AddProjectServices(this IServiceCollection services)
        {
            services.AddScoped<IHomeService, HomeService>();
            services.AddScoped<ICarReportService, CarReportService>();
            services.AddScoped<IMeetingRoomBookingService, MeetingRoomBookingService>();
            services.AddScoped<ICarBookingService, CarBookingService>();
            services.AddScoped<IDataTableService, DataTableService>();
            services.AddScoped<IEmployeeLookupService, EmployeeLookupService>();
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
            services.AddScoped<IDummyTrackingService, DummyTrackingService>();
            services.AddScoped<IPMCheckSheetService, PMCheckSheetService>();

            // Notification logic — one class per controller (data-driven binding, option B).
            // NotificationService resolves notification_controller -> class, notification_action -> method.
            services.AddScoped<INotiLogic, CarBookingNotiLogic>();
            services.AddScoped<INotiLogic, MeetingRoomBookingNotiLogic>();
            services.AddScoped<INotiLogic, ScrapRecorderNotiLogic>();
            services.AddScoped<INotiLogic, DummyTrackingNotiLogic>();
            services.AddScoped<INotiLogic, PMCheckSheetNotiLogic>();

            // Notification admin CRUD (manage notifications + responsibles)
            services.AddScoped<INotificationAdminService, NotificationAdminService>();
        }
    }
}
