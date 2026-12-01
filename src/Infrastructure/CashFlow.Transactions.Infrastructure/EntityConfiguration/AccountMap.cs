using CashFlow.Transactions.Domain.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CashFlow.Transactions.Infrastructure.EntityConfiguration;

internal sealed class AccountMap : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("Accounts");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.HolderName)
            .HasConversion(name => name.Value, value => HolderName.Create(value).Value)
            .HasMaxLength(HolderName.MaxLength)
            .IsRequired();
        builder.Property(a => a.HolderDocument).HasMaxLength(512).IsRequired();
        builder.Property(a => a.HolderDocumentHash).HasMaxLength(64).IsRequired();
        builder.Property(a => a.Balance).HasConversion<MoneyConverter>().HasPrecision(18, 2).IsRequired();
        builder.Property(a => a.OverdraftLimit)
            .HasConversion(limit => limit.Value.Amount, value => OverdraftLimit.Create(value).Value)
            .HasPrecision(18, 2)
            .IsRequired();
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Version).IsConcurrencyToken();
        builder.Ignore(a => a.DomainEvents);
        builder.HasIndex(a => a.HolderDocumentHash).IsUnique();
    }
}
