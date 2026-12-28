using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.MicrosoftAccount;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Allotment.Web.Authentication;

/// <summary>
/// Sign-in for Allotment: a cookie that carries Allotment's own user, Google and Microsoft as the external providers,
/// and the endpoints that set and clear the cookie, which an interactive component cannot do.
/// </summary>
public static class AuthenticationExtensions
{
    /// <summary>
    /// The welcome page, for a visitor who is not signed in. It also answers at <see cref="SignInPath"/>.
    /// </summary>
    public const string WelcomePath = "/";

    public const string SignInPath = "/sign-in";

    /// <summary>
    /// Where a signed-in user starts.
    /// </summary>
    public const string OverviewPath = "/overview";

    /// <summary>
    /// The names of the external providers, as a user's login stores them and as <c>/auth/sign-in?provider=...</c> takes them.
    /// </summary>
    public const string GoogleProvider = "google";

    public const string MicrosoftProvider = "microsoft";

    // Personal Microsoft accounts only (outlook.com, hotmail.com, live.com): the app registration is for those,
    // and it is refused at the handler's own address, which is for work and school accounts too.
    private const string MicrosoftAuthorizationEndpoint = "https://login.microsoftonline.com/consumers/oauth2/v2.0/authorize";
    private const string MicrosoftTokenEndpoint = "https://login.microsoftonline.com/consumers/oauth2/v2.0/token";

    private static readonly ExternalLogin _developmentLogin = new("development", "local", "Local developer", "developer@localhost", null);

    /// <summary>
    /// Adds the cookie, and Google and Microsoft, each when its client ID and secret are configured. Without them
    /// the app still starts, and only the development sign-in works.
    /// </summary>
    public static void AddAllotmentAuthentication(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var authentication = builder.Services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = "Allotment.Auth";
                options.LoginPath = SignInPath;
                options.AccessDeniedPath = SignInPath;
                options.ReturnUrlParameter = "returnUrl";
                options.ExpireTimeSpan = TimeSpan.FromDays(30);
                options.SlidingExpiration = true;
                options.Events.OnValidatePrincipal = RejectUnknownUserAsync;
            });

        if (GetClient(builder.Configuration, "Google") is var (googleId, googleSecret))
        {
            authentication.AddGoogle(options =>
            {
                UseAllotmentUser(options, GoogleProvider, googleId, googleSecret);
                options.ClaimActions.MapJsonKey(AllotmentPrincipal.AvatarClaimType, "picture");
            });
        }

        // Microsoft gives no address of a picture, so a user who signs in with it has none.
        if (GetClient(builder.Configuration, "Microsoft") is var (microsoftId, microsoftSecret))
        {
            authentication.AddMicrosoftAccount(options =>
            {
                UseAllotmentUser(options, MicrosoftProvider, microsoftId, microsoftSecret);
                options.AuthorizationEndpoint = MicrosoftAuthorizationEndpoint;
                options.TokenEndpoint = MicrosoftTokenEndpoint;
            });
        }

        builder.Services.AddAuthorization();
        builder.Services.AddCascadingAuthenticationState();

        // A circuit's services are a scope of their own: the handler says who they work for as the circuit opens.
        builder.Services.TryAddEnumerable(ServiceDescriptor.Scoped<CircuitHandler, CurrentUserCircuitHandler>());
    }

    /// <summary>
    /// Says to the services of each request who they work for (<see cref="CurrentUser"/>): for a page while it is
    /// prerendered, and for an endpoint. It goes after <c>UseAuthentication</c>, which reads the cookie; a request
    /// that is run again for the error page or the page that is not found passes here again, in its new scope.
    /// </summary>
    public static void UseCurrentUser(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.Use((httpContext, next) =>
        {
            httpContext.RequestServices.GetRequiredService<CurrentUser>().Set(httpContext.User);

            return next(httpContext);
        });
    }

    /// <summary>
    /// Maps <c>/auth/sign-in</c>, which takes the provider's name and means Google without one, <c>/auth/sign-out</c>, <c>/auth/demo</c> while the demo is on and,
    /// in Development only, <c>/auth/dev-sign-in</c>.
    /// </summary>
    public static void MapAuthenticationEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var group = app.MapGroup("/auth");

        group.MapGet("/sign-in", async (string? provider, string? returnUrl, IAuthenticationSchemeProvider schemes) =>
        {
            var scheme = SchemeOf(provider);

            if (await schemes.GetSchemeAsync(scheme) is null)
            {
                return Results.LocalRedirect(SignInError.PathFor(SignInError.NotConfigured));
            }

            var properties = new AuthenticationProperties { RedirectUri = LocalUrlOrOverview(returnUrl), IsPersistent = true };

            return Results.Challenge(properties, [scheme]);
        }).AllowAnonymous();

        group.MapPost("/sign-out", async (HttpContext httpContext, IAntiforgery antiforgery) =>
        {
            if (!await antiforgery.IsRequestValidAsync(httpContext))
            {
                return Results.BadRequest("The sign-out request did not come from Allotment's own page.");
            }

            await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

            return Results.LocalRedirect(WelcomePath);
        }).AllowAnonymous();

        if (app.Services.GetRequiredService<IOptions<DemoOptions>>().Value.Enabled)
        {
            // Signs the visitor in as the one demo user, read only, until the browser closes. It creates nothing,
            // so a crawler or a browser that loads the link ahead of a click does no harm.
            group.MapGet("/demo", async (HttpContext httpContext, DemoService demoService, CancellationToken token) =>
            {
                var user = await demoService.GetUserAsync(token);

                if (user is null) return Results.LocalRedirect(SignInError.PathFor(SignInError.DemoNotReady));

                await httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, AllotmentPrincipal.Create(user, isReadOnly: true));

                return Results.LocalRedirect(OverviewPath);
            }).AllowAnonymous();
        }

        if (app.Environment.IsDevelopment())
        {
            group.MapGet("/dev-sign-in", async (string? returnUrl, HttpContext httpContext, UserService userService, CancellationToken token) =>
            {
                var user = await userService.SignInAsync(_developmentLogin, token);
                var properties = new AuthenticationProperties { IsPersistent = true };
                await httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, AllotmentPrincipal.Create(user), properties);

                return Results.LocalRedirect(LocalUrlOrOverview(returnUrl));
            }).AllowAnonymous();
        }
    }

    /// <summary>
    /// Returns the address when it stays on this site, and the overview otherwise, so a link cannot send a
    /// freshly signed-in user somewhere else. Which addresses stay is the framework's rule, the one
    /// <c>Results.LocalRedirect</c> applies: one stroke first, no second stroke or backslash after it, and no
    /// control character, which a browser drops. The welcome page counts as the overview: it would only send them
    /// on. An address that starts with a tilde is refused too: the framework takes it for the app's root, and
    /// a provider's redirect and a link do not.
    /// </summary>
    public static string LocalUrlOrOverview(string? url) =>
        url is not "/" && url?.StartsWith('~') == false && RedirectHttpResult.IsLocalUrl(url) ? url : OverviewPath;

    /// <summary>
    /// The authentication scheme of a provider by its name; Google's for no name or one that is not known.
    /// </summary>
    public static string SchemeOf(string? provider) =>
        string.Equals(provider, MicrosoftProvider, StringComparison.OrdinalIgnoreCase) ? MicrosoftAccountDefaults.AuthenticationScheme : GoogleDefaults.AuthenticationScheme;

    // A provider is added only with both its client ID and its secret; the secret is never in appsettings.
    private static (string Id, string Secret)? GetClient(IConfiguration configuration, string provider)
    {
        var clientId = configuration[$"Authentication:{provider}:ClientId"];
        var clientSecret = configuration[$"Authentication:{provider}:ClientSecret"];

        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret)) return null;

        return (clientId, clientSecret);
    }

    // What every provider shares: its client, Allotment's user in place of the provider's, and the welcome page after a failure.
    private static void UseAllotmentUser(OAuthOptions options, string provider, string clientId, string clientSecret)
    {
        options.ClientId = clientId;
        options.ClientSecret = clientSecret;
        options.Events.OnTicketReceived = context => ReplaceWithAllotmentUserAsync(context, provider);
        options.Events.OnRemoteFailure = ShowFailureAsync;
    }

    // A sign-in the provider refused, or one the visitor gave up, ends on the welcome page, which says so.
    private static Task ShowFailureAsync(RemoteFailureContext context)
    {
        context.Response.Redirect(SignInError.PathFor(SignInError.Failed));
        context.HandleResponse();

        return Task.CompletedTask;
    }

    // A cookie can outlive its user, when the database was recreated for one: such a visitor is signed out.
    private static async Task RejectUnknownUserAsync(CookieValidatePrincipalContext context)
    {
        var userId = context.Principal?.GetUserId();
        var userService = context.HttpContext.RequestServices.GetRequiredService<UserService>();

        if (userId is null || !await userService.ExistsAsync(userId.Value, context.HttpContext.RequestAborted))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }

    private static async Task ReplaceWithAllotmentUserAsync(TicketReceivedContext context, string provider)
    {
        var principal = context.Principal;
        var providerKey = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = principal?.FindFirstValue(ClaimTypes.Email);

        if (principal is null || string.IsNullOrEmpty(providerKey) || string.IsNullOrEmpty(email))
        {
            context.Fail($"The sign-in with {provider} did not return an id and an email address.");
            return;
        }

        var login = new ExternalLogin(
            provider,
            providerKey,
            principal.FindFirstValue(ClaimTypes.Name) ?? email,
            email,
            principal.FindFirstValue(AllotmentPrincipal.AvatarClaimType));

        var userService = context.HttpContext.RequestServices.GetRequiredService<UserService>();
        var user = await userService.SignInAsync(login, context.HttpContext.RequestAborted);

        context.Principal = AllotmentPrincipal.Create(user);
    }
}