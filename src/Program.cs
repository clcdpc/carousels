using Carousels.Abstractions;
using Carousels.Providers.CarouselItems;
using Carousels.Providers.Catalog;
using Carousels.Providers.CoverImages;
using Clc.Configuration;
using Clc.Deployment.AspNetCore;
using Clc.Logging;
using Microsoft.Data.SqlClient;

namespace Carousels
{
    public class Program
    {
        private const string CorsPolicyName = "_allowPublicCarouselReads";
        private const string DatabaseName = "Polaris";

        private static readonly ClcApplication Application = ClcApplication.Standard("carousels");

        public static int Main(string[] args)
        {
            if (ClcConfigurationCommandLine.TryHandle(args, Application, out var exitCode) ||
                ClcDeploymentValidator.TryRun(args, ValidateDeployment, Console.Out, out exitCode))
            {
                return exitCode;
            }

            try
            {
                var builder = WebApplication.CreateBuilder(args);
                builder.AddClcConfiguration(Application);
                builder.Logging.ClearProviders();
                builder.AddClcLogging();

                if (ValidateSettings(builder.Configuration) is not null)
                {
                    Console.Error.WriteLine($"Set Database:Server in '{builder.GetClcApplicationPaths().ConfigurationFilePath}'.");
                    return 1;
                }

                var app = BuildApplication(builder);
                app.Run();
                return 0;
            }
            catch (ClcConfigurationException error)
            {
                Console.Error.WriteLine(error.Message);
            }
            catch (Exception error)
            {
                Console.Error.WriteLine($"Carousels stopped ({error.GetType().Name}). Check application.json, logging settings and directory access.");
            }

            return 1;
        }

        private static string? ValidateDeployment(DeploymentValidationRequest request)
        {
            try
            {
                var paths = ClcApplicationPaths.Resolve(Application);
                if (!string.Equals(request.ConfigurationPath, paths.ConfigurationFilePath, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                {
                    return "Configuration.PathMismatch";
                }

                return ValidateSettings(ClcConfigurationReader.LoadFromFile(Application.Id, request.ConfigurationPath));
            }
            catch (ClcConfigurationException error)
            {
                return $"Configuration.{error.Reason}";
            }
        }

        internal static string? ValidateSettings(IConfiguration configuration) =>
            string.IsNullOrWhiteSpace(configuration["Database:Server"]) ? "Database.Server.Required" : null;

        internal static WebApplication BuildApplication(WebApplicationBuilder builder)
        {
            var connectionString = BuildPolarisConnectionString(builder.Configuration["Database:Server"]!);

            builder.Services.AddClcDeployment();
            builder.Services.AddControllersWithViews();

            builder.Services.AddCors(options =>
            {
                options.AddPolicy(CorsPolicyName, policy =>
                {
                    policy
                        .AllowAnyOrigin()
                        .WithMethods("GET")
                        .AllowAnyHeader();
                });
            });

            builder.Services.AddScoped(_ => new SqlConnection(connectionString));

            builder.Services.AddSingleton<ICoverImageProvider, SyndeticsCoverImageProvider>();
            builder.Services.AddScoped<ICarouselItemProvider, PolarisDbCarouselItemProvider>();
            builder.Services.AddScoped<ICatalogLinkProvider, PowerPacCatalogLinkProvider>();

            var app = builder.Build();
            app.UseClcDeploymentReadiness();

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles();

            app.UseRouting();
            app.UseCors(CorsPolicyName);
            app.UseAuthorization();

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}");

            app.MarkClcDeploymentReady();
            return app;
        }

        private static string BuildPolarisConnectionString(string databaseServer)
        {
            var connectionString = new SqlConnectionStringBuilder
            {
                DataSource = databaseServer,
                InitialCatalog = DatabaseName,
                IntegratedSecurity = true,
                TrustServerCertificate = true
            };

            return connectionString.ConnectionString;
        }
    }
}
