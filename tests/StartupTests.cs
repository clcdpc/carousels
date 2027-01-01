using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Carousels.Abstractions;
using Carousels.Domain;
using Clc.Configuration;
using Clc.Configuration.Testing;
using Clc.Deployment.AspNetCore;
using Clc.Logging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Carousels.Tests;

[TestClass]
public class StartupTests
{
    [TestMethod]
    [DataRow("{}", "Database.Server.Required")]
    [DataRow("""{"Database":{"Server":"  "}}""", "Database.Server.Required")]
    [DataRow("""{"Database":{"Server":"sql.example.invalid"}}""", null)]
    public void ChecksTheOperationalSnapshotWithoutOpeningSql(string json, string? expected)
    {
        using var file = ClcConfigurationTesting.CreateJsonFile(json);
        var config = ClcConfigurationReader.LoadFromFile("carousels", file.FilePath);
        Assert.AreEqual(expected, Program.ValidateSettings(config));
    }

    [TestMethod]
    public async Task AnonymousReadinessUsesCompiledIdentityAndActualEnvironment()
    {
        await using var app = BuildApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        var metadata = typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .ToDictionary(a => a.Key, a => a.Value);
        var release = metadata["Clc.IdentityKind"] == "Release";

        using var response = await client.GetAsync("/health/ready");
        Assert.AreEqual(release ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.IsTrue(response.Headers.CacheControl?.NoStore);
        Assert.IsFalse(response.Headers.Contains("Set-Cookie"));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.AreEqual(2, body.GetProperty("readinessContractVersion").GetInt32());
        Assert.AreEqual(release ? "ready" : "unavailable", body.GetProperty("status").GetString());
        Assert.AreEqual("carousels", body.GetProperty("applicationId").GetString());
        Assert.AreEqual(release ? metadata["Clc.ReleaseId"] : "synthetic-invalid", body.GetProperty("releaseId").GetString());
        Assert.AreEqual(release ? metadata["Clc.SourceCommit"] : new string('0', 40), body.GetProperty("sourceCommit").GetString());
        Assert.AreEqual("Production", body.GetProperty("runtimeEnvironment").GetString());

        app.Services.GetRequiredService<DeploymentReadinessGate>().MarkUnavailable();
        using var unavailable = await client.GetAsync("/health/ready");
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
    }

    [TestMethod]
    [DataRow("jsonp")]
    [DataRow("jsonp2")]
    public async Task EmbeddedClientsKeepCorsJsonAndExactLegacyCallback(string action)
    {
        await using var app = BuildApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.BaseAddress = new Uri("https://localhost");
        client.DefaultRequestHeaders.Add("Origin", "https://library.example");
        var url = $"/home/{action}?rsid=42";

        using var response = await client.GetAsync(url);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("*", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.AreEqual("application/json; charset=utf-8", response.Content.Headers.ContentType?.ToString());
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.AreEqual("Café", json.GetProperty("Name").GetString());
        var items = json.GetProperty("Items");
        Assert.AreEqual("O\\'Neil \\\"été\\\"", items[0].GetProperty("Title").GetString());
        StringAssert.Contains(items[0].GetProperty("CatalogLink").GetString(), "?ctx=1.1033.0.0.3&isbn=123");
        StringAssert.Contains(items[0].GetProperty("ImageUrl").GetString(), "123/SC.GIF");
        StringAssert.Contains(items[1].GetProperty("CatalogLink").GetString(), "&upc=789");

        using var large = await client.GetAsync(url + "&ctx=9&size=L&callback=other");
        Assert.AreEqual("application/json", large.Content.Headers.ContentType?.MediaType);
        var other = await large.Content.ReadFromJsonAsync<JsonElement>();
        StringAssert.Contains(other.GetProperty("Items")[0].GetProperty("CatalogLink").GetString(), "?ctx=9.");
        StringAssert.Contains(other.GetProperty("Items")[0].GetProperty("ImageUrl").GetString(), "123/LC.GIF");

        using var legacy = await client.GetAsync(url + "&ctx=0&callback=callback");
        Assert.AreEqual("application/javascript; charset=utf-8", legacy.Content.Headers.ContentType?.ToString());
        var script = await legacy.Content.ReadAsStringAsync();
        StringAssert.StartsWith(script, "callback('");
        StringAssert.EndsWith(script, "')");
        StringAssert.Contains(script, "?ctx=1.");
        var empty = await client.GetFromJsonAsync<JsonElement>($"/home/{action}?rsid=43");
        Assert.AreEqual(0, empty.GetProperty("Items").GetArrayLength());
    }

    [TestMethod]
    public async Task VerboseDiagnosticsExcludeRequestAndDatabaseDetails()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            using (var logging = ClcLogging.CreateForDirectory(root.FullName, Program.ConfigureLogging))
            {
                await using var app = BuildApplication(logging);
                await app.StartAsync();
                using var client = app.GetTestClient();
                using var response = await client.GetAsync("https://localhost/home/jsonp?rsid=42&token=private-query");
                Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
                app.Logger.LogError(new EventId(37), new InvalidOperationException("private-provider"), "private-message");
            }

            var text = string.Join(Environment.NewLine, root.GetFiles("*.log", SearchOption.AllDirectories)
                .Select(file => File.ReadAllText(file.FullName)));
            StringAssert.Contains(text, "Microsoft.AspNetCore.Hosting.Diagnostics");
            StringAssert.Contains(text, "Event 37 InvalidOperationException");
            Assert.IsFalse(text.Contains("private-", StringComparison.Ordinal));
        }
        finally
        {
            root.Delete(true);
        }
    }

    private static WebApplication BuildApplication(ClcLogging? logging = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name,
            EnvironmentName = "Production"
        });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddClcConfigurationForTesting(new Dictionary<string, string?> { ["Database:Server"] = "sql.example.invalid" });
        if (logging is not null)
        {
            builder.Configuration["Logging:LogLevel:Microsoft.AspNetCore"] = "Trace";
            builder.Logging.ClearProviders();
            builder.AddClcLogging(logging);
        }
        builder.Host.ConfigureContainer<IServiceCollection>((_, services) => services.AddSingleton<ICarouselItemProvider>(new Records()));
        return Program.BuildApplication(builder);
    }

    private sealed class Records : ICarouselItemProvider
    {
        public IEnumerable<CarouselBibItem> GetItems(object carouselIdentifier) =>
            carouselIdentifier is 42
                ? [new() { RecordSetName = "Café", Title = "O'Neil \"été\"", Isbn = "123" }, new() { Upc = "789" }]
                : [];
    }
}
