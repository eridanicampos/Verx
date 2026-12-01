using CashFlow.BuildingBlocks.Application.Behaviors;
using CashFlow.BuildingBlocks.Application.Messaging;
using CashFlow.BuildingBlocks.Application.Validation;
using CashFlow.BuildingBlocks.Domain;
using FluentValidation;

namespace CashFlow.Transactions.UnitTests.BuildingBlocks;

public sealed class ValidationBehaviorTests
{
    private static readonly Error TooShort = Error.Validation("sample.too_short", "O nome deve ter ao menos 3 caracteres.");
    private static readonly Error Negative = Error.Validation("sample.negative", "A quantidade não pode ser negativa.");

    private static Result<string> CreateName(string value) =>
        value.Length >= 3 ? value : TooShort;

    private static Result<int> CreateQuantity(int value) =>
        value >= 0 ? value : Negative;

    private static ValidationBehavior<SampleCommand, string> CreateBehavior(SampleHandler handler) =>
        new(handler, [new SampleValidator()]);

    [Fact]
    public async Task Rule_delegated_to_factory_keeps_domain_code_and_message_in_details()
    {
        var handler = new SampleHandler();

        var result = await CreateBehavior(handler).HandleAsync(new SampleCommand("ab", 1), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Code.ShouldBe("validation.failed");
        result.Error.Type.ShouldBe(ErrorType.Validation);
        result.Error.Details.ShouldBe([new ErrorDetail("holderName", TooShort.Code, TooShort.Message)]);
        handler.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task Every_violation_is_reported_with_the_field_in_camel_case()
    {
        var result = await CreateBehavior(new SampleHandler()).HandleAsync(new SampleCommand("ab", -1), CancellationToken.None);

        result.Error!.Details.ShouldBe(
        [
            new ErrorDetail("holderName", TooShort.Code, TooShort.Message),
            new ErrorDetail("quantity", Negative.Code, Negative.Message),
        ]);
        result.Error.Message.ShouldBe($"holderName: {TooShort.Message}; quantity: {Negative.Message}");
    }

    [Fact]
    public async Task Valid_command_reaches_the_handler()
    {
        var handler = new SampleHandler();

        var result = await CreateBehavior(handler).HandleAsync(new SampleCommand("abc", 0), CancellationToken.None);

        result.Value.ShouldBe("abc");
        handler.Calls.ShouldBe(1);
    }

    private sealed record SampleCommand(string HolderName, int Quantity) : ICommand<string>;

    private sealed class SampleValidator : AbstractValidator<SampleCommand>
    {
        public SampleValidator()
        {
            RuleFor(x => x.HolderName).MustBeValid(CreateName);
            RuleFor(x => x.Quantity).MustBeValid(CreateQuantity);
        }
    }

    // Dublê escrito à mão: o comando de exemplo é um tipo privado deste teste, que um proxy gerado não enxerga.
    private sealed class SampleHandler : ICommandHandler<SampleCommand, string>
    {
        public int Calls { get; private set; }

        public Task<Result<string>> HandleAsync(SampleCommand command, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Result.Success(command.HolderName));
        }
    }
}
