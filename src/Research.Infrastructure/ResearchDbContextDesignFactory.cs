using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Research.Infrastructure.Persistence;

public sealed class ResearchDbContextDesignFactory : IDesignTimeDbContextFactory<ResearchDbContext>
{
    public ResearchDbContext CreateDbContext(string[] args)
    {
        var connectionString = new Npgsql.NpgsqlConnectionStringBuilder
        {
            Host = "localhost",
            Database = "research_design_only"
        }.ConnectionString;
        var options = new DbContextOptionsBuilder<ResearchDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new ResearchDbContext(options);
    }
}
