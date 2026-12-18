using DotNetEnv;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using MudBlazor.Translations;
using SintLeoPannenkoeken.Blazor.Client;
using SintLeoPannenkoeken.Blazor.Client.Server;
using SintLeoPannenkoeken.Blazor.Components;
using SintLeoPannenkoeken.Blazor.Components.Account;
using SintLeoPannenkoeken.Blazor.Data;
using SintLeoPannenkoeken.Blazor.External.Geocoding;
using SintLeoPannenkoeken.Blazor.External.RouteXL;
using SintLeoPannenkoeken.Blazor.External.SintLeoWebsite;
using SintLeoPannenkoeken.Blazor.External.TourPlanning;
using SintLeoPannenkoeken.Blazor.Options;
using SintLeoPannenkoeken.Blazor.Startup;

Env.Load();

var builder = WebApplication.CreateBuilder(args);

// Add appsettings.Development.secrets.json after environment-specific settings but before user secrets
if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddJsonFile("appsettings.Development.secrets.json", optional: true, reloadOnChange: true);
}

builder.AddServiceDefaults();

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityUserAccessor>();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, PersistingServerAuthenticationStateProvider>();

builder.Services.AddScoped<CurrentScoutsjaarQuerystringParameterProvider>();

builder.Services.AddHostedService<AddAdminUser>();

builder.Services.AddAuthorization();
builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    })
    .AddIdentityCookies();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

if (builder.Environment.IsDevelopment())
{
    connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__database") ?? throw new InvalidOperationException("No environment variable 'ConnectionStrings__database' found.");
}

builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString)
           .ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning)));
// Also register ApplicationDbContext directly (not just the factory) so DataProtection's
// PersistKeysToDbContext can resolve it via normal DI.
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString)
           .ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning)),
    optionsLifetime: ServiceLifetime.Singleton);
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// Persist DataProtection keys to the database instead of local container disk.
// Serverless container instances are ephemeral: without this, antiforgery tokens and
// Blazor Server circuit tokens issued by one instance can't be decrypted after a
// redeploy/restart/scale event, causing "Rejoining the server" disconnects.
builder.Services.AddDataProtection()
    .PersistKeysToDbContext<ApplicationDbContext>()
    .SetApplicationName("SintLeoPannenkoeken");

builder.Services.AddIdentityCore<ApplicationUser>(options => options.SignIn.RequireConfirmedAccount = true)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.AddSingleton<IEmailSender<ApplicationUser>, IdentityNoOpEmailSender>();

builder.Services.AddScoped<IServerData, ServerDirectClient>();
builder.Services.AddScoped<UsersService>();
builder.Services.AddHttpClient<IClientLogger, ClientLogger>();
builder.Services.AddSharedServices();

// Excel export services
builder.Services.AddScoped<SintLeoPannenkoeken.Blazor.Services.IExcelExportService, SintLeoPannenkoeken.Blazor.Services.ExcelExportService>();
builder.Services.Configure<RouteXLOptions>(builder.Configuration.GetSection(RouteXLOptions.SectionName));
builder.Services.Configure<SintLeoWebsiteSettings>(builder.Configuration.GetSection("SintLeoWebsite"));

builder.Services.AddControllers();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.Events = new CookieAuthenticationEvents()
    {
        OnRedirectToLogin = (ctx) =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api") && ctx.Response.StatusCode == 200)
            {
                ctx.Response.StatusCode = 401;
            }

            return Task.CompletedTask;
        },
        OnRedirectToAccessDenied = (ctx) =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api") && ctx.Response.StatusCode == 200)
            {
                ctx.Response.StatusCode = 403;
            }

            return Task.CompletedTask;
        }
    };
});

builder.Services.AddRazorPages();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApiDocument();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowBlazorWasm", policy =>
    {
        policy.WithOrigins("https://localhost:64389")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("Development", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddHttpClient<HereGeocodingService>((serviceProvider, client) =>
{
    client.BaseAddress = new Uri("https://geocode.search.hereapi.com");
});

builder.Services.AddHttpClient<HereTourPlanningService>((serviceProvider, client) =>
{
    client.BaseAddress = new Uri("https://tourplanning.hereapi.com");
});

builder.Services.AddHttpClient<RouteXLService>((serviceProvider, client) =>
{
    client.BaseAddress = new Uri("https://api.routexl.com/");
});

builder.Services.AddHttpClient<SintLeoWebsiteService>((serviceProvider, client) =>
{
    client.BaseAddress = new Uri("https://www.events-sintleo.be");
});

builder.Services.AddScoped<OnlineOrderImporter>();

builder.Services.AddLocalization();
builder.Services.AddMudTranslations();


var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseCors("Development");
    app.UseOpenApi();
    app.UseSwaggerUi();
    app.UseWebAssemblyDebugging();
}
else
{
    app.UseCors("AllowBlazorWasm"); // More restrictive for production
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

#if DEBUG
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;

    var context = services.GetRequiredService<ApplicationDbContext>();
    context.Database.Migrate();
}
#endif

app.MapDefaultEndpoints();

app.UseHttpsRedirection();

app.UseBlazorFrameworkFiles();
app.UseStaticFiles();
app.UseRouting();
app.MapRazorPages();
app.MapControllers();
app.MapFallbackToFile("index.html");
app.UseAuthorization();
app.UseAntiforgery();

app.UseRequestLocalization("nl-BE");
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(typeof(SintLeoPannenkoeken.Blazor.Client._Imports).Assembly);

// Add additional endpoints required by the Identity /Account Razor components.
app.MapAdditionalIdentityEndpoints();

app.Run();
