using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CashFlow.Transactions.Domain.Accounts;
using CashFlow.Transactions.Domain.Transactions;
using CashFlow.Transactions.Infrastructure.Context;
using CashFlow.Transactions.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace CashFlow.Transactions.IntegrationTests;

public sealed class StatementPaginationTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Base = new(2026, 10, 29, 12, 0, 0, TimeSpan.Zero);

    private readonly TestInfrastructure _infra;
    private TransactionsApiFactory _factory = null!;
    private HttpClient _client = null!;

    public StatementPaginationTests(TestInfrastructure infra)
    {
        _infra = infra;
    }

    public async ValueTask InitializeAsync()
    {
        _factory = new TransactionsApiFactory(await _infra.CreateDatabaseAsync());
        _client = _factory.CreateClientWithToken(TestTokens.Analyst());
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // Grava a conta e os lançamentos direto no banco, com os instantes escolhidos pelo teste.
    private async Task<(Guid AccountId, List<Guid> TransactionIds)> SeedAsync(params DateTimeOffset[] instants)
    {
        var account = Account.Open(
            Guid.NewGuid(),
            HolderName.Create("Paginação").Value,
            "cifrado",
            Guid.NewGuid().ToString("N"),
            OverdraftLimit.None,
            Base.AddDays(-1));
        var transactions = instants
            .Select((at, i) => account.Register(
                Guid.NewGuid(),
                TransactionType.Credit,
                TransactionAmount.Create(1m + i).Value,
                null,
                IdempotencyKey.Create($"seed-{i}").Value,
                at).Value)
            .ToList();

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TransactionsDbContext>();
        db.Accounts.Add(account);
        db.Transactions.AddRange(transactions);
        await db.SaveChangesAsync();
        return (account.Id, transactions.Select(t => t.Id).ToList());
    }

    private async Task<List<PagedDto<TransactionDto>>> ReadAllPagesAsync(Guid accountId, int pageSize, string filter = "")
    {
        var pages = new List<PagedDto<TransactionDto>>();
        string? cursor = null;
        do
        {
            var next = cursor is null ? string.Empty : $"&cursor={Uri.EscapeDataString(cursor)}";
            var page = await _client.GetFromJsonAsync<PagedDto<TransactionDto>>(
                $"/api/v1/accounts/{accountId}/transactions?pageSize={pageSize}{filter}{next}", ApiClientExtensions.Json);
            pages.Add(page!);
            page!.HasMore.ShouldBe(page.NextCursor is not null);
            cursor = page.NextCursor;
            pages.Count.ShouldBeLessThan(50, "a paginação não terminou");
        }
        while (cursor is not null);

        return pages;
    }

    private static string Canonical(Guid id) => id.ToString("N");

    [Fact]
    public async Task Walking_the_pages_returns_every_transaction_once_from_newest_to_oldest()
    {
        var writer = _factory.CreateClientWithToken(TestTokens.Operator());
        var account = await writer.OpenAccountAsync();
        var created = new List<Guid>();
        for (var i = 0; i < 7; i++)
        {
            var response = await writer.PostTransactionAsync(account.Id, "credit", 10m + i, $"k-{i}");
            response.StatusCode.ShouldBe(HttpStatusCode.Created);
            created.Add((await response.Content.ReadFromJsonAsync<TransactionDto>(ApiClientExtensions.Json))!.Id);
        }

        var pages = await ReadAllPagesAsync(account.Id, pageSize: 3);

        pages.Select(p => p.Items.Count).ShouldBe([3, 3, 1]);
        pages.ShouldAllBe(p => p.PageSize == 3);
        pages.Select(p => p.HasMore).ShouldBe([true, true, false]);
        var items = pages.SelectMany(p => p.Items).ToList();
        items.Select(t => t.Id).ShouldBe(Enumerable.Reverse(created));
        items.Select(t => t.OccurredAt).ShouldBe(items.Select(t => t.OccurredAt).OrderByDescending(at => at));
    }

    [Fact]
    public async Task Transactions_with_the_same_instant_are_neither_repeated_nor_skipped()
    {
        var (accountId, seeded) = await SeedAsync(Base, Base, Base, Base, Base);

        var pages = await ReadAllPagesAsync(accountId, pageSize: 2);

        pages.Select(p => p.Items.Count).ShouldBe([2, 2, 1]);
        var ids = pages.SelectMany(p => p.Items).Select(t => t.Id).ToList();
        ids.ShouldBe(seeded, ignoreOrder: true);
        ids.ShouldBe(ids.OrderByDescending(Canonical, StringComparer.Ordinal));
    }

    [Fact]
    public async Task Last_full_page_ends_the_listing_without_an_empty_extra_page()
    {
        var (accountId, _) = await SeedAsync(Base, Base.AddMinutes(1), Base.AddMinutes(2), Base.AddMinutes(3));

        var pages = await ReadAllPagesAsync(accountId, pageSize: 2);

        pages.Select(p => p.Items.Count).ShouldBe([2, 2]);
        pages[^1].NextCursor.ShouldBeNull();
    }

    [Fact]
    public async Task Period_filter_is_kept_across_pages()
    {
        var instants = Enumerable.Range(0, 6).Select(i => Base.AddMinutes(i)).ToArray();
        var (accountId, seeded) = await SeedAsync(instants);
        var filter = $"&from={Uri.EscapeDataString(instants[1].ToString("O"))}&to={Uri.EscapeDataString(instants[4].ToString("O"))}";

        var pages = await ReadAllPagesAsync(accountId, pageSize: 3, filter);

        pages.Select(p => p.Items.Count).ShouldBe([3, 1]);
        pages.SelectMany(p => p.Items).Select(t => t.Id).ShouldBe([seeded[4], seeded[3], seeded[2], seeded[1]]);
    }

    [Fact]
    public async Task Default_page_size_is_50()
    {
        var (accountId, _) = await SeedAsync(Base);

        var page = await _client.GetFromJsonAsync<PagedDto<TransactionDto>>($"/api/v1/accounts/{accountId}/transactions", ApiClientExtensions.Json);

        page!.PageSize.ShouldBe(50);
        page.Items.ShouldHaveSingleItem();
        page.HasMore.ShouldBeFalse();
        page.NextCursor.ShouldBeNull();
    }

    [Theory]
    [InlineData("isto-nao-e-um-cursor")]
    [InlineData("MjAyNi0xMC0yOQ")]
    public async Task Invalid_cursor_is_400_with_its_own_code(string cursor)
    {
        var (accountId, _) = await SeedAsync(Base);

        var response = await _client.GetAsync($"/api/v1/accounts/{accountId}/transactions?cursor={cursor}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("code").GetString().ShouldBe("pagination.invalid_cursor");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    public async Task Page_size_out_of_limits_is_400_with_its_own_code(int pageSize)
    {
        var (accountId, _) = await SeedAsync(Base);

        var response = await _client.GetAsync($"/api/v1/accounts/{accountId}/transactions?pageSize={pageSize}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("code").GetString().ShouldBe("pagination.invalid_page_size");
    }

    [Fact]
    public async Task Unknown_account_is_404()
    {
        var response = await _client.GetAsync($"/api/v1/accounts/{Guid.NewGuid()}/transactions");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
