using System.Security.Cryptography;
using Aspire.Hosting.Publishing;

namespace CashFlow.AppHost;

// Chave simétrica aleatória em Base64, no formato que o serviço de Lançamentos exige para as chaves de PII.
internal sealed class Base64KeyParameterDefault(int sizeInBytes) : ParameterDefault
{
    public override string GetDefaultValue() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(sizeInBytes));

    public override void WriteToManifest(ManifestPublishingContext context) =>
        throw new NotSupportedException("O AppHost do CashFlow é só para execução local; não gera manifesto de implantação.");
}
