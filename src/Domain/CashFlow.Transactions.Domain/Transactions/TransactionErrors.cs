using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.Transactions.Domain.Transactions;

public static class TransactionErrors
{
    public static readonly Error IdempotencyKeyRequired = Error.Validation(
        "idempotency.key_required",
        "O header Idempotency-Key é obrigatório para registrar lançamentos.");

    public static readonly Error IdempotencyKeyTooLong = Error.Validation(
        "idempotency.key_too_long",
        "Idempotency-Key deve ter no máximo 100 caracteres.");

    public static readonly Error IdempotencyKeyInvalid = Error.Validation(
        "idempotency.key_invalid",
        "Idempotency-Key deve conter apenas caracteres alfanuméricos, '-', '_', ':' ou '.'.");

    public static readonly Error InvalidType = Error.Validation(
        "transaction.invalid_type",
        "Type deve ser 'credit' ou 'debit'.");

    public static readonly Error InvalidAmount = Error.Validation(
        "transaction.invalid_amount",
        "O valor da movimentação deve ser maior que zero.");

    public static readonly Error AmountExceedsLimit = Error.Validation(
        "transaction.amount_exceeds_limit",
        "O valor da movimentação deve ser de no máximo 10.000.000.");

    public static readonly Error DescriptionTooLong = Error.Validation(
        "transaction.description_too_long",
        "A descrição deve ter no máximo 250 caracteres.");

    public static readonly Error IdempotencyKeyReused = Error.Conflict(
        "idempotency.key_reused",
        "A Idempotency-Key já foi utilizada com um payload diferente.");

    public static readonly Error ConcurrencyExhausted = Error.Conflict(
        "transaction.concurrency_conflict",
        "Alta contenção na conta. Tente novamente com a mesma Idempotency-Key.");
}
