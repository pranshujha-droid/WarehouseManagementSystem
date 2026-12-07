using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Infrastructure.Persistence;

namespace PharmaWms.IntegrationTests;

public sealed class PharmaWmsWebAppFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"PharmaWmsTest_{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            var toRemove = services
                .Where(d => d.ServiceType.Name.Contains("DbContextOptions", StringComparison.Ordinal))
                .ToList();
            foreach (var d in toRemove)
                services.Remove(d);

            services.AddDbContext<PharmaWmsDbContext>((sp, options) =>
            {
                var interceptor = sp.GetRequiredService<AuditSaveChangesInterceptor>();
                options.UseInMemoryDatabase(_dbName);
                options.AddInterceptors(interceptor);
            });

            services.AddControllers();
            services.Configure<MvcOptions>(opts =>
            {
                opts.OutputFormatters.RemoveType<SystemTextJsonOutputFormatter>();
                opts.OutputFormatters.Insert(0, new TestStreamJsonOutputFormatter());
            });

            using var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaWmsDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            db.Database.EnsureCreated();
            DbSeeder.SeedAsync(db, hasher).GetAwaiter().GetResult();
        });
    }

    private sealed class TestStreamJsonOutputFormatter : TextOutputFormatter
    {
        private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

        public TestStreamJsonOutputFormatter()
        {
            SupportedMediaTypes.Add("application/json");
            SupportedEncodings.Add(Encoding.UTF8);
        }

        public override async Task WriteResponseBodyAsync(OutputFormatterWriteContext context, Encoding selectedEncoding)
        {
            var json = JsonSerializer.Serialize(context.Object, context.ObjectType ?? typeof(object), JsonOpts);
            await context.HttpContext.Response.WriteAsync(json, selectedEncoding);
        }
    }
}
