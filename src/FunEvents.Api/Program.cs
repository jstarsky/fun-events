using FunEvents.Api.Http;
using FunEvents.Api.Jobs;
using FunEvents.Api.Payments;
using FunEvents.Api.Persistence;
using FunEvents.Core.Domain;
using FunEvents.Core.Ports;
using FunEvents.Core.UseCases;

// Composition root: the only place that knows which adapter implements each port.
var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(); // Aspire: telemetry, health checks, resilience
builder.AddNpgsqlDbContext<FunEventsDbContext>("funeventsdb");

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

// Core settings and clock
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(builder.Configuration.GetSection("Reservations").Get<ReservationPolicy>() ?? new ReservationPolicy());

// Ports → adapters
builder.Services.AddScoped<IEventRepository, EfEventRepository>();
builder.Services.AddScoped<IUserRepository, EfUserRepository>();
builder.Services.AddScoped<IReservationRepository, EfReservationRepository>();
builder.Services.Configure<FakePaymentOptions>(builder.Configuration.GetSection("FakePayments"));
builder.Services.AddSingleton<IPaymentGateway, FakePaymentGateway>();

// Use cases
builder.Services.AddScoped<ReserveTickets>();
builder.Services.AddScoped<ConfirmReservation>();
builder.Services.AddScoped<CancelReservation>();
builder.Services.AddScoped<ExpireHolds>();

builder.Services.AddHostedService<ExpireHoldsJob>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapOpenApi();
app.MapDefaultEndpoints();
app.MapEventEndpoints();
app.MapReservationEndpoints();

await app.Services.InitializeDatabaseAsync();

app.Run();

// Lets the integration tests start the API in memory.
public partial class Program;
