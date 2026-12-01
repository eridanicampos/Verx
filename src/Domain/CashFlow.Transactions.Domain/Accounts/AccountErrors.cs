using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.Transactions.Domain.Accounts;

public static class AccountErrors
{
    public static readonly Error NotFound =
        Error.NotFound("account.not_found", "Conta não encontrada.");

    public static readonly Error Inactive =
        Error.BusinessRule("account.inactive", "A conta não está ativa para movimentações.");

    public static readonly Error InsufficientFunds =
        Error.BusinessRule("account.insufficient_funds", "Saldo insuficiente para o débito solicitado.");

    public static readonly Error DuplicateHolder =
        Error.Conflict("account.duplicate_holder", "Já existe conta para este documento.");

    public static readonly Error HolderNameRequired =
        Error.Validation("account.holder_name_required", "O nome do titular é obrigatório.");

    public static readonly Error HolderNameTooLong =
        Error.Validation("account.holder_name_too_long", "O nome do titular deve ter no máximo 200 caracteres.");

    public static readonly Error InvalidDocument =
        Error.Validation("account.invalid_document", "Documento deve ser um CPF (11 dígitos) ou CNPJ (14 dígitos).");

    public static readonly Error InvalidOverdraft =
        Error.Validation("account.invalid_overdraft", "O limite de cheque especial deve estar entre 0 e 1.000.000.");
}
