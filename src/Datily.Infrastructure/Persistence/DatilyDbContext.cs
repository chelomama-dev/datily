using Datily.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Datily.Infrastructure.Persistence;

public sealed class DatilyDbContext(DbContextOptions<DatilyDbContext> options) : DbContext(options)
{
    public DbSet<GarminSyncState> GarminSyncStates => Set<GarminSyncState>();
    public DbSet<Gear> Gear => Set<Gear>();
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<ActivityStream> ActivityStreams => Set<ActivityStream>();
    public DbSet<ActivityLap> ActivityLaps => Set<ActivityLap>();
    public DbSet<ActivityBestEffort> ActivityBestEfforts => Set<ActivityBestEffort>();
    public DbSet<DailyHealth> DailyHealth => Set<DailyHealth>();
    public DbSet<DailyTrainingLoad> DailyTrainingLoad => Set<DailyTrainingLoad>();
    public DbSet<AiInsight> AiInsights => Set<AiInsight>();
    public DbSet<AthleteProfile> AthleteProfiles => Set<AthleteProfile>();
    public DbSet<RaceGoal> RaceGoals => Set<RaceGoal>();
    public DbSet<PersonalRecord> PersonalRecords => Set<PersonalRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("pgcrypto");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DatilyDbContext).Assembly);
    }
}
