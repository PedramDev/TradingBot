using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TradingBot.Infrastructure.Persistence;

public sealed class DesignTimeTradingBotDbContextFactory
    : IDesignTimeDbContextFactory<TradingBotDbContext>
{
    public TradingBotDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TradingBotDbContext>()
            .UseNpgsql("Host=localhost;Database=tradingbot_design_time")
            .Options;

        return new TradingBotDbContext(options);
    }
}
