using CashFlow.Transactions.Application.Accounts.Commands.OpenAccount;

namespace CashFlow.Transactions.UnitTests.Application;

public sealed class OpenAccountCommandValidatorTests
{
    private readonly OpenAccountCommandValidator _validator = new();

    [Fact]
    public void Valid_command_has_no_failures()
    {
        _validator.Validate(new OpenAccountCommand("Maria", "123.456.789-09", 100m)).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Each_field_reports_the_code_and_message_of_its_value_object()
    {
        var result = _validator.Validate(new OpenAccountCommand(" ", "123", 1_000_000.01m));

        result.Errors.Select(e => (e.PropertyName, e.ErrorCode)).ShouldBe(
        [
            ("HolderName", "account.holder_name_required"),
            ("HolderDocument", "account.invalid_document"),
            ("OverdraftLimit", "account.invalid_overdraft"),
        ]);
        result.Errors[1].ErrorMessage.ShouldBe("Documento deve ser um CPF (11 dígitos) ou CNPJ (14 dígitos).");
    }
}
