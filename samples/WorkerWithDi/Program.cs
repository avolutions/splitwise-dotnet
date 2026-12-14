using WorkerWithDi;

// Reads the "Splitwise" section of appsettings.json. Keep the API key out of the file: set it as the environment
// variable Splitwise__ApiKey, or with "dotnet user-secrets set Splitwise:ApiKey <key>".
var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSplitwiseClient(builder.Configuration.GetSection("Splitwise"));
builder.Services.AddHostedService<GroupsWorker>();

using var host = builder.Build();
await host.RunAsync();
