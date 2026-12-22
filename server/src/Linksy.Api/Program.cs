using Linksy.Api;
using Linksy.Api.Background;
using Linksy.Api.Converters;
using Linksy.Common.Utilities;
using System.Threading.RateLimiting;
using Linksy.Data;
using Linksy.Data.Models;
using Linksy.Data.Repositories;
using Linksy.Data.Repositories.Contracts;
using Linksy.Services.Core;
using Linksy.Services.Core.Contracts;
using Linksy.Services.Email;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Reflection.Metadata.Ecma335;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
var connectTimeoutSeconds = builder.Configuration.GetValue("Database:ConnectTimeoutSeconds", 30);

if (!string.IsNullOrWhiteSpace(connectionString))
{
    connectionString = new SqlConnectionStringBuilder(connectionString)
    {
        ConnectTimeout = connectTimeoutSeconds
    }.ConnectionString;
}

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        connectionString,
        x =>
        {
            x.MigrationsAssembly("Linksy.Data");
            x.EnableRetryOnFailure(
                maxRetryCount: 4,
                maxRetryDelay: TimeSpan.FromSeconds(10),
                errorNumbersToAdd: new[] { 258, -2, 4060 });
        }));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    var identitySettings = builder.Configuration.GetSection("Identity");

    options.Password.RequireDigit = identitySettings.GetValue<bool>("Password:RequireDigit");
    options.Password.RequireUppercase = identitySettings.GetValue<bool>("Password:RequireUppercase");
    options.Password.RequireLowercase = identitySettings.GetValue<bool>("Password:RequireLowercase");
    options.Password.RequireNonAlphanumeric = identitySettings.GetValue<bool>("Password:RequireNonAlphanumeric");
    options.Password.RequiredLength = identitySettings.GetValue<int>("Password:RequiredLength");

    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(identitySettings.GetValue<int>("Lockout:DefaultLockoutMinutes"));
    options.Lockout.MaxFailedAccessAttempts = identitySettings.GetValue<int>("Lockout:MaxFailedAccessAttempts");

    options.SignIn.RequireConfirmedAccount = identitySettings.GetValue<bool>("SignIn:RequireConfirmedAccount");
    options.SignIn.RequireConfirmedEmail = identitySettings.GetValue<bool>("SignIn:RequireConfirmedEmail");

    options.User.RequireUniqueEmail = identitySettings.GetValue<bool>("User:RequireUniqueEmail");
})
  .AddEntityFrameworkStores<ApplicationDbContext>()
  .AddDefaultTokenProviders();

// Password reset and email confirmation links are single-use and short-lived.
builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
    options.TokenLifespan = TimeSpan.FromHours(2));

// Email: Resend when a key is configured, a pickup folder for development and browser tests,
// otherwise disabled (the client then explains that reset isn't available).
var emailSettings = builder.Configuration.GetSection("Email").Get<EmailSettings>() ?? new EmailSettings();
builder.Services.AddSingleton(emailSettings);

if (emailSettings.UsesResend)
    builder.Services.AddHttpClient<IEmailSender, ResendEmailSender>();
else if (emailSettings.UsesPickupDirectory)
    builder.Services.AddSingleton<IEmailSender>(new PickupDirectoryEmailSender(emailSettings.PickupDirectory!));
else
    builder.Services.AddSingleton<IEmailSender, DisabledEmailSender>();

// Links in emails must point at a fixed, configured address. Taking it from the request would let a
// forged Host header send someone a reset link to another site.
var publicUrl = builder.Configuration["App:PublicUrl"];
if (string.IsNullOrWhiteSpace(publicUrl)) publicUrl = builder.Configuration["Cors:AllowedOrigin"];

if ((emailSettings.UsesResend || emailSettings.UsesPickupDirectory) && string.IsNullOrWhiteSpace(publicUrl))
    throw new InvalidOperationException(
        "Email is configured but App:PublicUrl is not. Set it to the site address (for example https://linksy.example.com) so emailed links point there.");

builder.Services.AddSingleton(new AppLinks(string.IsNullOrWhiteSpace(publicUrl) ? "http://localhost:5173" : publicUrl));

builder.Services.AddScoped<ILinkRepository, LinkRepository>();
builder.Services.AddScoped<IClickRepository, ClickRepository>();    

builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IJwtService, JwtService>();
builder.Services.AddScoped<IAliasService, AliasService>();
builder.Services.AddScoped<ILinkService, LinkService>();    
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
builder.Services.AddScoped<IAccountService, AccountService>();

// Clicks go through an in-memory queue so a redirect never waits on the database.
builder.Services.AddSingleton(new ClickQueue());
builder.Services.AddSingleton(new ClickWriterOptions());
builder.Services.AddSingleton<IClickRecorder, QueuedClickRecorder>();
builder.Services.AddHostedService<ClickWriter>();

builder.Services.AddSingleton(sp =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    var jwtKey = configuration["Jwt:Key"]
        ?? throw new InvalidOperationException("JWT key is not configured.");

    return new VisitorHashKey(ClientPrivacy.DeriveVisitorKey(configuration["Analytics:VisitorHashKey"], jwtKey));
});

builder.Services.AddHealthChecks()
    .AddDbContextCheck<ApplicationDbContext>();

var allowedOrigin = builder.Configuration["Cors:AllowedOrigin"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("vite@client", policy =>
    {
        if (!string.IsNullOrWhiteSpace(allowedOrigin))
        {
            policy.WithOrigins(allowedOrigin)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
    });
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    var jwtSettings = builder.Configuration.GetSection("Jwt");

    var key = Encoding.UTF8.GetBytes(jwtSettings["Key"] 
        ?? throw new InvalidOperationException("JWT key is not configured."));

    options.MapInboundClaims = false;

    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSettings["Issuer"],
        ValidAudience = jwtSettings["Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ClockSkew = TimeSpan.Zero
    };

    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            if (context.Request.Cookies.ContainsKey("jwt"))
            {
                context.Token = context.Request.Cookies["jwt"];
            }
            return Task.CompletedTask;
        },

        // A token is only valid while the account's security stamp is unchanged, so a
        // password change or reset (or deleting the account) ends every existing session.
        OnTokenValidated = async context =>
        {
            var userId = context.Principal?.FindFirst("sub")?.Value;
            var stamp = context.Principal?.FindFirst(JwtService.SecurityStampClaim)?.Value;

            if (userId is null || stamp is null)
            {
                context.Fail("Session expired.");
                return;
            }

            var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByIdAsync(userId);

            if (user is null || !string.Equals(user.SecurityStamp, stamp, StringComparison.Ordinal))
                context.Fail("Session expired.");
        }
    };

});

builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.OnRejected = async (context, cancellationToken) =>
    {
        const string message = "Too many requests. Please wait a minute and try again.";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { success = false, error = message, errors = new[] { message } },
            cancellationToken);
    };

    static string ClientKey(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    void AddPerClientPolicy(string name, int permitLimit) =>
        options.AddPolicy(name, context =>
            RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    // Requests per minute per client address. Only the browser tests raise these, since all
    // of their traffic comes from one address.
    var limits = builder.Configuration.GetSection("RateLimiting");
    AddPerClientPolicy(RateLimitPolicies.Auth, limits.GetValue("Auth", 10));
    AddPerClientPolicy(RateLimitPolicies.Write, limits.GetValue("Write", 30));
    AddPerClientPolicy(RateLimitPolicies.Standard, limits.GetValue("Standard", 120));
});

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions
            .Converters
            .Add(new LinkExpiryJsonConverter());
    });

var app = builder.Build();

if (app.Configuration.GetValue("Database:ApplyMigrationsOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.Migrate();
}

app.UseForwardedHeaders();

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors("vite@client");

app.UseAuthentication();
app.UseAuthorization();

app.UseRateLimiter();

app.MapHealthChecks("/api/health")
    .AllowAnonymous()
    .RequireRateLimiting(RateLimitPolicies.Standard);

app.MapControllers();
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program;


