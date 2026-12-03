# Coding standards

Read by reviewers, not loaded into every session. Mechanical rules live in `.editorconfig`, `Directory.Build.props`, `Directory.Build.targets` (banned packages) and `BannedSymbols.txt` (banned APIs), where the build enforces them. These are the judgement calls.

## Structure (the default; deviations need the user's approval)
- One app project plus one test project. A second project needs a concrete reason: a second deployable (worker, function), or code genuinely shared by two apps.
- Folders per feature (`Features/Orders/...`), holding that feature's endpoints, request/response records, data access, and logic together. No `Services/`, `Repositories/`, `Interfaces/` layer folders.
- No Clean Architecture, onion, or hexagonal layering; no Application/Domain/Infrastructure projects.

## Simplicity
- Solve today's problem. Add an abstraction (interface, base class, generic, option, extension point) only when there are two real uses now, or it's an external boundary a test must fake (time, HTTP, a third-party service).
- No class that only forwards calls to another class.
- Plain methods and records over patterns. A 20-line method that reads top to bottom beats five 4-line methods you have to jump between.
- Delete dead code and unused parameters; version control remembers.

## Web APIs
- Minimal APIs only. One `MapGroup` per feature, mapped from an extension method in that feature's folder (`app.MapOrders()`).
- `TypedResults` for responses; ProblemDetails for errors; never expose exception details.
- Validate requests at the endpoint. Request and response types are records, separate from storage types.
- A generic `Result<T>` (or `Result`) is fine for expected failures (not found, validation), mapped to `TypedResults` at the endpoint. Exceptions stay for the unexpected.

## Data access
- SQL: Dapper with parameterized queries only; never build SQL from user input. Keep the SQL in the method that uses it, in the feature's folder.
- Open connections from a registered `DbDataSource` (or one small connection factory) with `await using`, one per unit of work; pass `CancellationToken` via `CommandDefinition`.
- Select named columns, never `SELECT *`. Map to records. Use `QueryUnbufferedAsync` for large streams. Make transactions explicit.
- No queries inside loops: fetch in one query (`WHERE Id = ANY(@Ids)`, `IN @Ids`) or use multi-mapping.
- Schema changes as versioned SQL scripts in the repo.
- NoSQL: the database's own SDK (Cosmos DB SDK, MongoDB.Driver, ...) with records; no ORM or repository wrapper on top.

## Modern .NET idioms
- Records for data, `required` members for mandatory initialization, primary constructors for simple dependency injection.
- Pattern matching and switch expressions over `if`/`else` chains on type or state.
- `TimeProvider` for time, `IHttpClientFactory` for HTTP, `[GeneratedRegex]` for regexes, `[LoggerMessage]` for hot-path logging, source-generated `System.Text.Json` when trimming/AOT.
- Async all the way, with `CancellationToken` passed through. Options pattern with validation on start for configuration.

## Tests
- Test behavior through public APIs. A refactor that doesn't change behavior shouldn't break tests.
- Fake only at system boundaries (the clock via `TimeProvider`, HTTP, third parties). Don't mock types this repo owns.
- Data access is tested against a real database (container) through the endpoints (`WebApplicationFactory`), not with mocks.
- One behavior per test, named for the behavior (`Returns_404_when_order_missing`).

## Naming
- Names say what something is or does, in the domain's language. If no honest name comes, the design is murky.
- No abbreviations except well-known ones (`Id`, `Http`).
