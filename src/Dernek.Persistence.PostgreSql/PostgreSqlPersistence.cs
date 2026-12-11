using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dernek.Persistence.PostgreSql;

/// <summary>Tek PostgreSQL provider kaydı. Bağlantı ConnectionStrings:PostgreSql ile yapılandırılır.</summary>
public static class PostgreSqlPersistence
{
    public const string ConnectionName = "PostgreSql";
    public const string MigrationsAssemblyName = "Dernek.Persistence.PostgreSql";

    public static IServiceCollection AddDernekPostgreSql(this IServiceCollection services, IConfiguration config)
    {
        var conn = config.GetConnectionString(ConnectionName)
            ?? throw new InvalidOperationException($"ConnectionStrings:{ConnectionName} tanimli degil.");
        services.AddDbContext<DernekDbContext>(opt =>
            opt.UseNpgsql(conn, npg => npg.MigrationsAssembly(MigrationsAssemblyName)));
        return services;
    }
}

/// <summary>dotnet ef komutlari icin design-time factory (baslangic projesi gerekmez).</summary>
public sealed class DernekDbContextDesignTimeFactory : IDesignTimeDbContextFactory<DernekDbContext>
{
    public DernekDbContext CreateDbContext(string[] args)
    {
        var conn = Environment.GetEnvironmentVariable("DERNEK_PG_CONNECTION")
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__PostgreSql")
            ?? "Host=localhost;Port=5432;Database=dernek;Username=postgres";
        var options = new DbContextOptionsBuilder<DernekDbContext>()
            .UseNpgsql(conn, npg => npg.MigrationsAssembly(PostgreSqlPersistence.MigrationsAssemblyName))
            .Options;
        return new DernekDbContext(options, new TenantContext());
    }
}
