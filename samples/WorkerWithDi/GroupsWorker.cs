using Splitwise;

namespace WorkerWithDi;

/// <summary>
/// Prints your groups and balances once, then stops the application.
/// </summary>
internal sealed partial class GroupsWorker(ISplitwiseClient splitwise, IHostApplicationLifetime lifetime, ILogger<GroupsWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var me = await splitwise.Users.GetCurrentAsync(stoppingToken);
            LogSignedIn(me.FirstName, me.Id);

            foreach (var group in await splitwise.Groups.ListAsync(stoppingToken))
            {
                var balances = string.Join(", ", group.Members
                    .Where(member => member.Id == me.Id)
                    .SelectMany(member => member.Balance)
                    .Select(balance => $"{balance.Amount} {balance.CurrencyCode}"));
                LogGroup(group.Name, group.Id, balances);
            }
        }
        catch (SplitwiseApiException exception)
        {
            LogFailed(exception, (int)exception.StatusCode);
        }
        finally
        {
            lifetime.StopApplication();
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Signed in as {Name} ({Id})")]
    private partial void LogSignedIn(string name, long id);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Group} ({Id}): your balance {Balance}")]
    private partial void LogGroup(string group, long id, string balance);

    [LoggerMessage(Level = LogLevel.Error, Message = "Splitwise request failed with HTTP {Status}")]
    private partial void LogFailed(Exception exception, int status);
}
