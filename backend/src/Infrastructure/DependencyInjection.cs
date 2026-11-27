using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SprintForge.Application.Common.Interfaces;
using SprintForge.Infrastructure.Auth;
using SprintForge.Infrastructure.Caching;
using SprintForge.Infrastructure.Persistence;
using StackExchange.Redis;

namespace SprintForge.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtOptions>(opts =>
        {
            var section = configuration.GetSection(JwtOptions.SectionName);
            if (!string.IsNullOrWhiteSpace(section["Issuer"])) opts.Issuer = section["Issuer"]!;
            if (!string.IsNullOrWhiteSpace(section["Audience"])) opts.Audience = section["Audience"]!;
            if (!string.IsNullOrWhiteSpace(section["Secret"])) opts.Secret = section["Secret"]!;
            if (int.TryParse(section["AccessTokenMinutes"], out var accessMin)) opts.AccessTokenMinutes = accessMin;
            if (int.TryParse(section["RefreshTokenDays"], out var refreshDays)) opts.RefreshTokenDays = refreshDays;
        });

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=sprintforge;Username=sprintforge;Password=sprintforge_dev_password";

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)));

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddMemoryCache();

        var redisConnection = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConnection))
        {
            services.AddSingleton<IConnectionMultiplexer>(_ =>
            {
                var options = ConfigurationOptions.Parse(redisConnection);
                options.AbortOnConnectFail = false;
                options.ConnectTimeout = 2000;
                return ConnectionMultiplexer.Connect(options);
            });
        }

        services.AddSingleton<ICacheService, RedisCacheService>();
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<IPasswordHasher, BCryptPasswordHasher>();
        services.AddScoped<DataSeeder>();

        return services;
    }
}
