using Splitwise;
using Splitwise.Models;

// Lists your friends with balances and your latest expenses. Published with Native AOT (see ConsoleNoDi.csproj),
// so it also shows that the client works without reflection.
//
//   set SPLITWISE_API_KEY=<your key>     (PowerShell: $env:SPLITWISE_API_KEY = "<your key>")
//   dotnet run --project samples/ConsoleNoDi

var apiKey = Environment.GetEnvironmentVariable("SPLITWISE_API_KEY");
if (string.IsNullOrWhiteSpace(apiKey))
{
    Console.Error.WriteLine("Set the environment variable SPLITWISE_API_KEY to your personal API key.");
    Console.Error.WriteLine("Create one at https://secure.splitwise.com/apps (open your app, then \"Generate API key\").");
    return 1;
}

using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancel.Cancel();
};

using var splitwise = new SplitwiseClient(new SplitwiseClientOptions { ApiKey = apiKey, UserAgent = "ConsoleNoDi-Sample/1.0" });

try
{
    var me = await splitwise.Users.GetCurrentAsync(cancel.Token);
    Console.WriteLine($"Signed in as {me.FirstName} {me.LastName} ({me.Email}), default currency {me.DefaultCurrency}.");

    Console.WriteLine();
    Console.WriteLine("Friends you are not settled up with:");
    foreach (var friend in await splitwise.Friends.ListAsync(cancel.Token))
    {
        var open = friend.Balance.Where(b => b.Amount != 0).ToList();
        if (open.Count > 0)
        {
            Console.WriteLine($"  {friend.FirstName} {friend.LastName}: {string.Join(", ", open.Select(Format))}");
        }
    }

    Console.WriteLine();
    Console.WriteLine("Your latest expenses:");
    foreach (var expense in await splitwise.Expenses.ListAsync(new ExpenseQuery { Limit = 5 }, cancel.Token))
    {
        Console.WriteLine($"  {expense.Date:yyyy-MM-dd}  {expense.Cost,10:0.00} {expense.CurrencyCode}  {expense.Description}");
    }
    return 0;
}
catch (SplitwiseAuthenticationException)
{
    Console.Error.WriteLine("Splitwise rejected the API key.");
    return 1;
}
catch (SplitwiseApiException exception)
{
    Console.Error.WriteLine($"Splitwise request failed (HTTP {(int)exception.StatusCode}): {exception.Message}");
    return 1;
}
catch (OperationCanceledException) when (cancel.IsCancellationRequested)
{
    return 130;
}

// Positive: they owe you. Negative: you owe them.
static string Format(Balance balance) =>
    balance.Amount > 0 ? $"owes you {balance.Amount:0.00} {balance.CurrencyCode}" : $"you owe {-balance.Amount:0.00} {balance.CurrencyCode}";
