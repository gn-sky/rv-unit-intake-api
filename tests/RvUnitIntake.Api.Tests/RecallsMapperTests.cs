using System.Text.Json;
using RvUnitIntake.Api.Integrations.Nhtsa;
using RvUnitIntake.Api.Tests.Infrastructure;

namespace RvUnitIntake.Api.Tests;

public class RecallsMapperTests
{
    // Real response saved from the live API: 2021 Ford E-450, 6 recalls.
    [Fact]
    public void Real_response_maps_every_campaign()
    {
        var response = JsonSerializer.Deserialize<NhtsaRecallsResponse>(
            StubHttpMessageHandler.Fixture("recalls-e450-2021.json"), JsonSerializerOptions.Web)!;

        var campaigns = RecallsMapper.ToCampaigns(response.Results);

        Assert.Equal(6, response.Count);
        Assert.Equal(
            ["20V795000", "20V175000", "20V099000", "22V089000", "24V097000", "25V793000"],
            campaigns.Select(c => c.CampaignNumber));
        Assert.Equal("ENGINE", campaigns[0].Component);
        Assert.All(campaigns, c => Assert.NotNull(c.Summary));

        // The flags arrive as "parkIt"/"parkOutSide": present (false), not missing (null).
        Assert.All(response.Results!, r => Assert.NotNull(r.ParkIt));
        Assert.All(response.Results!, r => Assert.NotNull(r.ParkOutSide));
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
