# FunEvents

Ticket sales for **FunEvents**, a fictional company that organises concerts, theatre and other
events, and sells tickets online, in its offices around the world and through partners.

- **Part 1 – Architecture:** [docs/architecture.md](docs/architecture.md)
- **Part 2 – Prototype:** a console client that reserves tickets through a web API (this repository)

## Run it

You need the **.NET 10 SDK** and **Docker** (Docker Desktop, Rancher Desktop, Podman, or Docker
inside WSL – then run these commands inside WSL too). The first run downloads the Postgres image,
which can take a few minutes.

```bash
# 1. Start Postgres and the API with .NET Aspire (opens the Aspire dashboard link in the console)
dotnet run --project src/FunEvents.AppHost

# 2. In another terminal, reserve tickets
dotnet run --project src/FunEvents.Client -- --event ROCK-2027 --user U-1001 --quantity 2
```

The client shows the event, reserves the seats and asks if you want to pay (`y`), cancel (`c`) or
keep the hold. If you leave out `--event`, `--user` or `--quantity`, it asks for them. The API
listens on `http://localhost:5080` (change it with `--api <url>` or `FUNEVENTS_API_URL`).

**Demo data**

| Event | What to try |
|---|---|
| `ROCK-2027` | Big concert, 500 seats, 65 EUR |
| `HAMLET-2027` | Theatre play, 120 seats |
| `JAZZ-2027` | Small jazz night, only 10 seats: reserve 6, keep the hold, then try 6 again ("Only 4 seat(s) left") |
| `SOLDOUT-2027` | Sold out |
| `GALA-2026` | Already happened |

Users: `U-1001`, `U-1002`, `U-1003`. The fake payment provider declines payments above 500 EUR
(for example `--event ROCK-2027 --quantity 8` = 520 EUR, then pay): the reservation stays held.

## API

| Method | Route | What it does |
|---|---|---|
| GET | `/api/events` | All events with their available seats |
| GET | `/api/events/{code}` | One event |
| POST | `/api/events/{code}/reservations` | Holds seats. Body: `{ "userCode": "U-1001", "quantity": 2, "channel": "Online" }`. Optional header `Idempotency-Key` |
| GET | `/api/reservations/{id}` | One reservation |
| POST | `/api/reservations/{id}/confirm` | Pays the reservation (fake payment provider) |
| POST | `/api/reservations/{id}/cancel` | Cancels a held reservation and frees its seats |

Errors are [Problem Details](https://www.rfc-editor.org/rfc/rfc9457) with a `code`:
`400` invalid input, `404` unknown event, user or reservation, `402` payment declined,
`409` sold out, not enough seats, event already happened, hold expired or idempotency key reused.
The OpenAPI document is at `/openapi/v1.json`. [FunEvents.Api.http](src/FunEvents.Api/FunEvents.Api.http) has ready-to-send requests.

## The important rules

- **Never sell more seats than exist.** Seats are taken with one atomic SQL update:
  *"subtract N seats only if at least N are available"*. Reading first and writing later would let
  two buyers take the last seat. A check constraint (`AvailableSeats >= 0`) is the safety net.
- **Holds last 10 minutes.** Unpaid holds are expired by a background job that gives the seats back.
- **Idempotency.** A request sent again with the same `Idempotency-Key` returns the first
  reservation instead of creating another one (unique index in the database). Confirming twice never charges twice.
- **Maximum 8 tickets per reservation.** Settings in `src/FunEvents.Api/appsettings.json` (`Reservations` section).

## Architecture of the code

Clean / hexagonal architecture, kept small: the business rules are in the centre and know nothing
about HTTP, EF Core or payment providers.

```
src/
  FunEvents.Core/          The hexagon. Plain C#, no frameworks.
    Domain/                  Event, Reservation, User, ReservationPolicy, Errors
    Ports/                   Interfaces the core needs: repositories, IPaymentGateway
    UseCases/                ReserveTickets, ConfirmReservation, CancelReservation, ExpireHolds
  FunEvents.Api/           Adapters around the hexagon + composition root (Program.cs)
    Http/                    Minimal API endpoints (driving adapter)
    Persistence/             EF Core + PostgreSQL repositories (driven adapter)
    Payments/                Fake payment provider (driven adapter)
    Jobs/                    Background job that expires holds
  FunEvents.Contracts/     Request/response records shared by the API and the client
  FunEvents.Client/        Console client
  FunEvents.AppHost/       .NET Aspire: starts Postgres and the API
  FunEvents.ServiceDefaults/  Aspire defaults: OpenTelemetry, health checks, resilience
tests/
  FunEvents.Tests/
    Unit/                    The core with fake adapters (no database)
    Integration/             The real API on a real PostgreSQL (Testcontainers)
```

Dependencies point inwards: `Api → Core`, never `Core → Api`. To add a payment provider, write a new
`IPaymentGateway` adapter and register it in `Program.cs`; the use cases do not change.

## Tests

```bash
dotnet test
```

Integration tests start PostgreSQL in Docker with Testcontainers. They cover: a normal reservation,
unknown event or user, invalid quantity or channel, sold out, past event, not enough seats, the same
idempotency key twice, **30 buyers at the same time for 10 seats (exactly 10 succeed)**, confirm,
payment declined, confirm after expiry, cancel, and expiry of old holds.
