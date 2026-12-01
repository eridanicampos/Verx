namespace CashFlow.Consolidation.Infrastructure.Messaging;

public enum FailureAction
{
    Retry,
    DeadLetter,
}
