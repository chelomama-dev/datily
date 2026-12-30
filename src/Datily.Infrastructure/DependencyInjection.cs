using Dapper;
using Datily.Application.Abstractions;
using Datily.Application.Options;
using Datily.Application.Services;
using Datily.Infrastructure.Garmin;
using Datily.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Datily.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddDatilyInfrastructure(this IServiceCollection services)
    {
        DefaultTypeMap.MatchNamesWithUnderscores = true;

        services.AddDbContext<DatilyDbContext>((sp, options) =>
        {
            var datilyOptions = sp.GetRequiredService<DatilyOptions>();
            options.UseNpgsql(datilyOptions.DatabaseUrl);
        });

        services.AddSingleton<DbConnectionFactory>();
        services.AddScoped<IDatilyRepository, PostgresDatilyRepository>();
        services.AddSingleton<RunningAnalyticsService>();
        services.AddSingleton<IFitFileParser, FitFileParserService>();
        services.AddHttpClient<IGarminPersonalApiClient, GarminPersonalApiClient>();
        services.AddScoped<SyncGarminService>();

        return services;
    }
}
