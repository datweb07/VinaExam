using System.Globalization;
using System.Text;

namespace VinaExam.Application.Common.Pagination;

/// <summary>
/// URL-safe Base64 encoder/decoder for keyset pagination cursors composed of
/// <c>(TimestampUtcTicks, Id)</c> pairs so chronological feeds paginate in O(1) without <c>OFFSET</c>.
/// </summary>
public static class KeysetCursor
{
    public static string Encode(DateTimeOffset timestampUtc, Guid id)
    {
        var raw = $"{timestampUtc.UtcTicks}:{id:N}";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static bool TryDecode(string? cursor, out DateTimeOffset timestampUtc, out Guid id)
    {
        timestampUtc = default;
        id = Guid.Empty;

        if (string.IsNullOrWhiteSpace(cursor) || cursor.Length > 128)
        {
            return false;
        }

        try
        {
            var base64 = cursor.Trim().Replace('-', '+').Replace('_', '/');
            var mod = base64.Length % 4;
            if (mod > 0)
            {
                base64 = base64.PadRight(base64.Length + (4 - mod), '=');
            }

            var text = Encoding.UTF8.GetString(Convert.FromBase64String(base64));
            var sep = text.IndexOf(':');
            if (sep <= 0 || sep >= text.Length - 1)
            {
                return false;
            }

            if (!long.TryParse(text.AsSpan(0, sep), NumberStyles.Integer, CultureInfo.InvariantCulture, out var ticks)
                || ticks < DateTimeOffset.MinValue.UtcTicks
                || ticks > DateTimeOffset.MaxValue.UtcTicks)
            {
                return false;
            }

            if (!Guid.TryParseExact(text.AsSpan(sep + 1), "N", out id))
            {
                return false;
            }

            timestampUtc = new DateTimeOffset(ticks, TimeSpan.Zero);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

/// <summary>Dedicated keyset-paginated response envelope for high-volume append-only streams (e.g., Ledger).</summary>
public sealed record KeysetPageResult<T>(
    IReadOnlyList<T> Items,
    int PageSize,
    bool HasNextPage,
    string? NextCursor);
