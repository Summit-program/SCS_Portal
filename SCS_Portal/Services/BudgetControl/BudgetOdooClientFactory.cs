using SCS_Portal.Services.Odoo;

namespace SCS_Portal.Services.BudgetControl
{
    /// <summary>
    /// Builds the unauthenticated Odoo RPC client the Budget Control sync flows use
    /// (each caller authenticates for itself).
    /// </summary>
    /// <remarks>
    /// Shared by the Expenses actual preview and the PD Plan actual sync — two features that
    /// would otherwise each keep their own copy of the same four lines. Uses the app-wide "Odoo"
    /// HttpClient, not GlAccountService's short-timeout one: these calls run long invoice
    /// queries in the background rather than blocking a page render.
    /// </remarks>
    internal static class BudgetOdooClientFactory
    {
        public static OdooRpcClient Build(IHttpClientFactory httpClientFactory, IConfiguration config)
        {
            var http = httpClientFactory.CreateClient("Odoo");

            // TrimEnd matches what the Odoo module's own services do — OdooRpcClient concatenates
            // "{baseUrl}/web/...", so a trailing slash in config would post to a doubled path.
            var baseUrl = (config["Odoo:BaseUrl"] ?? throw new InvalidOperationException("Odoo:BaseUrl not configured"))
                .TrimEnd('/');

            return new OdooRpcClient(http, baseUrl);
        }
    }
}
