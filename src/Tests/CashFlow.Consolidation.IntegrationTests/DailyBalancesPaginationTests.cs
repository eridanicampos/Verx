using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CashFlow.Consolidation.Application.Messages;
using CashFlow.Consolidation.Application.Projections;
using CashFlow.Consolidation.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace CashFlow.Consolidation.IntegrationTests;

public sealed class DailyBalancesPaginationTests : IAsyncLifetime
{
    private const string October = "from=2026-10-01&to=2026-10-31";

    private readonly TestInfrastructure _infra;
    private ConsolidationApiFactory _api = null!;
    private ConsolidationWorkerFactory _worker = null!;
    private HttpClient _client = null!;

    public DailyBalancesPaginationTests(TestInfrastructure infra)
    {
        _infra = infra;
    }

    public async ValueTask InitializeAsync()
    {
        var database = await _infra.CreateDatabaseAsync();
        _api = new ConsolidationApiFactory(database);
        _client = _api.CreateClientWithToken(TestTokens.Analyst());
        _worker = new ConsolidationWorkerFactory(database, _infra.RabbitMqUri);
    }

    public async ValueTask DisposeAsync()
    {
        await _worker.DisposeAsync();
        await _api.DisposeAsync();
    }

    private async Task ProjectAsync(Guid accountId, string type, decimal amount, DateTimeOffset at)
    {
        await using var scope = _worker.Services.CreateAsyncScope();
        var projector = scope.ServiceProvider.GetRequiredService<IMessageProjector<TransactionRegisteredMessage>>();
        await projector.ProjectAsync(
            Guid.NewGuid(),
            new TransactionRegisteredMessage(Guid.NewGuid(), Guid.NewGuid(), accountId, type, amount, "BRL", at),
            CancellationToken.None);
    }

    private static DateTimeOffset Noon(int month, int day) => new(2026, month, day, 12, 0, 0, TimeSpan.Zero);

    // Um dia de movimento antes do período (saldo de abertura 1000) e cinco dias dentro dele.
    private async Task<Guid> SeedAccountAsync()
    {
        var accountId = Guid.NewGuid();
        await ProjectAsync(accountId, "credit", 1000m, Noon(9, 20));
        await ProjectAsync(accountId, "debit", 200m, Noon(10, 1));
        await ProjectAsync(accountId, "credit", 50m, Noon(10, 3));
        await ProjectAsync(accountId, "debit", 300m, Noon(10, 4));
        await ProjectAsync(accountId, "credit", 25m, Noon(10, 4).AddHours(2));
        await ProjectAsync(accountId, "credit", 10.5m, Noon(10, 8));
        await ProjectAsync(accountId, "debit", 85.5m, Noon(10, 9));
        await ProjectAsync(accountId, "credit", 999m, Noon(11, 2));
        return accountId;
    }

    private async Task<List<PagedDto<DailyDto>>> ReadAllPagesAsync(Guid accountId, int pageSize)
    {
        var pages = new List<PagedDto<DailyDto>>();
        string? cursor = null;
        do
        {
            var next = cursor is null ? string.Empty : $"&cursor={Uri.EscapeDataString(cursor)}";
            var page = await _client.GetFromJsonAsync<PagedDto<DailyDto>>(
                $"/api/v1/accounts/{accountId}/daily-balances?{October}&pageSize={pageSize}{next}");
            pages.Add(page!);
            page!.HasMore.ShouldBe(page.NextCursor is not null);
            cursor = page.NextCursor;
            pages.Count.ShouldBeLessThan(50, "a paginação não terminou");
        }
        while (cursor is not null);

        return pages;
    }

    private static async Task ShouldBeBadRequestAsync(HttpResponseMessage response, string expectedCode)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("code").GetString().ShouldBe(expectedCode);
    }

    [Fact]
    public async Task Walking_the_pages_returns_every_day_once_in_date_order()
    {
        var accountId = await SeedAccountAsync();

        var pages = await ReadAllPagesAsync(accountId, pageSize: 2);

        pages.Select(p => p.Items.Count).ShouldBe([2, 2, 1]);
        pages.ShouldAllBe(p => p.PageSize == 2);
        pages.Select(p => p.HasMore).ShouldBe([true, true, false]);
        pages.SelectMany(p => p.Items).Select(d => d.Date.Day).ShouldBe([1, 3, 4, 8, 9]);
    }

    [Fact]
    public async Task Closing_balance_is_correct_on_every_page()
    {
        var accountId = await SeedAccountAsync();

        var pages = await ReadAllPagesAsync(accountId, pageSize: 2);

        pages[0].Items.Select(d => d.ClosingBalance).ShouldBe([800m, 850m]);
        pages[1].Items.Select(d => d.ClosingBalance).ShouldBe([575m, 585.5m]);
        pages[2].Items.Select(d => d.ClosingBalance).ShouldBe([500m]);
        pages[1].Items[0].ShouldBe(new DailyDto(new DateOnly(2026, 10, 4), 25m, 300m, -275m, 575m, 2));
    }

    [Fact]
    public async Task Paged_and_single_page_reads_return_the_same_report()
    {
        var accountId = await SeedAccountAsync();

        var paged = (await ReadAllPagesAsync(accountId, pageSize: 2)).SelectMany(p => p.Items).ToList();
        var single = await _client.GetFromJsonAsync<PagedDto<DailyDto>>($"/api/v1/accounts/{accountId}/daily-balances?{October}");

        single!.PageSize.ShouldBe(31);
        single.HasMore.ShouldBeFalse();
        single.NextCursor.ShouldBeNull();
        single.Items.ShouldBe(paged);
    }

    [Fact]
    public async Task Last_full_page_ends_the_listing_without_an_empty_extra_page()
    {
        var accountId = await SeedAccountAsync();

        var pages = await ReadAllPagesAsync(accountId, pageSize: 5);

        pages.ShouldHaveSingleItem().Items.Count.ShouldBe(5);
    }

    [Fact]
    public async Task Invalid_cursor_is_400_with_its_own_code()
    {
        var accountId = await SeedAccountAsync();

        var response = await _client.GetAsync($"/api/v1/accounts/{accountId}/daily-balances?{October}&cursor=isto-nao-e-um-cursor");

        await ShouldBeBadRequestAsync(response, "pagination.invalid_cursor");
    }

    [Fact]
    public async Task Cursor_from_another_period_is_400()
    {
        var accountId = await SeedAccountAsync();
        var page = await _client.GetFromJsonAsync<PagedDto<DailyDto>>($"/api/v1/accounts/{accountId}/daily-balances?{October}&pageSize=1");

        var response = await _client.GetAsync(
            $"/api/v1/accounts/{accountId}/daily-balances?from=2026-11-01&to=2026-11-30&cursor={Uri.EscapeDataString(page!.NextCursor!)}");

        await ShouldBeBadRequestAsync(response, "pagination.invalid_cursor");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(367)]
    public async Task Page_size_out_of_limits_is_400_with_its_own_code(int pageSize)
    {
        var response = await _client.GetAsync($"/api/v1/accounts/{Guid.NewGuid()}/daily-balances?{October}&pageSize={pageSize}");

        await ShouldBeBadRequestAsync(response, "pagination.invalid_page_size");
    }
}
