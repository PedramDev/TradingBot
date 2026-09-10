using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Research.Infrastructure.Persistence;

public sealed class ResearchDbContextDesignFactory : IDesignTimeDbContextFactory<ResearchDbContext>
{
    public ResearchDbContext CreateDbContext(string[] args)
    {
        var options = ResearchDbContextConfiguration.ConfigureTradingBotDatabase(
            new DbContextOptionsBuilder<ResearchDbContext>()).Options;
        return new ResearchDbContext(options);
    }
}
