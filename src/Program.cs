using Carousels.Abstractions;
using Carousels.Providers.CarouselItems;
using Carousels.Providers.Catalog;
using Carousels.Providers.CoverImages;
using Clc.Configuration;
using Clc.Deployment.AspNetCore;
using Microsoft.Data.SqlClient;

namespace Carousels
{
    public class Program
    {
        private const string CorsPolicyName = "_allowPublicCarouselReads";
        private const string DatabaseName = "Polaris";

        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.AddClcConfiguration("clc-carousels");

            var databaseServer = builder.Configuration["Database:Server"];
            if (string.IsNullOrWhiteSpace(databaseServer))
            {
                throw new InvalidOperationException(
                    $"Set Database:Server to a non-empty SQL Server name in '{builder.GetClcApplicationPaths().ConfigurationFilePath}'.");
            }

            var connectionString = BuildPolarisConnectionString(databaseServer);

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
            app.Run();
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
