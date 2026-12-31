using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trillix.Application.Email;
using Trillix.Infrastructure.Persistence;
using Trillix.IntegrationTests;

[assembly: AssemblyFixture(typeof(ApiFixture))]   // one database and one API for the whole run

namespace Trillix.IntegrationTests;

/// <summary>A new store and a client signed in to it.</summary>
public sealed record Shop(Guid Id, string Slug, HttpClient Client)
{
    public async Task<Guid> CreateProductAsync(string sku, int stock, int photos = 1) =>
        (await (await Client.PostAsync("/api/tenant/products", ApiFixture.ProductForm(sku, sku, stock, photos: photos))).JsonAsync())
            .GetProperty("id").GetGuid();

    public Task<JsonElement> ProductAsync(Guid id) => Client.GetJsonAsync($"/api/tenant/products/{id}");

    public async Task<int> StockAsync(Guid id) => (await ProductAsync(id)).GetProperty("stockQuantity").GetInt32();

    /// <summary>Saves the edit form, opened when `opened` was read, with this stock.</summary>
    public Task<HttpResponseMessage> SaveProductAsync(JsonElement opened, int stock) =>
        Client.PutAsJsonAsync($"/api/tenant/products/{opened.GetProperty("id").GetGuid()}", new
        {
            name = opened.GetProperty("name").GetString(),
            sku = opened.GetProperty("sku").GetString(),
            price = opened.GetProperty("price").GetDecimal(),
            stockQuantity = stock,
            isActive = true,
            rowVersion = opened.GetProperty("rowVersion").GetString()
        });

    /// <summary>A shopper, not signed in, orders the product (all test products cost 10).</summary>
    public static Task<HttpResponseMessage> OrderAsync(HttpClient shopper, string slug, Guid productId, int quantity = 1, string email = "dana@example.test") =>
        shopper.PostAsJsonAsync($"/api/stores/{slug}/orders", new
        {
            customerName = "Dana",
            customerEmail = email,
            shippingAddress = "12 Main St",
            lines = new[] { new { productId, quantity, unitPrice = 10m } }
        });
}

/// <summary>
/// The real API, in memory, on a throwaway database built by the real migration program. Every setting that could
/// reach a developer's own data (database, photo folder) is replaced here.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private const string DefaultServer = @"Server=.\SQLEXPRESS;Integrated Security=True;TrustServerCertificate=True";
    private const string RootEmail = "root@platform.test";
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 0, 0, 0, 0];

    private readonly string _database = $"TrillixTests_{Guid.NewGuid():N}";
    private readonly string _photos = Path.Combine(Path.GetTempPath(), $"trillix-tests-{Guid.NewGuid():N}");
    private readonly string _rootPassword = RandomNumberGenerator.GetHexString(24);
    private readonly SqlConnectionStringBuilder _server =
        new(Environment.GetEnvironmentVariable("TRILLIX_TEST_SQL") is { Length: > 0 } custom ? custom : DefaultServer);

    public string ConnectionString => new SqlConnectionStringBuilder(_server.ConnectionString) { InitialCatalog = _database }.ConnectionString;
    public TestEmails Emails { get; } = new();
    public WebApplicationFactory<Program> App { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        try
        {
            await CheckServerAsync();
            await MigrateAsync();
            App = new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
                .UseEnvironment("Testing")   // not Development: its settings file and user secrets are never read
                .ConfigureTestServices(services => services.AddSingleton<IEmailSender>(Emails))   // never a real email
                .UseSetting("Email:AdminUrl", "https://admin.test")
                .UseSetting("Email:StorefrontUrl", "https://shop.test")
                .UseSetting("ConnectionStrings:Default", ConnectionString)
                .UseSetting("Jwt:SigningKey", RandomNumberGenerator.GetHexString(64))
                .UseSetting("Storage:ImagesPath", _photos)
                .UseSetting("Logging:LogLevel:Default", "Warning")   // no SQL in the test output
                .UseSetting("RateLimits:LoginsPerMinute", "100000")
                .UseSetting("RateLimits:OrdersPerMinute", "100000"));

            using var scope = App.Services.CreateScope();
            var actual = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetDbConnection().Database;
            if (actual != _database) throw new InvalidOperationException($"The API would use the database {actual}, not the test one. Stopped.");
        }
        catch
        {
            await DisposeAsync();   // xUnit does not dispose a fixture that failed to start
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (App is not null) await App.DisposeAsync();
        SqlConnection.ClearAllPools();
        try
        {
            await ExecuteOnMasterAsync($"""
                IF DB_ID('{_database}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{_database}];
                END
                """);
        }
        catch (SqlException) when (App is null) { }   // the server was never reached: keep the first error
        if (Directory.Exists(_photos)) Directory.Delete(_photos, recursive: true);
    }

    public HttpClient Anonymous() => App.CreateClient();

    /// <summary>The platform console's client: a SuperAdmin outside any store.</summary>
    public async Task<HttpClient> SuperAdminAsync()
    {
        var response = await Anonymous().PostAsJsonAsync("/api/admin/auth/login", new { email = RootEmail, password = _rootPassword });
        return await SignedInAsync(response);
    }

    /// <summary>Each test makes its own store, so tests never see each other's data.</summary>
    public async Task<Shop> NewShopAsync()
    {
        var root = await SuperAdminAsync();
        var slug = $"shop-{Guid.NewGuid():N}"[..20];
        var created = await root.PostAsJsonAsync("/api/platform/tenants", new { name = slug, slug, isActive = true });
        var id = (await created.JsonAsync()).GetProperty("id").GetGuid();
        return new Shop(id, slug, await SignedInAsync(await root.PostAsync($"/api/platform/tenants/{id}/enter", null)));
    }

    public async Task<HttpClient> SignedInAsync(HttpResponseMessage tokens)
    {
        var client = Anonymous();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", (await tokens.JsonAsync()).GetProperty("accessToken").GetString());
        return client;
    }

    public static MultipartFormDataContent ProductForm(string name, string sku, int stock, decimal price = 10m, int photos = 1)
    {
        var form = Photos(photos);
        form.Add(new StringContent(name), "name");
        form.Add(new StringContent(sku), "sku");
        form.Add(new StringContent(stock.ToString(CultureInfo.InvariantCulture)), "stockQuantity");
        form.Add(new StringContent(price.ToString(CultureInfo.InvariantCulture)), "price");
        return form;
    }

    public static MultipartFormDataContent Photos(int count)
    {
        var form = new MultipartFormDataContent();
        for (var i = 0; i < count; i++) form.Add(new ByteArrayContent(PngBytes), "images", $"photo-{i}.png");
        return form;
    }

    private async Task CheckServerAsync()
    {
        try
        {
            await ExecuteOnMasterAsync("SELECT 1");
        }
        catch (SqlException ex)
        {
            throw new InvalidOperationException(
                "Can't reach SQL Server for the integration tests. Start SQL Server Express, or set TRILLIX_TEST_SQL " +
                "to a connection string without a database.", ex);
        }
    }

    private async Task ExecuteOnMasterAsync(string sql)
    {
        await using var connection = new SqlConnection(
            new SqlConnectionStringBuilder(_server.ConnectionString) { InitialCatalog = "master", ConnectTimeout = 5 }.ConnectionString);
        await connection.OpenAsync();
        await new SqlCommand(sql, connection).ExecuteNonQueryAsync();
    }

    private async Task MigrateAsync()
    {
        var dll = typeof(ApiFixture).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "MigrationDll").Value!;
        // The database goes in as an argument: that program reads arguments last, so no setting on this machine
        // (user secrets, or variables such as SQLCONNSTR_Default) can point it at a real database.
        var start = new ProcessStartInfo("dotnet", [dll, "--ConnectionStrings:Default", ConnectionString])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.Environment["DOTNET_ENVIRONMENT"] = "Testing";
        start.Environment["SeedSuperAdmin__Email"] = RootEmail;
        start.Environment["SeedSuperAdmin__Password"] = _rootPassword;
        start.Environment["SeedSuperAdmin__FullName"] = "Test Root";

        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();

        var log = Regex.Match(output, @"Snapshot saved to (.+\.log)");
        if (log.Success) File.Delete(log.Groups[1].Value);
        if (process.ExitCode != 0) throw new InvalidOperationException($"The migration program failed.\n{output}\n{await errors}");
    }
}

public static class HttpExtensions
{
    /// <summary>The body as JSON. A failed call throws with the body in the message, so the cause shows in the test output.</summary>
    public static async Task<JsonElement> JsonAsync(this HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {response.RequestMessage?.RequestUri}: {body}");
        return JsonDocument.Parse(body).RootElement;
    }

    public static async Task<JsonElement> GetJsonAsync(this HttpClient client, string url) => await (await client.GetAsync(url)).JsonAsync();
}
