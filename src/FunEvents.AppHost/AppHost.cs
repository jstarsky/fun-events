// Aspire starts everything the API needs: a Postgres container, then the API.
// Run: dotnet run --project src/FunEvents.AppHost   (needs Docker)
var builder = DistributedApplication.CreateBuilder(args);

var database = builder.AddPostgres("postgres")
    .WithDataVolume()
    .AddDatabase("funeventsdb");

builder.AddDotnetProject("api", "../FunEvents.Api/FunEvents.Api.csproj")
    .WithReference(database)
    .WaitFor(database);

builder.Build().Run();
