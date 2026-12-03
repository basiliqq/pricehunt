# PriceHunt

Live shipping-price search across seven suppliers, with a searchable price history.

A user picks a route, a date range and suppliers. The server asks every selected supplier at the same time and streams each answer to the browser the moment it arrives, so the list fills in from cheapest to most expensive while suppliers are still responding. Every search and every supplier response is stored and can be filtered, sorted and paged on the History screen.

![Search screen: prices arriving, cheapest first](docs/search.png)

![History screen: every supplier response, filtered, sorted and paged by the server](docs/history.png)

**Stack:** .NET 10 (ASP.NET Core, SignalR, EF Core, SQLite) and Angular 21 (standalone components, signals, zoneless, Angular Material).

## Contents

- [Run it](#run-it)
- [Architecture](#architecture)
- [Streaming: how and why](#streaming-how-and-why)
- [Database](#database)
- [API](#api)
- [Design decisions and trade-offs](#design-decisions-and-trade-offs)
- [What I would do differently](#what-i-would-do-differently)
- [Tests](#tests)
- [Where AI was used](#where-ai-was-used)

## Run it

You need the **.NET 10 SDK** and **Node.js 20.19+, 22.12+ or 24+**. Nothing else: no database to install, no configuration, no certificates.

One command per project, from the repository root:

```bash
dotnet run --project server/src/PriceHunt.Api
```

```bash
npm start --prefix client
```

Then open **http://localhost:4200**.

- The API listens on `http://localhost:5080`. On first start it creates the SQLite file (`server/src/PriceHunt.Api/App_Data/pricehunt.db`) and its schema.
- The first `npm start` installs the client's dependencies by itself; later starts skip that step.
- The REST endpoints can be explored at `http://localhost:5080/scalar`, or with `server/src/PriceHunt.Api/PriceHunt.Api.http`.

### Without the SDK or Node: Docker

```bash
docker compose up --build
```

Then open **http://localhost:8080**. nginx serves the built Angular app and proxies `/api` and the SignalR WebSocket to the API container; the database lives on a named volume.

### The simulated suppliers

They are defined in `server/src/PriceHunt.Api/appsettings.json`, not in code. Each answers after a random 0.5 to 5 seconds with a random price.

| Supplier | Behaviour |
|---|---|
| Atlas Freight, BlueWave Lines, Cobalt Cargo, Delta Maritime, Eastwind Logistics | Always answer |
| Falcon Forwarding | Fails about 30% of the time |
| Granite Shipping | Never answers |

Because Granite Shipping never answers, a search of all seven always ends as **Timed out** after 6 seconds with "6 of 7 suppliers responded". Deselect it and the search ends as **Completed** as soon as the last supplier has answered.

## Architecture

Two projects: `server/` and `client/`.

```mermaid
flowchart LR
  subgraph client["client: Angular"]
    direction TB
    UI["Pages and components"] --> Stores["Stores (signals)"] --> Access["SearchHubClient, HistoryApi"]
  end

  subgraph api["PriceHunt.Api"]
    Hub["SearchHub (SignalR)"]
    Rest["REST controllers"]
  end

  subgraph app["PriceHunt.Application"]
    Search["PriceSearchService"]
    History["PriceHistoryService"]
    Ports[["Ports: ISupplierClient, ISearchRepository, IPriceHistoryReader"]]
  end

  subgraph infra["PriceHunt.Infrastructure"]
    Sim["SimulatedSupplierClient x 7"]
    Ef["EF Core + SQLite"]
  end

  Domain["PriceHunt.Domain"]

  Access -- "stream /hubs/search" --> Hub
  Access -- "GET /api/..." --> Rest
  Hub --> Search
  Rest --> History
  Search --> Ports
  History --> Ports
  Sim -. implements .-> Ports
  Ef -. implements .-> Ports
  app --> Domain
```

### Server

| Project | Responsibility | Depends on |
|---|---|---|
| `PriceHunt.Domain` | `Search` aggregate and `SupplierResponse`; the rules that must always hold | nothing |
| `PriceHunt.Application` | The two use cases (`PriceSearchService`, `PriceHistoryService`), validation, and the ports they need | Domain |
| `PriceHunt.Infrastructure` | Adapters behind the ports: EF Core + SQLite, the simulated suppliers | Application |
| `PriceHunt.Api` | Composition root: SignalR hub, REST controllers, wire contracts, mapping, error handling | Application, Infrastructure |

The dependency rule is enforced by project references, not by convention: the application layer cannot reference EF Core, SignalR or ASP.NET Core because those packages are simply not available to it. Each layer registers itself (`AddApplication`, `AddInfrastructure`), and `Program.cs` is the only place that knows about all of them.

**Models and mapping.** A model gets a second type only where the two really differ, and then the transition between them has exactly one home:

| Transition | Where | How |
|---|---|---|
| History query string to application query | `Api/Mapping` | `request.ToQuery()`: reads the date-times and the enum names from text |
| Search events and suppliers to wire items | `Api/Mapping` | `searchEvent.ToDto()`, `supplier.ToDto()` |
| Application input to entity | Domain | the aggregate's factory and methods (`Search.Start`, `RecordQuote`) |
| Entity to table | `Infrastructure/Persistence/Configurations` | `IEntityTypeConfiguration` and value converters |
| Tables to a history row | `PriceHistoryReader` | a LINQ projection that becomes one SQL statement |

Two shapes cross the API boundary without a copy. The hub reads a search request straight into the application's `SearchCriteria`, and `GET /api/history` returns the application's page of `PriceHistoryItem` rows as it is. Both are plain data made for exactly this use, with nothing in them to hide from the client, and a DTO would only repeat every field. A search event does get a wire type of its own, because on the wire it is different: it names its type, carries the supplier as an id and a name, and gives times in whole milliseconds. The domain's entities never cross the boundary; its two status enums do, as text.

Mapping is written by hand. There are three small mappings, the compiler checks them, and there is nothing to configure or to go wrong at run time.

### Client

```
client/src/app
├─ features/
│  ├─ search/          data (hub client, models) -> state (store + pure reducer) -> ui (form, progress, list)
│  └─ history/         data (HTTP API, models)   -> state (store)                -> ui (filters, table)
└─ shared/             what both screens use: supplier catalogue and select, duration pipe, date helpers
```

Each feature has the same three layers. Components in `ui/` are presentational: they take inputs and emit outputs and know nothing about SignalR or HTTP. The page component of a feature connects them to the store.

A file is in `shared/` only if both screens use it. What one screen alone needs stays with that screen, even when it could be reused, like the FLIP list directive of the results list.

### Where to find what

Server paths are under `server/src/`, client paths under `client/src/app/`.

| Requirement | Server | Client |
|---|---|---|
| Ask every supplier at once and stream each answer as it arrives | `PriceHunt.Application/Searching/PriceSearchService.cs`, `PriceHunt.Api/Hubs/SearchHub.cs` | `features/search/data/search-hub-client.ts`, `features/search/state/search-store.ts` |
| Cheapest first, without flicker or jumps | none: the order is the client's job | `features/search/state/search-reducer.ts`, `features/search/ui/results-list.*`, `features/search/ui/flip-list.ts` |
| The 6-second limit, a failing supplier, cancelling a search | `PriceSearchService.cs`, `PriceHunt.Api/Hubs/ActiveSearch.cs`, `PriceHunt.Infrastructure/Suppliers/SimulatedSupplierClient.cs` | `search-store.ts`: unsubscribing is the cancellation |
| Every search and every answer is stored | `PriceHunt.Domain/Searches/Search.cs`, `PriceHunt.Infrastructure/Persistence/SearchRepository.cs`, `PriceHunt.Api/Hubs/SearchDrain.cs` | none |
| History filtered, sorted and paged by the server | `PriceHunt.Api/Controllers/HistoryController.cs`, `PriceHunt.Application/History/PriceHistoryService.cs`, `PriceHunt.Infrastructure/Persistence/PriceHistoryReader.cs` | `features/history/state/history-store.ts`, `features/history/data/history-api.ts`, `features/history/ui/` |

## Streaming: how and why

### How

The search is a **SignalR server-to-client stream**. The browser invokes the hub method `Search` on `/hubs/search`; the method returns an `IAsyncEnumerable` and every item is sent as soon as it is produced.

```mermaid
sequenceDiagram
  participant B as Browser
  participant H as SearchHub
  participant S as PriceSearchService
  participant P as Suppliers
  participant D as SQLite

  B->>H: stream Search(criteria)
  H->>S: SearchAsync(criteria, token)
  S-->>B: started (search id, suppliers, time limit)
  S->>P: GetQuoteAsync x N, all at once, same token
  loop as each supplier answers
    P-->>S: price or error
    S-->>B: quote or failure
  end
  Note over S: everyone answered, or 6 s passed, or cancelled
  S-->>B: ended (completed or timedOut)
  S->>D: one transaction: search + responses
  S-->>B: stream completes
```

The core is one method, `PriceSearchService.RunAsync`:

- **Nothing waits for everything.** All supplier calls start together. `Task.WhenEach` hands them back in completion order, and each answer is yielded immediately.
- **A failure stays where it happened.** Every supplier call is wrapped so that it always completes with a result (a price, a failure, or nothing when it was cut short) and never throws. One supplier's exception cannot reach the others or the stream. An answer that is not a usable price (zero, negative, or less than a cent) is treated the same way: that supplier is recorded as failed and the search goes on. The price is rounded to cents once, at this boundary, so the browser is shown exactly what is stored.
- **The 6-second limit.** One `CancellationTokenSource` with a 6-second timer is linked with the caller's token, and that linked token goes into every supplier call. When the timer fires, the calls still running are cancelled, the search is finished with what it has, and the client gets `ended` with status `timedOut`. `WaitAsync(token)` makes the limit binding even for a supplier adapter that ignores its token.
- **Cancellation reaches the suppliers.** When the browser disposes the stream, SignalR sends a `CancelInvocation` message and cancels the token passed to the hub method. A dropped connection does the same. That token is the caller's half of the linked token above, so it reaches every supplier call still in flight.
- **Starting a new search cancels the previous one, twice over.** The client unsubscribes from the old stream before it starts the new one. Independently, the hub allows one active search per connection (`ActiveSearch`) and cancels the old one itself, so the guarantee does not depend on the client behaving.

### Stale results cannot appear

A result of an old search can never show up in a new one. Three things stand in the way:

1. `SearchStore.search()` unsubscribes from the previous stream first. After `unsubscribe()` RxJS delivers nothing more to that subscriber. This alone is enough.
2. Unsubscribing disposes the SignalR stream; the client library drops any item that still arrives for a disposed invocation, and the server cancels the search itself.
3. Every `quote`, `failure` and `ended` event carries its `searchId`, and the reducer ignores those of any search but the current one. This is a second line of defence rather than a guard that stands alone: the reducer learns the current id from the first `started` event it is given, so it is the first two that keep an old search's `started` away.

### No flicker, no jumps

- **One row per supplier, from the first moment.** A row starts as "waiting" and later shows a price, an error or "no response". The number of rows never changes, and every row has the same fixed height, so the list never changes size and nothing below it moves.
- **Rows are moved, not rebuilt.** `@for (...; track row.supplierId)` makes Angular keep each row's DOM node and only move it when the order changes. An E2E test tags the nodes at the start and checks the same nodes are there at the end.
- **Moves are animated.** A small directive (`FlipList`) applies the FLIP technique with the Web Animations API: after a re-order, each row that moved glides from its old position to its new one. Only `transform` is animated, an interrupted animation continues from where the row actually is, and `prefers-reduced-motion` is respected.
- **Equal prices never swap.** The sort is stable.
- **Only an arriving answer is highlighted.** A row is tinted briefly when its supplier answers. Rows that go back to "waiting" when the next search starts, or are closed when a search is cancelled or runs out of time, have received nothing and do not flash.

### Why SignalR

The requirement is a one-way stream that the client must be able to cancel, with cancellation reaching the supplier calls. SignalR fits that precisely:

- **Streaming is a first-class feature.** A hub method returns `IAsyncEnumerable<T>`; framing, completion and error reporting are the framework's job.
- **Cancellation is part of the protocol.** Disposing the client-side subscription cancels the server-side `CancellationToken`. I did not have to design a cancel message or rely on the server noticing a closed TCP connection through however many proxies sit in between.
- **A connection has an identity.** That is what makes the server-side "one active search per connection" rule possible.
- **One connection for all searches**, with automatic reconnect and transport fallback (WebSockets, then Server-Sent Events, then long polling) for networks that block WebSockets.

It has real costs, and for this problem the alternatives are close:

| Option | For | Against |
|---|---|---|
| **SignalR** (chosen) | Streaming and cancellation built in; connection identity; reconnect and transport fallback | A client library (about 48 kB minified); stateful connections, so scaling out needs sticky sessions; not plain HTTP, so harder to try with `curl` |
| **Server-Sent Events** (`POST` returning `text/event-stream`, read with `fetch`) | Plain HTTP; one request is one search, and closing it is the cancellation; no library; .NET 10 has `TypedResults.ServerSentEvents` | Cancellation depends on the disconnect being noticed through every proxy; a small SSE parser to write on the client; no connection identity |
| **Fetch streaming of NDJSON** | Simplest wire format | Same as SSE, without the standard content type that proxies know not to buffer |
| **Raw WebSockets** | Full control | Framing, a cancel message, reconnects and fallback would all be mine to write: SignalR without the tested parts |
| **Polling** | Works everywhere | Not streaming: latency or load, pick one, and cancellation becomes a separate endpoint |

SSE over `fetch` is the leanest design that satisfies the requirements, and I would consider it first for a public API. I chose SignalR because explicit, protocol-level cancellation is the heart of this assignment and it is exactly what SignalR provides.

## Database

SQLite, through EF Core. The schema is created by a migration that the API applies on startup, so there is nothing to run by hand.

```mermaid
erDiagram
  Searches ||--o{ SupplierResponses : "has"
  Searches {
    TEXT Id PK "GUID v7, generated by the application"
    TEXT FromLocation "case-insensitive (NOCASE)"
    TEXT ToLocation "case-insensitive (NOCASE)"
    TEXT FromDate "yyyy-MM-dd"
    TEXT ToDate "yyyy-MM-dd"
    TEXT SupplierIds "JSON array: the selected suppliers"
    INTEGER StartedAt "Unix milliseconds, UTC"
    INTEGER DurationMs
    TEXT Status "Completed, TimedOut or Cancelled"
  }
  SupplierResponses {
    INTEGER Id PK "autoincrement"
    TEXT SearchId FK "cascade delete"
    TEXT SupplierId
    TEXT SupplierName "snapshot, case-insensitive"
    TEXT Status "Succeeded, Failed or TimedOut"
    INTEGER Price "in cents; NULL unless Succeeded"
    INTEGER ResponseTimeMs
    INTEGER RespondedAt "Unix milliseconds, UTC"
    TEXT Error "NULL unless Failed"
  }
```

**`Searches`**: one row per search, with its parameters, timestamp and final status.

**`SupplierResponses`**: one row per supplier per search. A failure is a row with status `Failed` and the error text. A supplier that did not answer before the deadline is a row with status `TimedOut`. When a search is cancelled, suppliers that had not answered get no row: they were cut off, which says nothing about them.

**Indexes and constraints**

| | Purpose |
|---|---|
| `UNIQUE (SearchId, SupplierId)` | One answer per supplier per search; its leading column also serves the foreign key |
| `(RespondedAt)` | History by date range, newest first |
| `(SupplierId, RespondedAt)` | History narrowed to a few suppliers |
| `CHECK ((Status = 'Succeeded') = (Price IS NOT NULL))` | A price exists exactly when the supplier succeeded |

**Choices forced by SQLite.** SQLite has no date, decimal or interval types, and EF Core cannot translate comparison or ordering of `DateTimeOffset` or `TimeSpan` for it. Since the history must be filtered by date and sorted by date, price and response time *in the database*, those columns are stored in forms that sort and index natively:

- timestamps as Unix milliseconds (`INTEGER`), through a value converter;
- money as integer cents, the usual way to store money exactly;
- durations as integer milliseconds;
- enums as text, so the data stays readable in any SQLite browser.

The converters are applied model-wide in `ConfigureConventions`, so no entity configuration can forget them.

The database runs in write-ahead-log mode, which EF Core turns on when it creates a SQLite file, so the history can be read while a search is being written.

**Supplier names are a snapshot.** Suppliers are adapters defined in configuration, not rows a user manages, so there is no `Suppliers` table. A history row records the name the supplier had at the time; history is a log of facts and should not change when a supplier is renamed.

**Case-insensitive means the letters A to Z.** Routes and supplier names are sorted with SQLite's built-in `NOCASE` collation and filtered with `LIKE`, and both fold ASCII letters only: `shanghai` finds `Shanghai`, but `київ` does not find `Київ`. Matching that ignores case in every alphabet would need SQLite's ICU extension or a normalised search column.

## API

### Search: SignalR hub `/hubs/search`

Streaming method `Search(request)`:

```jsonc
// request
{
  "fromLocation": "Shanghai",
  "toLocation": "Rotterdam",
  "fromDate": "2026-12-10",
  "toDate": "2026-12-20",
  "supplierIds": ["atlas-freight", "delta-maritime"]   // omit or null for all suppliers
}
```

```jsonc
// stream items, in order
{ "type": "started", "searchId": "0193…", "startedAt": "2026-12-01T09:00:00+00:00", "timeoutMs": 6000,
  "suppliers": [{ "id": "atlas-freight", "name": "Atlas Freight" }, …] }

{ "type": "quote",   "searchId": "0193…", "supplierId": "delta-maritime", "supplierName": "Delta Maritime",
  "price": 1082.91, "responseTimeMs": 1120 }

{ "type": "failure", "searchId": "0193…", "supplierId": "falcon-forwarding", "supplierName": "Falcon Forwarding",
  "reason": "Falcon Forwarding is temporarily unavailable.", "responseTimeMs": 2310 }

{ "type": "ended",   "searchId": "0193…", "status": "completed", "respondedCount": 2, "supplierCount": 2,
  "durationMs": 2315 }   // status: "completed" | "timedOut"
```

An invalid request fails the invocation with a readable message, before anything is streamed. `ended` is sent the moment the search is over; the stream completes right after it, once the search has been stored. A cancelled search completes the stream without `ended`.

### REST

| Endpoint | |
|---|---|
| `GET /api/suppliers` | The suppliers that can be searched and filtered by |
| `GET /api/history` | Past supplier responses, filtered, sorted and paged on the server |
| `GET /health` | Liveness |

`GET /api/history` parameters, all optional:

| Parameter | Meaning |
|---|---|
| `from`, `until` | The period as ISO 8601 date-times, for example `2026-12-01T00:00:00Z`: `from` is included, `until` is not. A value without an offset is read as UTC; in an offset, write `+` as `%2B`. Either end may be left out |
| `supplierIds` | Repeat for several suppliers. Omit for all |
| `fromLocation`, `toLocation` | "Contains", ignoring the case of the letters A to Z |
| `status` | `succeeded`, `failed`, `timedOut`. Repeat for several |
| `sortBy` | `date` (default), `route`, `supplier`, `price`, `responseTime`, `status` |
| `sortDirection` | `asc` or `desc` (default) |
| `page`, `pageSize` | 1-based page, 1 to 100000, default 1; page size 1 to 100, default 20 |

The response is `{ "items": […], "page": 1, "pageSize": 20, "totalCount": 137 }`. Invalid parameters produce a `400` problem document (RFC 9457) listing the errors per field.

## Design decisions and trade-offs

**A search is stored once, when it ends.** The pipeline keeps the search in memory while it runs and writes it, with all its responses, in one transaction at the end. The hot path that streams prices never touches the database, each search costs one small write (which matters for single-writer SQLite), and only final statuses are ever stored. The write uses `CancellationToken.None` on purpose: when the client has cancelled, its token is already signalled, yet the search, now `Cancelled`, still has to be recorded. The price is that a process that dies mid-search loses that search. With a 6-second maximum I accepted that.

**A graceful shutdown waits for the searches in flight.** On Ctrl+C or `docker stop`, SignalR cancels the running streams but does not wait for them, so the host could exit while a cancelled search was still being written. A small hosted service (`SearchDrain`) counts the running streams and holds the shutdown until each of them has stored its search, as `Cancelled` with the answers it had, or until the host's shutdown timeout (30 seconds by default) runs out.

**`ended` is sent before the write.** The 6-second limit is a promise to the user, so it must not depend on how quickly the database answers: the client is told the moment the search is over, and the search is stored immediately afterwards. The stream itself completes only after the write, so for an API client "stream completed" means "stored". I started with the opposite order and measured it: the first write after startup takes about 0.3 seconds while EF Core warms up, which made the first search last 6.3 seconds.

**A failure to store never becomes the user's problem.** If the write fails, it is logged and the stream still ends normally: the user already has the prices.

**The domain protects its own rules.** `Search` allows only selected suppliers to answer, each at most once, and nothing after it has finished. The pipeline cannot record an inconsistent search even if it has a bug.

**The rules of each use case are checked in one place**, in the application layer, and both transports report a broken rule in their own way: REST as a `400` problem document, SignalR as a hub error with the same message. Reading the wire format is the API layer's job: a number that cannot be bound is answered by the framework, and enum names and date-times in the query string are parsed by the mapper and reported through the same exception as a broken rule, so a caller sees one shape of error. These are separate steps, and each reports everything it finds: a history request with a misspelt `sortBy` and a `pageSize` of 1000 is told about `sortBy` first and about `pageSize` on the next attempt. Search validation runs eagerly, before the stream starts, because an iterator method executes nothing until it is enumerated.

**The two REST endpoints are controllers.** `SuppliersController` and `HistoryController` are thin: an action reads the request, calls one application service and returns what it gets, mapped where the wire shape differs. Minimal APIs would serve two `GET` routes equally well, and the first version used them; I chose controllers for their familiar structure: one class per resource, attribute routing and the `[ApiController]` conventions. A value that cannot be bound, such as `page=abc`, is answered by the framework with the same kind of `400` problem document as a broken rule, and every query parameter states its wire name, so the OpenAPI document and a binding error say `pageSize`, as the JSON does, and not `PageSize`. The price is a second set of JSON options: MVC has its own, apart from the ones the OpenAPI document and the problem details use, and `Program.cs` configures both with the same method.

**Stateless services are singletons; database contexts are short-lived.** A pooled `IDbContextFactory` hands out a context per operation, so no `DbContext` lives as long as a 6-second stream does.

**Time is injected.** Everything uses `TimeProvider`, so the unit tests run the 6-second deadline in virtual time, with no sleeping, and durations are measured with the monotonic clock rather than by subtracting wall-clock times.

**Sorting and paging are done by the server.** The table shows exactly the page it is given. Paging is offset-based because the screen needs "sort by any column" and "go to page N"; a unique tie-breaker (the id) keeps pages from overlapping.

**Dates in the history filter are the user's days.** A search made at 00:30 in Tel Aviv belongs to "today" for that user, although in UTC it was yesterday. Only the browser knows for certain when its user's day starts, so it turns the chosen days into two instants (local midnight of the first day, local midnight after the last) and the API filters by a half-open period: `from` included, `until` excluded. The server compares timestamps and needs no time-zone data at all. My first version sent the days together with the browser's IANA zone name and converted them on the server; a review showed that this answers `400` whenever the server's time-zone data does not know a name the browser uses, which does happen on Windows.

**No MediatR, AutoMapper, generic repository or NgRx.** Two use cases do not need a mediator between a hub and a service, and three mappings do not need a mapping library (both libraries also moved to a commercial licence in 2025). EF Core's `DbSet` already is a repository, so the application gets two narrow ports that say exactly what it needs instead of an `IRepository<T>`. On the client, signals hold the state and RxJS handles the two places where streams matter.

**Signals for state, RxJS where something is a stream.** A search is an observable: subscribing starts it on the server and unsubscribing cancels it there. The history store keeps its query in one signal and loads a page with a plain `subscribe`. Before each request it unsubscribes from the previous one, which cancels it, so the answer to a query the user has already replaced can never arrive late and overwrite a newer one. An earlier version built the same thing from `toObservable`, `switchMap` and `scan`; it behaved the same and was harder to read. `httpResource` would need less code still, but it is marked experimental in Angular 21, so I used the stable APIs.

**Versions.** .NET 10 is the current LTS. I chose Angular 21 (LTS) over 22 because it runs on Node 20.19+, 22.12+ and 24, while Angular 22 needs Node 22.22+ or 24.15+: the project should start on a reviewer's machine without upgrading Node. For the same reason the server's analyzer rule set is pinned to .NET 10's (`AnalysisLevel`): with warnings treated as errors, a newer SDK must not fail the build just because it brings new rules.

## What I would do differently

With more time, or for production:

- **Resilience per supplier.** Real adapters would get their own timeout, retry and circuit breaker (for example with `Microsoft.Extensions.Resilience`), so a supplier that is down stops being called for a while instead of costing every search its full wait.
- **Decouple persistence from the stream.** Hand finished searches to a background writer through a channel or an outbox. A failed write could then be retried, and the stream would not stay open for the write.
- **Keyset pagination** for the history once it is large; offset paging gets slower with depth.
- **Locations as reference data.** Free text is enough here. Real routes would use UN/LOCODE ports with an indexed id, which also makes the route filter index-friendly; today it is a `LIKE '%…%'` scan.
- **Scale-out.** SignalR connections are stateful. More than one API instance needs sticky sessions (or WebSockets only, without negotiation). No backplane is required, because a stream only ever talks to the connection that started it.
- **Authentication and rate limiting.** A search fans out to seven suppliers, so an anonymous endpoint is an amplifier.
- **Observability.** OpenTelemetry traces across the fan-out and metrics per supplier (latency, failure rate, timeouts): the data in `SupplierResponses` is exactly what an operations dashboard would want.
- **Currency.** Prices are plain USD amounts. Real quotes need a currency and a conversion policy before they can be compared.
- **The history filters in the URL**, so a filtered view can be bookmarked and shared.
- **Many more suppliers.** With hundreds instead of seven I would batch UI updates per animation frame and virtualise the list.
- **CI** running the three test suites on every push.

## Tests

| Suite | Count | What it covers | Run |
|---|---|---|---|
| Server unit tests | 73 | The search pipeline in virtual time (ordering, failure isolation, an unusable price, deadline, cancellation, a supplier that ignores cancellation, a failing database), validation, the domain rules, the simulator and its configuration | `dotnet test` in `server/` |
| Server integration tests | 48 | The real application in memory with a real SignalR client over WebSockets and a real SQLite file: streaming, storing, deadline, closing the stream, losing the connection, a new search cancelling the old one, stopping the host in the middle of a search; every history filter, every sortable column, paging, validation | same command |
| Client unit tests | 73 | The search reducer (ordering, progress, final states, stale events), the stores, the search form's dates, DOM node reuse and highlighting on re-ordering, the history filters and the history query string | `npm test` in `client/` |
| End-to-end tests | 8 | Both projects together in a real browser with real timings: prices appearing gradually and always in order, DOM nodes surviving re-ordering, completion, replacing and cancelling a search (cross-checked against what was stored), history filtering by route, supplier, outcome and date, sorting and paging | `npm run e2e` in `client/` |

The E2E suite needs a browser once: `npx playwright install chromium` in `client/`. It starts the API (with a throw-away database) and the client itself if they are not already running; an API that is already running is reused, together with whatever database it has.

## Where AI was used

AI tools are allowed for this assignment and I used one throughout: **Claude Code** (Anthropic), running as a coding agent on my machine.

- **Planning.** The agent read the assignment and proposed an architecture and a plan. The choices it put to me, I made: .NET 10 with Angular 21 LTS; SignalR for streaming (the agent recommended Server-Sent Events over `fetch`, and I chose SignalR); explicit mapping and plain application services rather than AutoMapper and MediatR; Docker Compose and Playwright as additions.
- **Implementation.** The code of both projects, the EF Core migration, the tests, the Docker files and this README were written by the agent following that plan.
- **Verification.** The agent ran the builds and the test suites, drove the application in a browser (live search, replacing and cancelling a search, history), checked the API logs for cancellation, and built and smoke-tested the Docker setup.
- **Review.** Before submitting I had the finished solution reviewed by three independent reviewer agents, each in its own context and without seeing the others' findings or the author's notes, and a coordinating pass checked their findings against the code. I decided which findings to fix. The fixes and their tests were again written by the agent: a search in flight is now stored when the server is stopped, a supplier's unusable price fails only that supplier, the history period is computed by the browser instead of relying on the server's time-zone data, and typed dates in the search form validate correctly. All four test suites were run again after the fixes.
- **Controllers.** The agent had written the two REST endpoints as Minimal APIs and, when I asked, recommended keeping them. I chose controllers. The agent rewrote the endpoints and ran the server tests and the end-to-end suite again.
- **Simplification.** A second round of three independent reviewer agents looked only for what could be simpler: the logic, the classes, the paging and the folder structure. A coordinating pass checked their findings against the code and grouped them into three packages, and I had all three applied. The agent removed the types that only copied another type (two response DTOs, a request DTO and a second history query), merged the two shutdown classes into one, rewrote the history store without its RxJS pipeline, and moved the client's files so that `shared/` holds only what both screens use. It also fixed the defects the reviewers met on the way: an empty table under an error message, a filter change that reloaded the table for nothing, and a highlight that made the best-price row blink. All four test suites were run again.

Documentation lookups were also done by the agent, against the current .NET, EF Core, Angular and Angular Material documentation.
