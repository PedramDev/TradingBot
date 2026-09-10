using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Research.Infrastructure.Persistence;

public sealed class ResearchDbContextDesignFactory : IDesignTimeDbContextFactory<ResearchDbContext>
{
    public ResearchDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ResearchDbContext>()
            .UseNpgsql("Host=localhost;Database=research_design_only;Username=unused;Password=unused")
            .Options;
        return new ResearchDbContext(options);
    }
}
