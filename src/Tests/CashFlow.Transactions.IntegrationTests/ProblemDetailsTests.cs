using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CashFlow.Transactions.IntegrationTests.Infrastructure;

namespace CashFlow.Transactions.IntegrationTests;

public sealed class ProblemDetailsTests : IAsyncLifetime
{
    private readonly TestInfrastructure _infra;
    private TransactionsApiFactory _factory = null!;
    private HttpClient _client = null!;

    public ProblemDetailsTests(TestInfrastructure infra)
    {
        _infra = infra;
    }

    public async ValueTask InitializeAsync()
    {
        _factory = new TransactionsApiFactory(await _infra.CreateDatabaseAsync());
        _client = _factory.CreateClientWithToken(TestTokens.Operator());
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private static async Task<JsonElement> ProblemAsync(HttpResponseMessage response, HttpStatusCode expectedStatus)
    {
        response.StatusCode.ShouldBe(expectedStatus);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("status").GetInt32().ShouldBe((int)expectedStatus);
        problem.GetProperty("type").GetString().ShouldNotBeNullOrWhiteSpace();
        problem.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
        return problem;
    }

    // Erro de validação: "code" de topo é sempre validation.failed e cada regra violada aparece em
    // "errors" com o campo (como enviado pelo cliente), o código específico e a mensagem.
    private static async Task<List<(string? Field, string? Code)>> ValidationErrorsAsync(HttpResponseMessage response)
    {
        var problem = await ProblemAsync(response, HttpStatusCode.BadRequest);
        problem.GetProperty("code").GetString().ShouldBe("validation.failed");
        problem.GetProperty("title").GetString().ShouldBe("validation.failed");

        var errors = problem.GetProperty("errors").EnumerateArray().ToList();
        errors.ShouldAllBe(e => !string.IsNullOrWhiteSpace(e.GetProperty("message").GetString()));
        return errors.Select(e => (e.GetProperty("field").GetString(), e.GetProperty("code").GetString())).ToList();
    }

    [Fact]
    public async Task Missing_idempotency_key_reports_its_own_code_in_errors()
    {
        var account = await _client.OpenAccountAsync();

        var response = await _client.PostTransactionAsync(account.Id, "credit", 100m, idempotencyKey: null);

        (await ValidationErrorsAsync(response)).ShouldBe([("idempotencyKey", "idempotency.key_required")]);
    }

    [Fact]
    public async Task Invalid_type_reports_its_own_code_in_errors()
    {
        var account = await _client.OpenAccountAsync();

        var response = await _client.PostTransactionAsync(account.Id, "transfer", 1m, "k-1");

        (await ValidationErrorsAsync(response)).ShouldBe([("type", "transaction.invalid_type")]);
    }

    [Fact]
    public async Task Validation_failure_lists_each_violation_in_errors()
    {
        var account = await _client.OpenAccountAsync();

        var response = await _client.PostTransactionAsync(account.Id, "credit", 0m, "chave invalida");

        (await ValidationErrorsAsync(response)).ShouldBe(
            [("amount", "transaction.invalid_amount"), ("idempotencyKey", "idempotency.key_invalid")],
            ignoreOrder: true);
    }

    [Fact]
    public async Task Missing_required_fields_are_400_not_500()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/accounts", new { overdraftLimit = 0 });

        (await ValidationErrorsAsync(response)).ShouldBe(
            [("holderName", "account.holder_name_required"), ("holderDocument", "account.invalid_document")],
            ignoreOrder: true);
    }

    [Fact]
    public async Task Malformed_json_is_400()
    {
        using var content = new StringContent("{ isto não é json", Encoding.UTF8, "application/json");

        var response = await _client.PostAsync("/api/v1/accounts", content);

        var problem = await ProblemAsync(response, HttpStatusCode.BadRequest);
        problem.GetProperty("code").GetString().ShouldBe("request.malformed");
    }

    [Fact]
    public async Task Query_parameter_of_the_wrong_type_is_400_with_code()
    {
        var response = await _client.GetAsync($"/api/v1/accounts/{Guid.NewGuid()}/transactions?pageSize=abc");

        var problem = await ProblemAsync(response, HttpStatusCode.BadRequest);
        problem.GetProperty("code").GetString().ShouldBe("request.malformed");
    }

    [Fact]
    public async Task Unknown_account_reports_not_found_code()
    {
        var response = await _client.GetAsync($"/api/v1/accounts/{Guid.NewGuid()}");

        var problem = await ProblemAsync(response, HttpStatusCode.NotFound);
        problem.GetProperty("code").GetString().ShouldBe("account.not_found");
        problem.GetProperty("detail").GetString().ShouldNotBeNullOrWhiteSpace();
    }
}
