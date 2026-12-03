# FunEvents – Ticket sales architecture (Part 1)

A 15-minute read. It describes how FunEvents can sell tickets through its website, its offices
around the world and its partners, and how the prototype in this repository fits in.

## 1. What the system must do

| Need | What it means |
|---|---|
| Sell tickets on several channels | FunEvents website (main channel), FunEvents customer-service offices worldwide, partners' websites, offices and point-of-sale apps |
| Never oversell | A seat is sold once, even when thousands of people buy at the same second |
| Survive on-sale peaks | A big concert goes on sale at 10:00 and traffic grows 100× for a few minutes |
| Let partners customise | Partners want the FunEvents catalogue and checkout inside their own portal or point-of-sale app, with their own look |
| Take payments safely | Card, wallet and other methods, through payment providers; no double charges; refunds; reconciliation |
| Work worldwide | Offices in many time zones and currencies; the service must be available 24/7 |

**What makes it hard:** inventory is shared and limited, demand arrives in peaks, and many channels
(some outside our control) sell the same seats at the same time.

## 2. Main idea: one sales core, every channel is a client

There is **one sales core** that owns events, seats, reservations and payments, and **one public
API** in front of it. The FunEvents website, the office app and the partners do not have their own
ticket logic: they are all *clients* of that API. This gives one source of truth for seats and the
same rules on every channel.

```mermaid
flowchart LR
    buyer([Buyer]) --> web[FunEvents website]
    clerk([Office clerk]) --> office[Office / box-office app]
    pbuyer([Partner's customer]) --> partner[Partner portal or POS]
    pbuyer --> widget[FunEvents widget<br/>inside the partner site]

    web --> gw[API gateway<br/>auth, rate limits, quotas]
    office --> gw
    widget --> gw
    partner --> gw

    gw --> core[FunEvents sales core]
    core --> psp[(Payment providers<br/>PSP)]
    core --> mail[Email / tickets]
    core -. webhooks .-> partner
```

## 3. Main components

```mermaid
flowchart TB
    subgraph Edge
        cdn[CDN + WAF]
        gw[API gateway]
        queue[Virtual waiting room<br/>for on-sale peaks]
    end

    subgraph Core["Sales core (.NET, Minimal APIs)"]
        catalog[Catalog<br/>events, venues, prices]
        inventory[Inventory<br/>seats and holds]
        orders[Reservations and orders]
        payments[Payments<br/>one adapter per PSP]
        partners[Partner management<br/>keys, webhooks, branding]
    end

    subgraph Data
        pg[(PostgreSQL<br/>source of truth)]
        cache[(Redis<br/>catalog cache)]
        bus[[Message broker<br/>RabbitMQ / Service Bus]]
    end

    cdn --> gw --> queue --> Core
    catalog --> cache
    inventory --> pg
    orders --> pg
    orders --> bus
    payments --> bus
    bus --> notify[Notifications<br/>email, tickets, partner webhooks]
    bus --> reporting[Reporting and reconciliation]
```

- **Catalog**: read-heavy and cacheable (CDN + Redis). It can be slightly out of date.
- **Inventory**: write-heavy and must be exact. It is always read from and written to PostgreSQL.
- **Reservations and orders**: the life of a purchase (hold → paid → ticket issued, or released).
- **Payments**: one **adapter per payment provider** behind one interface. A new method or provider
  is a new adapter, not a change in the core.
- **Partner management**: API keys, quotas, branding and webhook subscriptions per partner.
- **Message broker**: after a sale, slow work (emails, PDF tickets, partner webhooks, accounting)
  happens asynchronously, so the purchase stays fast.

Inside the sales core the code follows **Clean / hexagonal architecture**: business rules in the
centre, with no knowledge of HTTP, databases or providers; adapters around it (the prototype shows this,
see section 10).

## 4. Purchase flow

```mermaid
sequenceDiagram
    actor B as Buyer (any channel)
    participant API as Sales API
    participant DB as PostgreSQL
    participant PSP as Payment provider
    participant BUS as Message broker

    B->>API: POST /events/{code}/reservations (Idempotency-Key)
    API->>DB: UPDATE seats = seats - N WHERE seats >= N (atomic)
    API->>DB: INSERT reservation (Held, expires in 10 min)
    API-->>B: 201 reservation Held
    B->>API: POST /reservations/{id}/confirm
    API->>PSP: charge (idempotency key = reservation id)
    PSP-->>API: approved (or 3-D Secure challenge first)
    API->>DB: UPDATE reservation SET Confirmed WHERE status = Held
    API->>BUS: ReservationConfirmed
    API-->>B: 200 Confirmed
    BUS-->>B: email with tickets
    Note over API,DB: Not paid in 10 min → a job marks it Expired and gives the seats back
```

## 5. Reservation states

```mermaid
stateDiagram-v2
    [*] --> Held: reserve (seats taken)
    Held --> Confirmed: payment approved
    Held --> Cancelled: buyer cancels (seats back)
    Held --> Expired: not paid in time (seats back)
    Confirmed --> Refunded: refund (future)
    Confirmed --> [*]
    Cancelled --> [*]
    Expired --> [*]
```

Only a **Held** reservation can change. Every change is a conditional update
(`... WHERE status = 'Held'`), so a payment and an expiry at the same moment cannot both win.

## 6. How partners integrate: three levels

| Level | For whom | How | Effort for the partner |
|---|---|---|---|
| 1. Branded pages | Small partners | A FunEvents checkout page with the partner's logo, colours and domain (white label) | None |
| 2. Embeddable widget | Partners with a website | A JavaScript widget (event list + checkout) inside the partner's page, configured with their key and theme | Low |
| 3. Full API + webhooks | Big partners, POS apps | The same public REST API the FunEvents website uses, plus webhooks (`reservation.confirmed`, `event.changed`, `refund.completed`…) | High, full control |

For all levels:
- **One API key / OAuth client per partner**, with scopes (catalog read, sell, refund) and quotas.
- **Seat allocations (optional):** a partner can get a quota of seats for an event, so a big partner cannot sell out an event on the other channels.
- **Webhooks are signed** (HMAC), retried with back-off, and carry an event id so the partner can ignore duplicates.
- **Versioned API** (`/v1`), with an OpenAPI contract and a sandbox with test data.

Offices work like level 3: an internal app on the same API, with a `BoxOffice` channel and staff
permissions (for example: cash payment, reprint tickets).

## 7. Inventory and concurrency: never oversell

- Seats are taken with **one atomic SQL update**:
  `UPDATE events SET available = available - N WHERE code = @code AND available >= N`.
  If it changes 0 rows, there are not enough seats. Postgres locks the row, so concurrent buyers
  queue for a few milliseconds and each one sees what the previous one left.
- **Why not read, then write?** Two requests could both read "1 seat left" and both sell it. The
  atomic update makes the check and the change one step, so this race cannot happen.
- A **check constraint** (`available >= 0`) is the last safety net.
- **Holds expire** (10 minutes in the prototype), so abandoned checkouts give their seats back.
- **Idempotency keys** on writes: a retried request returns the first result instead of reserving
  again (unique index in the database).
- **Numbered seats** (a real venue map) use the same idea per seat: `UPDATE seats SET held_by = @r WHERE id IN (...) AND held_by IS NULL`.
- **On-sale peaks** for very large events: a virtual waiting room lets people in at the rate the
  system can serve, and the event's inventory can be split in buckets (sections) to spread the locks.

## 8. Payments

- **Payment gateway port + one adapter per provider** (PSP). The core asks "charge this amount for
  this reservation" and does not know which provider does it. Several providers can be used for
  different countries or methods (card, wallet, bank transfer, local methods), and as fallback.
- **Flow:** authorize → (3-D Secure 2 if needed) → capture on confirmation; void if the hold is lost;
  refund for a cancelled confirmed order.
- **Never charge twice:** the reservation id is sent to the provider as its idempotency key; a
  confirmed reservation returns its existing payment instead of charging again.
- **Provider webhooks** confirm payments that finish asynchronously (bank transfers, some wallets).
  They are verified (signature), stored, and processed idempotently.
- **Reconciliation:** a daily job compares our confirmed orders with the provider's settlement
  reports and flags differences for the finance team.
- **PCI DSS:** card data never touches FunEvents servers. We use the provider's hosted fields or
  tokenization, so we only store tokens and references (this keeps the PCI scope small, SAQ A).

## 9. Security, scaling, monitoring and technology

**Security**
- Buyers: OpenID Connect (Entra External ID or similar). Partners: OAuth2 client credentials or API keys, with scopes.
- API gateway: TLS everywhere, rate limits per client, WAF and bot protection for on-sale peaks.
- Secrets in Key Vault, least-privilege managed identities, GDPR for personal data.

**Scaling**
- The API is stateless: scale out horizontally (containers).
- Catalog reads come from CDN/Redis; only inventory and orders go to the primary database.
- Read replicas for reporting; partition reservations by event or date when they grow.
- Slow work goes to the message broker, so a peak does not slow down purchases.

**Monitoring**
- OpenTelemetry traces, metrics and logs (the prototype already sends them to the Aspire dashboard).
- Business metrics: reservations per minute, payment approval rate per provider, holds expired, seats left.
- Alerts: payment error rate per provider, p95 latency, failed webhooks, reconciliation differences.
- A correlation id from the channel down to the provider, to follow any transaction.

**Technology choices**

| Choice | Why |
|---|---|
| .NET + ASP.NET Core Minimal APIs | Fast, simple endpoints; the team's stack |
| PostgreSQL | Transactions and row locks: exactly what inventory needs |
| EF Core | Productive data access; `ExecuteUpdate` for the atomic statements |
| .NET Aspire | Local orchestration, service defaults, telemetry dashboard |
| Redis, RabbitMQ / Azure Service Bus | Cache and asynchronous work |
| Azure (Container Apps / AKS, Front Door, Key Vault), Azure DevOps pipelines | Hosting, edge, secrets, CI/CD |

## 10. Key decisions and trade-offs

| Decision | Benefit | Cost |
|---|---|---|
| One sales core for all channels | One source of truth, same rules everywhere | It must be very available: it is the centre of everything |
| Hold, then pay | Buyers do not lose seats while paying | Abandoned holds block seats for a few minutes |
| Atomic update in the database (no distributed lock) | Simple and correct | One hot row per event in big on-sales (mitigated with buckets and a waiting room) |
| Asynchronous notifications | Fast purchase, peak-proof | Eventual consistency for emails and partner webhooks |
| Modular monolith first, split later if needed | Simple to build and run | Discipline needed to keep module boundaries |

## 11. How the prototype connects to this design

The prototype (Part 2) is a small version of the **sales core**:

```mermaid
flowchart LR
    client[FunEvents.Client<br/>console] -->|HTTP| http
    subgraph Api["FunEvents.Api (adapters)"]
        http[Http endpoints]
        ef[EF Core repositories]
        pay[Fake payment gateway]
        job[Expiry job]
    end
    subgraph Core["FunEvents.Core (the hexagon)"]
        uc[Use cases<br/>Reserve, Confirm, Cancel, ExpireHolds]
        dom[Domain<br/>Event, Reservation, rules]
        ports[Ports<br/>IReservationRepository, IPaymentGateway…]
    end
    http --> uc
    job --> uc
    uc --> dom
    uc --> ports
    ef -. implements .-> ports
    pay -. implements .-> ports
    ef --> pg[(PostgreSQL)]
```

- It reserves seats with the **atomic update**, **10-minute holds**, an **expiry job** and **idempotency keys**.
- Every channel would call the same endpoints; the channel is saved on each reservation.
- The payment provider is behind the `IPaymentGateway` port: a real provider is a new adapter.
- **Not in the prototype:** authentication, the waiting room, numbered seats, refunds, real payment
  providers, webhooks, the message broker and EF Core migrations.
