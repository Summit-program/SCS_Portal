
//Test database connection on startup

using Microsoft.EntityFrameworkCore;
using SCS_Portal.Constants;
using SCS_Portal.Data;
using SCS_Portal.Extensions;
using SCS_Portal.Filters;
using SCS_Portal.Services.BudgetControl;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddMemoryCache();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromDays(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
builder.Services.AddDbContext<ApplicationDBContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("TigerE-HR")));

// Configure PostgreSQL connection
builder.Services.AddDbContext<S1DigitalizeDBContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("S1Digitalize")));

builder.Services.AddProjectServices(builder.Configuration);
builder.Services.AddScoped<ApiKeyAuthFilter>();
builder.Services.AddHttpClient("Odoo", c =>
{
    c.Timeout = TimeSpan.FromMinutes(2);
});

builder.Services.AddAuthentication("SCSPortalAuth")
    .AddCookie("SCSPortalAuth", options =>
    {
        options.LoginPath = "/Home/Login";
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
        options.SlidingExpiration = true;
        options.Cookie.Name = "SCSPortalAuth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
    });

builder.Services.AddHttpClient<ICommentAiService, CommentAiService>(c =>
{
    c.Timeout = TimeSpan.FromSeconds(30);
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseSession();

app.Use(async (context, next) =>
{
    var empId = context.Session.GetString(SessionKeys.EmployeeId);

    if (string.IsNullOrEmpty(empId) &&
        context.Request.Cookies.TryGetValue(SessionKeys.EmployeeId, out var cookieEmpId))
    {
        context.Session.SetString(SessionKeys.EmployeeId, cookieEmpId);
    }

    await next();
});

//app.UseHttpsRedirection();
//app.UseStaticFiles(new StaticFileOptions
//{
//    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(@"D:\S1_Images"),
//    RequestPath = "/Images"
//});

app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Login}/{id?}");


app.Run();
