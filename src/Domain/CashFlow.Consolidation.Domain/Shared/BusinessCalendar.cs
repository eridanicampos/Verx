namespace CashFlow.Consolidation.Domain.Shared;

// O dia de negócio de um lançamento é a data UTC do instante em que ele ocorreu.
public static class BusinessCalendar
{
    public static DateOnly DateOf(DateTimeOffset instant) => DateOnly.FromDateTime(instant.UtcDateTime);
}
