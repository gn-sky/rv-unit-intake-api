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
- [x] Resilience: retries with backoff, timeouts and a circuit breaker around every NHTSA call
- [x] Gateway quote: `GET /api/quotes` calls a Pricing and a Tax service at the same time and combines their answers
- [ ] Intake without Recalls (hold the unit for review), correlation IDs

## Run it

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet run --project src/RvUnitIntake.Api
```

Then open http://localhost:5042, which opens the Swagger page: the VIN lookup `GET /api/vins/{vin}` with its description, and **Try it out** to call it from the browser. It comes filled in with a sample VIN (a 2019 Ford E-450, a common Class C motorhome chassis). The Units endpoints work but are left off the Swagger page for now, to keep the demo to one endpoint. The OpenAPI document itself is at http://localhost:5042/openapi/v1.json, and http://localhost:5042/health returns `Healthy`.

## Resilience

Every NHTSA call goes through Microsoft's standard HTTP resilience handler (`Microsoft.Extensions.Http.Resilience`, built on Polly). Settings are in `appsettings.json` under `Nhtsa:Resilience`:

| Strategy | Setting | What it does |
|---|---|---|
| Total timeout | 10 s | The caller never waits longer than this, retries included (instead of `HttpClient`'s 100 s) |
| Retry | 2 retries, exponential backoff from 0.5 s, with jitter | A brief glitch is retried and the caller never sees it. Only transient failures are retried: 5xx, 408, 429, network errors and timeouts. Recalls' "no recalls" 400 is an answer, so it isn't. |
| Circuit breaker | opens when half or more of at least 5 attempts in 30 s fail; stays open 15 s | During a real outage we stop calling NHTSA for a while and answer at once, instead of making every caller wait through retries |
| Attempt timeout | 3 s | A single slow attempt is abandoned and retried |

The circuit breaker's default threshold is 100 attempts, which a caller limited to 5 requests per 15 seconds would never reach, so it's lowered to 5. Retries are few and spread out on purpose: both NHTSA APIs sit behind Akamai, and a burst of retries from one IP can look like abuse.

What still fails (retries used up, a timeout, an open circuit) is answered with `503 Service Unavailable`, as above.

### Demo an outage

Point the API at a host that doesn't exist:

```bash
dotnet run --project src/RvUnitIntake.Api -- --Nhtsa:VpicBaseUrl=https://vpic-down.invalid/api/
```

Then call `GET /api/vins/1FDXE4FS6KDC00002` a few times from the Swagger page. The first calls take about a second and the console logs each retry; then the circuit opens and the 503 comes back at once, with no request to NHTSA. After 15 seconds the circuit lets one call through to test whether NHTSA is back.

## Quotes: two services called in parallel

`GET /api/quotes?vin=1FDXE4FS6KDC00002&zip=85004` returns an out-the-door price. The API acts as a gateway: it asks a **Pricing** service for the unit's price and fees and a **Tax** service for the buyer's sales-tax rate, then adds them up.

```
                     ┌──▶ Pricing   GET /internal/pricing/prices/{vin}
Client ──▶ Gateway ──┤        (both start at once)
  GET /api/quotes    └──▶ Tax       GET /internal/tax/rates/{zip}
                              │
          wait for both (Task.WhenAll), then: total = price + fees + tax
```

The two services don't depend on each other, so they're called at the same time, and either may answer first. Each fake service waits a random 100–1500 ms, and the response's `timings` shows which one won (`firstToAnswer`) and that the total is about the slower call, not the sum of both.

- **Partial failure:** if either service is down, the caller gets `503` (a quote with a wrong total would mislead the buyer), and the other call is cancelled rather than waited for.
- **Money:** `decimal`, with tax rounded to the cent with halves rounded up (`MidpointRounding.AwayFromZero`); `Math.Round` alone rounds halves to even.
- **For now the services live in this app**, under `/internal` (left off Swagger), but the gateway calls them over HTTP through typed clients whose URLs come from config (`QuoteServices`). Moving them into their own apps needs new URLs, not gateway code.

## Test it

```bash
dotnet test
```

Tests start the API in memory with `WebApplicationFactory`, so they need no running server. NHTSA is replaced by a stub `HttpMessageHandler` that answers with saved responses (in `tests/RvUnitIntake.Api.Tests/Fixtures`), so tests need no network either. All of them are real responses saved from the live APIs. That matters: NHTSA Recalls answers "no recalls" with HTTP **400** and a normal success body (`"Message":"Results returned successfully"`), which its documentation doesn't mention. A hand-written stub returning 200 hid that; the real saved response caught it.
