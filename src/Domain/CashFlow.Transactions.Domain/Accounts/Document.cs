using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.Transactions.Domain.Accounts;

// Documento do titular (CPF ou CNPJ), normalizado para apenas dígitos. É dado pessoal: fora do
// domínio só circula cifrado ou mascarado.
public sealed record Document
{
    public const int CpfLength = 11;

    public const int CnpjLength = 14;

    private const int VisibleDigits = 2;

    private Document(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public bool IsCpf => Value.Length == CpfLength;

    public string Masked => new string('*', Value.Length - VisibleDigits) + Value[^VisibleDigits..];

    public static Result<Document> Create(string? value)
    {
        var digits = new string((value ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        if (digits.Length is not (CpfLength or CnpjLength))
        {
            return AccountErrors.InvalidDocument;
        }

        return new Document(digits);
    }

    // Nunca expõe o documento completo em logs ou mensagens.
    public override string ToString() => Masked;
}
