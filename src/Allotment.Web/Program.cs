using Allotment.Web.Authentication;
using Allotment.Web.Components;
using Allotment.Web.Configuration;
using Allotment.Web.Seasons;

var builder = WebApplication.CreateBuilder(args);

// The vault comes first, so every registration below can read its secrets from configuration.
builder.AddKeyVault();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.AddAllotmentAuthentication();

var connectionString = builder.Configuration.GetConnectionString("Allotment")
    ?? throw new InvalidOperationException("The connection string 'ConnectionStrings:Allotment' is missing. Set it in appsettings.Development.json, in user secrets or in the environment.");

builder.Services.AddAllotmentServices(connectionString, builder.Configuration[$"{AppOptions.SectionName}:{nameof(AppOptions.TimeZone)}"]);
builder.Services.Configure<SeasonOptions>(builder.Configuration.GetSection(SeasonOptions.SectionName));
builder.Services.Configure<AppOptions>(builder.Configuration.GetSection(AppOptions.SectionName));

var demoSection = builder.Configuration.GetSection(DemoOptions.SectionName);
builder.Services.Configure<DemoOptions>(demoSection);

if (demoSection.GetValue<bool>(nameof(DemoOptions.Enabled)))
{
    builder.Services.AddHostedService<DemoBuilder>();
}

// The reference rates are fetched where the setting says so, which the tests and a machine with no network leave off.
if (builder.Configuration.GetValue<bool>("Rates:Enabled"))
{
    builder.Services.AddHostedService<RateFetcher>();
}

var app = builder.Build();

// Outside Development a request that failed ends on the error page, and a browser is told to keep to HTTPS.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();
app.UseCurrentUser();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
app.MapAuthenticationEndpoints();

app.Run();