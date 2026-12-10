using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.Services;
using PharmaWms.Application.Services.Scanning;
using PharmaWms.Infrastructure.Extensions;
using PharmaWms.Infrastructure.Integrations;
using PharmaWms.Infrastructure.Persistence;
using PharmaWms.Infrastructure.Security;

namespace PharmaWms.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.Configure<SapErpOptions>(configuration.GetSection(SapErpOptions.SectionName));

        services.AddScoped<AuditSaveChangesInterceptor>();
        services.AddScoped<IPasswordHasher, BcryptPasswordHasher>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<FefoAllocationService>();
        services.AddSingleton(_ => new HttpClient { Timeout = TimeSpan.FromSeconds(15) });

        // Auto-register all [Service]-decorated implementations in Application & Infrastructure
        services.AddAnnotatedServices(
            typeof(IScanningService).Assembly,
            typeof(DependencyInjection).Assembly);

        var rawConn = configuration["DATABASE_URL_POOLED"]
            ?? configuration["DATABASE_URL"]
            ?? configuration.GetConnectionString("DefaultConnection");

        var connectionString = NeonConnectionHelper.ResolveConnectionString(
            rawConn,
            "Host=localhost;Port=5432;Database=pharma_wms;Username=postgres;Password=postgres");

        services.AddDbContext<PharmaWmsDbContext>((sp, options) =>
        {
            var interceptor = sp.GetRequiredService<AuditSaveChangesInterceptor>();
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.UseVector();
                npgsql.MigrationsAssembly(typeof(PharmaWmsDbContext).Assembly.FullName);
            });
            options.AddInterceptors(interceptor);
        });

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<PharmaWmsDbContext>());

        return services;
    }
}
