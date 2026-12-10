using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dernek.Persistence.SqlServer;

/// <summary>
/// SQL Server provider kaydi. Model provider-bagimsiz oldugu icin gecis yalnizca
/// appsettings Database:Provider=SqlServer + kendi migration setidir (bu assembly).
/// </summary>
public static class SqlServerPersistence
{
    public const string ConnectionName = "SqlServer";
    public const string MigrationsAssemblyName = "Dernek.Persistence.SqlServer";

    public static IServiceCollection AddDernekSqlServer(this IServiceCollection services, IConfiguration config)
    {
        var conn = config.GetConnectionString(ConnectionName)
            ?? throw new InvalidOperationException($"ConnectionStrings:{ConnectionName} tanimli degil.");
        services.AddDbContext<DernekDbContext>(opt =>
            opt.UseSqlServer(conn, sql => sql.MigrationsAssembly(MigrationsAssemblyName)));
        return services;
    }
}

/// <summary>dotnet ef komutlari icin design-time factory.</summary>
public sealed class DernekDbContextDesignTimeFactory : IDesignTimeDbContextFactory<DernekDbContext>
{
    public DernekDbContext CreateDbContext(string[] args)
    {
        var conn = Environment.GetEnvironmentVariable("DERNEK_MSSQL_CONNECTION")
            ?? "Server=localhost,1433;Database=dernek;User Id=sa;Password=Dernek2026!;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<DernekDbContext>()
            .UseSqlServer(conn, sql => sql.MigrationsAssembly(SqlServerPersistence.MigrationsAssemblyName))
            .Options;
        return new DernekDbContext(options, new TenantContext());
    }
}
