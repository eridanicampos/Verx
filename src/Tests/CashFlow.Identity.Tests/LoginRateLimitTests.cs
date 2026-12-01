using System.Net;
using System.Net.Http.Json;

namespace CashFlow.Identity.Tests;

public sealed class LoginRateLimitTests : IAsyncLifetime
{
    private readonly PostgresFixture _pg;
    private IdentityFactory _factory = null!;

    public LoginRateLimitTests(PostgresFixture pg)
    {
        _pg = pg;
    }

    public async ValueTask InitializeAsync() => _factory = new IdentityFactory(await _pg.CreateDatabaseAsync(), loginPerMinute: 3);

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Login_is_rate_limited_per_ip()
    {
        var client = _factory.CreateClient();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
        {
            statuses.Add((await client.PostAsJsonAsync("/auth/token", new { username = "x", password = "y" })).StatusCode);
        }

        statuses.Take(3).ShouldAllBe(s => s == HttpStatusCode.Unauthorized);
        statuses.Skip(3).ShouldAllBe(s => s == HttpStatusCode.TooManyRequests);
    }
}
