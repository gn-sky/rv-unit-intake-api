using System.Text.Json;
using RvUnitIntake.Api.Integrations.Nhtsa;
using RvUnitIntake.Api.Tests.Infrastructure;

namespace RvUnitIntake.Api.Tests;

public class RecallsMapperTests
{
    // TODO: switch to a real saved response once api.nhtsa.gov is back (it returned 503
    // when this was written). Until then the fixture is hand-made from NHTSA's documented
    // response shape, so it checks our field names against the docs, not the live API.
    [Fact]
    public void Documented_response_maps_every_campaign()
    {
        var response = JsonSerializer.Deserialize<NhtsaRecallsResponse>(
            StubHttpMessageHandler.Fixture("recalls-sample-from-docs.json"), JsonSerializerOptions.Web)!;

        var campaigns = RecallsMapper.ToCampaigns(response.Results);

        Assert.Equal(response.Count, campaigns.Count);
        Assert.All(campaigns, c =>
        {
            Assert.False(string.IsNullOrWhiteSpace(c.CampaignNumber));
            Assert.NotNull(c.Summary);
        });
        Assert.Contains(campaigns, c => c.ParkIt); // "parkIt" in the JSON reaches ParkIt
    }

    [Fact]
    public void Blank_fields_become_nulls_and_missing_flags_are_false()
    {
        var campaign = Assert.Single(RecallsMapper.ToCampaigns(
        [
            new NhtsaRecall(" 21V123000 ", Component: "", Summary: "Summary", Consequence: " ", Remedy: null, ParkIt: null, ParkOutSide: null),
        ]));

        Assert.Equal("21V123000", campaign.CampaignNumber);
        Assert.Null(campaign.Component);
        Assert.Null(campaign.Consequence);
        Assert.Null(campaign.Remedy);
        Assert.False(campaign.ParkIt);
        Assert.False(campaign.ParkOutside);
    }

    [Fact]
    public void Entry_without_campaign_number_is_dropped()
    {
        var campaigns = RecallsMapper.ToCampaigns(
        [
            new NhtsaRecall("", "ENGINE", "No number", null, null, false, false),
            new NhtsaRecall("22V456000", "BRAKES", "Has number", null, null, true, false),
        ]);

        var campaign = Assert.Single(campaigns);
        Assert.Equal("22V456000", campaign.CampaignNumber);
        Assert.True(campaign.ParkIt);
    }

    [Fact]
    public void Missing_results_list_means_no_recalls()
    {
        Assert.Empty(RecallsMapper.ToCampaigns(null));
    }
}
