using System.Buffers.Text;
using System.Text;
using CashFlow.BuildingBlocks.Application.Pagination;

namespace CashFlow.Transactions.UnitTests.BuildingBlocks;

public sealed class PageCursorTests
{
    private static string Raw(string payload) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(payload));

    [Fact]
    public void Instant_and_id_survive_the_round_trip_without_losing_precision()
    {
        var instant = new DateTimeOffset(2026, 10, 29, 13, 45, 10, TimeSpan.Zero).AddTicks(1234567);
        var id = Guid.NewGuid();

        var cursor = PageCursor.Encode(instant, id);

        PageCursor.TryDecode(cursor, out DateTimeOffset decodedInstant, out Guid decodedId).ShouldBeTrue();
        decodedInstant.ShouldBe(instant);
        decodedId.ShouldBe(id);
    }

    [Fact]
    public void Instant_with_offset_is_decoded_as_the_same_instant_in_utc()
    {
        var instant = new DateTimeOffset(2026, 10, 29, 10, 0, 0, TimeSpan.FromHours(-3));

        PageCursor.TryDecode(PageCursor.Encode(instant, Guid.Empty), out DateTimeOffset decoded, out Guid _).ShouldBeTrue();

        decoded.ShouldBe(instant);
        decoded.Offset.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void Date_survives_the_round_trip()
    {
        var date = new DateOnly(2026, 10, 29);

        PageCursor.TryDecode(PageCursor.Encode(date), out DateOnly decoded).ShouldBeTrue();

        decoded.ShouldBe(date);
    }

    [Fact]
    public void Cursor_is_url_safe()
    {
        var cursor = PageCursor.Encode(DateTimeOffset.MaxValue, Guid.NewGuid());

        cursor.ShouldNotContain('+');
        cursor.ShouldNotContain('/');
        cursor.ShouldNotContain('=');
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("não é base64!")]
    [InlineData("AAAA")]
    public void Malformed_cursor_is_rejected(string? cursor)
    {
        PageCursor.TryDecode(cursor, out DateTimeOffset _, out Guid _).ShouldBeFalse();
        PageCursor.TryDecode(cursor, out DateOnly _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("123")]
    [InlineData("abc|0192f3a17c2e7b1a9f001a2b3c4d5e6f")]
    [InlineData("-1|0192f3a17c2e7b1a9f001a2b3c4d5e6f")]
    [InlineData("99999999999999999999|0192f3a17c2e7b1a9f001a2b3c4d5e6f")]
    [InlineData("638900000000000000|not-a-guid")]
    [InlineData("638900000000000000|0192f3a17c2e7b1a9f001a2b3c4d5e6f|extra")]
    public void Well_encoded_cursor_with_wrong_content_is_rejected_for_instant_and_id(string payload)
    {
        PageCursor.TryDecode(Raw(payload), out DateTimeOffset _, out Guid _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("2026-13-01")]
    [InlineData("29/10/2026")]
    [InlineData("638900000000000000|0192f3a17c2e7b1a9f001a2b3c4d5e6f")]
    public void Well_encoded_cursor_with_wrong_content_is_rejected_for_date(string payload)
    {
        PageCursor.TryDecode(Raw(payload), out DateOnly _).ShouldBeFalse();
    }

    [Fact]
    public void Cursor_of_one_kind_is_not_accepted_as_the_other()
    {
        PageCursor.TryDecode(PageCursor.Encode(new DateOnly(2026, 10, 29)), out DateTimeOffset _, out Guid _).ShouldBeFalse();
        PageCursor.TryDecode(PageCursor.Encode(DateTimeOffset.UnixEpoch, Guid.NewGuid()), out DateOnly _).ShouldBeFalse();
    }
}
