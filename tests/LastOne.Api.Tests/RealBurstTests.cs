using System.Net;
using System.Net.Http.Json;
using LastOne.Api.Merkez;
using LastOne.Simulation.Recording;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LastOne.Api.Tests;

/// <summary>The real pipeline in its light form: SQLite and the in-memory transport, real threads.</summary>
public sealed class RealBurstTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(4, false)]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public async Task A_hundred_real_requests_confirm_exactly_the_stock(int level, bool duplicates)
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/real/burst", new RealBurstRequest(level, duplicates), RunJson.Options, Ct);
        var result = await response.Content.ReadFromJsonAsync<RealBurstResult>(RunJson.Options, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((0, 5, 5, 0, 0), (result!.Oversell, result.ReservedInDatabase, result.ConfirmedOrders, result.DoubleTakes, result.LostEvents));
        Assert.Equal(duplicates ? 100 : 0, result.DuplicatesSkipped);
    }

    [Fact]
    public async Task Only_levels_with_central_reservation_can_be_run_for_real()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/real/burst", new RealBurstRequest(Level: 1), RunJson.Options, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
