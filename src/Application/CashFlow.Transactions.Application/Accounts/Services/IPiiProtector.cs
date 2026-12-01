namespace CashFlow.Transactions.Application.Accounts.Services;

public interface IPiiProtector
{
    string Encrypt(string plainText);

    string Decrypt(string cipherText);

    string BlindIndex(string value);
}
