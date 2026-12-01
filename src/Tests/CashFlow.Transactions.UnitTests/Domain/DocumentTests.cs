using CashFlow.Transactions.Domain.Accounts;

namespace CashFlow.Transactions.UnitTests.Domain;

public sealed class DocumentTests
{
    [Theory]
    [InlineData("123.456.789-09", "12345678909", true)]
    [InlineData("12345678909", "12345678909", true)]
    [InlineData("12.345.678/0001-95", "12345678000195", false)]
    public void Cpf_and_cnpj_are_normalized_to_digits(string raw, string expected, bool isCpf)
    {
        var result = Document.Create(raw);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(expected);
        result.Value.IsCpf.ShouldBe(isCpf);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("123456789012")]
    [InlineData("abc.def.ghi-jk")]
    public void Anything_other_than_11_or_14_digits_is_rejected(string? raw)
    {
        Document.Create(raw).Error.ShouldBe(AccountErrors.InvalidDocument);
    }

    [Fact]
    public void Masked_form_shows_only_the_last_two_digits()
    {
        Document.Create("123.456.789-09").Value.Masked.ShouldBe("*********09");
        Document.Create("12345678000195").Value.Masked.ShouldBe("************95");
    }

    [Fact]
    public void Text_representation_never_exposes_the_full_document()
    {
        Document.Create("12345678909").Value.ToString().ShouldBe("*********09");
    }

    [Fact]
    public void Equality_is_by_normalized_value()
    {
        Document.Create("123.456.789-09").Value.ShouldBe(Document.Create("12345678909").Value);
    }
}
