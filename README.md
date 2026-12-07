# RV Unit Intake API

[![CI](https://github.com/gn-sky/rv-unit-intake-api/actions/workflows/ci.yml/badge.svg)](https://github.com/gn-sky/rv-unit-intake-api/actions/workflows/ci.yml)

An ASP.NET Core (.NET 10) Web API for RV dealership **unit intake**: when a trade-in or used RV arrives, the API takes its VIN, decodes it with an external system, stores the unit, and checks for open safety recalls before the unit can be listed for sale.

It's a small, realistic **systems integration** sample. The interesting parts are the boundaries with systems outside our control: typed HTTP clients, mapping their data, handling bad input and outages, and testing all of it without the network.

## Integrations

| System | Used for |
|---|---|
| [NHTSA vPIC](https://vpic.nhtsa.dot.gov/api/) | Decode a VIN into make, model, year and body type |
| [NHTSA Recalls](https://www.nhtsa.gov/nhtsa-datasets-and-apis) | Look up open safety recalls for a make, model and year |

Both are free, public U.S. government APIs that need no API key.

The Recalls API answers by make, model and year, not by VIN. It lists every recall that *may* apply to a unit, but can't say whether the remedy was already done on that unit (only the manufacturer knows). So a unit with recalls is still taken in, with `listingStatus: "RecallReview"`, and a person checks before it's listed. Only a unit that was checked and has no recalls is `"ReadyToList"`.

## Status

Work in progress, built in small commits. Done so far:

- [x] ASP.NET Core Web API scaffold
- [x] `/health` endpoint and integration test project
- [x] CI with GitHub Actions: build and test on every push and pull request
- [x] Units API: `POST /api/units`, `GET /api/units/{id}`, with VIN validation and duplicate detection (in-memory storage for now)
- [x] VIN decoding via NHTSA vPIC: typed `HttpClient`, config validated at startup, tests against saved real responses; `GET /api/vins/{vin}` decodes without taking the unit in
- [x] Recall checks via NHTSA Recalls: a unit with possible recalls is taken in but held for review before listing
- [x] Interactive API docs: Swagger UI on the OpenAPI document, with endpoint descriptions and a sample VIN
- [x] Rate limiting: 5 API requests per 15 seconds per caller (429 after that); real caller IPs behind Azure's proxy via forwarded headers
- [x] Errors as ProblemDetails: when NHTSA is down or unreadable, callers get `503 Service Unavailable` with `Retry-After`, never a 500 with a stack trace
- [ ] Intake without Recalls (hold the unit for review), resilience (retry, timeout, circuit breaker), correlation IDs

## Run it

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet run --project src/RvUnitIntake.Api
```

Then open http://localhost:5042, which opens the Swagger page: every endpoint with its description, and **Try it out** to call it from the browser. `POST /api/units` comes filled in with a sample VIN (a 2019 Ford E-450, a common Class C motorhome chassis). The OpenAPI document itself is at http://localhost:5042/openapi/v1.json, and http://localhost:5042/health returns `Healthy`.

## Test it

```bash
dotnet test
```

Tests start the API in memory with `WebApplicationFactory`, so they need no running server. NHTSA is replaced by a stub `HttpMessageHandler` that answers with saved responses (in `tests/RvUnitIntake.Api.Tests/Fixtures`), so tests need no network either. All of them are real responses saved from the live APIs. That matters: NHTSA Recalls answers "no recalls" with HTTP **400** and a normal success body (`"Message":"Results returned successfully"`), which its documentation doesn't mention. A hand-written stub returning 200 hid that; the real saved response caught it.
