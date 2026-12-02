using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Labka.Data;

public sealed class EnergyDbContextFactory : IDesignTimeDbContextFactory<EnergyDbContext>
{
    public EnergyDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Energy")
            ?? "Data Source=/tmp/trpz-energy.db";

        var optionsBuilder = new DbContextOptionsBuilder<EnergyDbContext>();
        optionsBuilder.UseSqlite(connectionString);

        return new EnergyDbContext(optionsBuilder.Options);
    }
}
