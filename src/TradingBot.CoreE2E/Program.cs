using TradingBot.CoreE2E;

var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__TradingBotDb");
var exitCode = await new CoreE2EApplication(new ResearchDatasetReader()).ExecuteAsync(
    connectionString,
    Console.Out);
return exitCode;
