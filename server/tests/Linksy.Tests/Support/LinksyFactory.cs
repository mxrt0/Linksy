using Linksy.Data;
using Linksy.Services.Core;
using Linksy.Services.Core.Contracts;
using Linksy.Services.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Linksy.Tests.Support;

public sealed class LinksyFactory : WebApplicationFactory<Program>
{
    public const string JwtKey = "integration-tests-only-signing-key-0123456789abcdef";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private int _clientCounter;

    public RecordingEmailSender Emails { get; } = new();

    private readonly bool _queuedClicks;

    /// <param name="queuedClicks">Use the real background click queue. Off by default so click counts are exact immediately.</param>
    public LinksyFactory(bool queuedClicks = false)
    {
        _queuedClicks = queuedClicks;
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Key", JwtKey);
        builder.UseSetting("Database:ApplyMigrationsOnStartup", "false");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<ApplicationDbContext>();
            var optionConfigurations = services
                .Where(d => d.ServiceType.IsGenericType
                    && d.ServiceType.Name.StartsWith("IDbContextOptionsConfiguration")
                    && d.ServiceType.GenericTypeArguments[0] == typeof(ApplicationDbContext))
                .ToList();

            foreach (var descriptor in optionConfigurations)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));

            

            services.RemoveAll<IEmailSender>();

            services.AddSingleton<IEmailSender>(Emails);

            if (!_queuedClicks)
            {
                services.RemoveAll<IClickRecorder>();
                services.AddScoped<IClickRecorder, ImmediateClickRecorder>();
            }
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();

        return host;
    }

    public ApiClient CreateApiClient()
    {
        var http = CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        var id = Interlocked.Increment(ref _clientCounter);
        http.DefaultRequestHeaders.Add("X-Forwarded-For", $"10.{(id >> 16) & 255}.{(id >> 8) & 255}.{id & 255}");

        return new ApiClient(http);
    }

    public async Task<ApiClient> CreateSignedInClientAsync()
    {
        var client = CreateApiClient();
        await client.RegisterAsync();
        return client;
    }

    public async Task WithDbAsync(Func<ApplicationDbContext, Task> action)
    {
        using var scope = Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            _connection.Dispose();
        }
    }
}
