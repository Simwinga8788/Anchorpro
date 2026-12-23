using AnchorPro.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace AnchorPro.Data
{
    /// <summary>
    /// Design-time DbContext factory so EF Core CLI commands (`dotnet ef migrations add / script`)
    /// never execute Program.cs startup auto-migrations or seeders.
    /// </summary>
    public class ApplicationDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
    {
        public ApplicationDbContext CreateDbContext(string[] args)
        {
            var basePath = Directory.GetCurrentDirectory();
            var config = new ConfigurationBuilder()
                .SetBasePath(basePath)
                .AddJsonFile("appsettings.json", optional: true)
                .AddJsonFile("appsettings.Development.json", optional: true)
                .AddEnvironmentVariables()
                .Build();

            var connStr = config.GetConnectionString("DefaultConnection")
                ?? "Host=localhost;Database=anchorpro_design;Username=postgres;Password=postgres";

            var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
            optionsBuilder.UseNpgsql(connStr, opts => opts.CommandTimeout(180));

            return new ApplicationDbContext(optionsBuilder.Options, new DesignTimeTenantService());
        }

        private sealed class DesignTimeTenantService : ICurrentTenantService
        {
            public int? TenantId { get; set; } = null;
            public bool IsSet => false;
            public Task InitializeAsync() => Task.CompletedTask;
        }
    }
}
