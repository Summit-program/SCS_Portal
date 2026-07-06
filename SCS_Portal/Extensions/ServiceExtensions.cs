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
using SCS_Portal.Services.Odoo.Product;
using SCS_Portal.Services.Odoo.Customer;
using SCS_Portal.Services.StockCount.StockCountFG;
using SCS_Portal.Services.StockCount.StockCountWip;
using SCS_Portal.Services.RPA_CS;
using SCS_Portal.Services.BudgetControl;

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
            services.AddScoped<IStockCountFGService, StockCountFGService>();
            services.AddScoped<IStockCountWipService, StockCountWipService>();
            services.AddScoped<IRpaCSPromptService, RpaCSPromptService>();
            services.AddScoped<IBudgetControlService, BudgetControlService>();
            services.AddSingleton<IGlAccountService, GlAccountService>();
        }
    }
}
