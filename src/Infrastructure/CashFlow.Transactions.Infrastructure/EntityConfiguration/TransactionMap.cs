using CashFlow.Transactions.Domain.Accounts;
using CashFlow.Transactions.Domain.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CashFlow.Transactions.Infrastructure.EntityConfiguration;

internal sealed class TransactionMap : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.ToTable("Transactions");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Type).HasConversion<string>().HasMaxLength(10);
        builder.Property(t => t.Amount).HasConversion<MoneyConverter>().HasPrecision(18, 2).IsRequired();
        builder.Property(t => t.BalanceAfter).HasConversion<MoneyConverter>().HasPrecision(18, 2).IsRequired();
        builder.Property(t => t.Description)
            .HasConversion(description => description!.Value, value => TransactionDescription.Create(value).Value)
            .HasMaxLength(TransactionDescription.MaxLength);
        builder.Property(t => t.IdempotencyKey)
            .HasConversion(key => key.Value, value => IdempotencyKey.Create(value).Value)
            .HasMaxLength(IdempotencyKey.MaxLength)
            .IsRequired();
        builder.Property(t => t.RequestFingerprint).HasMaxLength(64).IsRequired();
        builder.Ignore(t => t.SignedAmount);
        builder.Ignore(t => t.Cursor);
        builder.Ignore(t => t.DomainEvents);

        builder.HasOne<Account>().WithMany().HasForeignKey(t => t.AccountId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => new { t.AccountId, t.IdempotencyKey }).IsUnique();
        builder.HasIndex(t => new { t.AccountId, t.OccurredAt });
    }
}
