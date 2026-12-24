using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// What the day grid of a date component works out again for every day of every render, though a render seldom changes
/// it: the few dates every day is compared with (the value, the bounds, today) in the time zone of the component, and
/// the id and the full name of each day.
/// </summary>
internal sealed class BitDayCells
{
    // Enough for the ends of a range, both bounds and today, with room for the ones a click brings in.
    private const int ZonedDates = 8;

    // A year of a grid of three months: a page that browses on starts over rather than keeping every day it passed.
    private const int MaxTexts = 1_500;

    private TimeZoneInfo? _timeZone;
    private int _nextZoned;
    private readonly (long UtcTicks, DateTime Date)[] _zoned = new (long, DateTime)[ZonedDates];

    private string? _idPrefix;
    private string? _pattern;
    private CultureInfo? _culture;
    private readonly Dictionary<DateTime, (string Id, string Name)> _texts = [];

    /// <summary>The date and time in the time zone, converted once for as long as it keeps being asked for.</summary>
    public DateTime ToZone(DateTimeOffset date, TimeZoneInfo timeZone)
    {
        if (ReferenceEquals(timeZone, _timeZone) is false)
        {
            _timeZone = timeZone;
            Array.Fill(_zoned, (-1, default));
        }

        var ticks = date.UtcTicks;

        foreach (var (utcTicks, zoned) in _zoned)
        {
            if (utcTicks == ticks) return zoned;
        }

        var converted = TimeZoneInfo.ConvertTimeFromUtc(date.UtcDateTime, timeZone);

        _zoned[_nextZoned] = (ticks, converted);
        _nextZoned = (_nextZoned + 1) % ZonedDates;

        return converted;
    }

    /// <summary>The id of the button of a day, and the day written in the long date pattern of the culture.</summary>
    public (string Id, string Name) GetTexts(DateTime date, string idPrefix, CultureInfo culture)
    {
        var pattern = culture.DateTimeFormat.LongDatePattern;

        if (ReferenceEquals(culture, _culture) is false || pattern != _pattern || idPrefix != _idPrefix || _texts.Count >= MaxTexts)
        {
            _texts.Clear();
            _culture = culture;
            _pattern = pattern;
            _idPrefix = idPrefix;
        }

        if (_texts.TryGetValue(date, out var texts) is false)
        {
            texts = (FormattableString.Invariant($"{idPrefix}-day-{date.Year:D4}-{date.Month:D2}-{date.Day:D2}"), date.ToString(pattern, culture));
            _texts.Add(date, texts);
        }

        return texts;
    }
}
