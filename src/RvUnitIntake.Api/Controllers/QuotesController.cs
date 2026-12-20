using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using RvUnitIntake.Api.Domain;
using RvUnitIntake.Api.Integrations.Quotes;

namespace RvUnitIntake.Api.Controllers;

/// <summary>How long each service took, and which one answered first.</summary>
public sealed record QuoteTimings(long PricingMs, long TaxMs, long TotalMs, string FirstToAnswer);

public sealed record QuoteResponse(
    string Vin,
    string Zip,
    decimal Price,
    decimal Fees,
    decimal TaxRate,
    decimal Tax,
    decimal Total,
    QuoteTimings Timings)
{
    /// <summary>
    /// Tax is charged on price plus fees, rounded to the cent with halves rounded up.
    /// Math.Round on its own uses banker's rounding (to even): 5.005 would become 5.00.
    /// </summary>
    public static decimal TaxFor(decimal price, decimal fees, decimal rate) =>
        Math.Round((price + fees) * rate, 2, MidpointRounding.AwayFromZero);
}

[ApiController]
[Route("api/quotes")]
public sealed class QuotesController(PricingClient pricing, TaxClient tax) : ControllerBase
{
    /// <summary>
    /// Out-the-door price for a unit: asks the Pricing service for its price and fees and the
    /// Tax service for the buyer's sales-tax rate, then adds them up. The two services don't
    /// depend on each other, so they're called at the same time; either may answer first
    /// (see timings.firstToAnswer).
    /// </summary>
    /// <param name="vin" example="1FDXE4FS6KDC00002">The unit's 17-character VIN.</param>
    /// <param name="zip" example="85004">The buyer's 5-digit ZIP code.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<QuoteResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<QuoteResponse>> Get(
        [FromQuery] string? vin, [FromQuery] string? zip, CancellationToken cancellationToken)
    {
        // Check both inputs before calling anything.
        if (!Vin.TryNormalize(vin, out var normalizedVin, out var vinError))
        {
            ModelState.AddModelError("vin", vinError!);
        }
        if (!Zip.IsValid(zip))
        {
            ModelState.AddModelError("zip", "ZIP must be exactly 5 digits.");
        }
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var started = Stopwatch.GetTimestamp();

        // One token for both calls, linked to the caller's: cancelled if the caller goes away,
        // or by us when either call fails.
        using var cancelBoth = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        // Start both calls first (no await yet), so they run at the same time...
        var pricingTask = CancelOtherOnFailure(
            Timed.RunAsync(ct => pricing.GetPriceAsync(normalizedVin, ct), cancelBoth.Token));
        var taxTask = CancelOtherOnFailure(
            Timed.RunAsync(ct => tax.GetRateAsync(zip!, ct), cancelBoth.Token));

        // ...then wait for both. Takes as long as the slower one, not the sum. If one failed,
        // this throws that failure (the cancelled one's OperationCanceledException loses to a
        // real fault), and DependencyUnavailableExceptionHandler answers 503.
        await Task.WhenAll(pricingTask, taxTask);

        // Both tasks have finished successfully, so .Result doesn't block.
        var priced = pricingTask.Result;
        var taxed = taxTask.Result;

        var totalElapsed = Stopwatch.GetElapsedTime(started);

        var price = priced.Result;
        var rate = taxed.Result.Rate;
        var salesTax = QuoteResponse.TaxFor(price.Price, price.Fees, rate);

        return new QuoteResponse(
            normalizedVin,
            zip!,
            price.Price,
            price.Fees,
            rate,
            salesTax,
            price.Price + price.Fees + salesTax,
            new QuoteTimings(
                (long)priced.Elapsed.TotalMilliseconds,
                (long)taxed.Elapsed.TotalMilliseconds,
                (long)totalElapsed.TotalMilliseconds,
                priced.FinishedAt <= taxed.FinishedAt ? "Pricing" : "Tax"));

        // If this call fails, cancel the other one: its answer would be thrown away anyway.
        async Task<T> CancelOtherOnFailure<T>(Task<T> call)
        {
            try
            {
                return await call;
            }
            catch
            {
                await cancelBoth.CancelAsync();
                throw;
            }
        }
    }
}
