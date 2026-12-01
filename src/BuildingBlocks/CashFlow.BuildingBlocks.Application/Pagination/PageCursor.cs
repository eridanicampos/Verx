using System.Buffers.Text;
using System.Globalization;
using System.Text;

namespace CashFlow.BuildingBlocks.Application.Pagination;

// Cursor opaco para o cliente: Base64Url da chave de ordenação do último item devolvido.
public static class PageCursor
{
    private const char Separator = '|';
    private const string DateFormat = "yyyy-MM-dd";

    public static string Encode(DateTimeOffset instant, Guid id) =>
        EncodePayload(string.Create(CultureInfo.InvariantCulture, $"{instant.UtcTicks}{Separator}{id:N}"));

    public static string Encode(DateOnly date) =>
        EncodePayload(date.ToString(DateFormat, CultureInfo.InvariantCulture));

    public static bool TryDecode(string? cursor, out DateTimeOffset instant, out Guid id)
    {
        instant = default;
        id = default;
        if (!TryDecodePayload(cursor, out var payload))
        {
            return false;
        }

        var parts = payload.Split(Separator);
        if (parts.Length != 2
            || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
            || ticks > DateTimeOffset.MaxValue.UtcTicks
            || !Guid.TryParseExact(parts[1], "N", out id))
        {
            return false;
        }

        instant = new DateTimeOffset(ticks, TimeSpan.Zero);
        return true;
    }

    public static bool TryDecode(string? cursor, out DateOnly date)
    {
        date = default;
        return TryDecodePayload(cursor, out var payload)
            && DateOnly.TryParseExact(payload, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    private static string EncodePayload(string payload) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(payload));

    private static bool TryDecodePayload(string? cursor, out string payload)
    {
        payload = string.Empty;
        if (string.IsNullOrWhiteSpace(cursor))
        {
            return false;
        }

        try
        {
            payload = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(cursor));
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
