using Azure.Data.Tables;

using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

FunctionsApplicationBuilder builder = FunctionsApplication.CreateBuilder(args);
builder.ConfigureFunctionsWebApplication();

// Scores live in a "scores" table in the function app's own storage account,
// unless ScoresStorage points somewhere else.
string connection = Environment.GetEnvironmentVariable("ScoresStorage")
    ?? Environment.GetEnvironmentVariable("AzureWebJobsStorage")
    ?? "UseDevelopmentStorage=true";
builder.Services.AddSingleton(new TableClient(connection, "scores"));

builder.Build().Run();
