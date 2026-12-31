using System.Data;
using Dapper;
using Datily.Application.Abstractions;
using Datily.Application.Options;
using Datily.Application.Services;
using Datily.Infrastructure.Garmin;
using Datily.Infrastructure.Persistence;
using Datily.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Datily.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddDatilyInfrastructure(this IServiceCollection services)
    {
        DefaultTypeMap.MatchNamesWithUnderscores = true;
        SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());
        SqlMapper.AddTypeHandler(new DateTimeOffsetTypeHandler());

        services.AddDbContext<DatilyDbContext>((sp, options) =>
        {
            var datilyOptions = sp.GetRequiredService<DatilyOptions>();
            options.UseNpgsql(PostgresConnectionString.Normalize(datilyOptions.DatabaseUrl));
        });

        services.AddSingleton<DbConnectionFactory>();
        services.AddScoped<IDatilyRepository, PostgresDatilyRepository>();
        services.AddSingleton<RunningAnalyticsService>();
        services.AddSingleton<IFitFileParser, FitFileParserService>();
        services.AddHttpClient<IGarminPersonalApiClient, GarminPersonalApiClient>();
        services.AddHttpClient<IFitStorageService, SupabaseFitStorageService>();
        services.AddScoped<SyncGarminService>();

        return services;
    }

    private sealed class DateOnlyTypeHandler : SqlMapper.TypeHandler<DateOnly>
    {
        public override DateOnly Parse(object value) => value switch
        {
            DateOnly d => d,
            DateTime dt => DateOnly.FromDateTime(dt),
            _ => DateOnly.Parse(value.ToString()!)
        };

        public override void SetValue(IDbDataParameter parameter, DateOnly value)
        {
            parameter.DbType = DbType.Date;
            parameter.Value = value;
        }
    }

    private sealed class DateTimeOffsetTypeHandler : SqlMapper.TypeHandler<DateTimeOffset>
    {
        public override DateTimeOffset Parse(object value) => value switch
        {
            DateTimeOffset dto => dto,
            DateTime dt => new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Utc)),
            _ => DateTimeOffset.Parse(value.ToString()!)
        };

        public override void SetValue(IDbDataParameter parameter, DateTimeOffset value)
        {
            parameter.DbType = DbType.DateTimeOffset;
            parameter.Value = value.ToUniversalTime();
        }
    }
}
