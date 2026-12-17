using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace DaysCounter2.Utils;

internal sealed class EventSearch
{
    private (Event Event, string Name)[] snapshot = [];
    private string? lastQuery;
    private CultureInfo? lastCulture;
    private IReadOnlyList<(Event Event, int Index, int Length)> matches = [];

    internal IReadOnlyList<(Event Event, int Index, int Length)> Filter(IReadOnlyList<Event> events, string? query)
    {
        query ??= "";
        var culture = CultureInfo.CurrentCulture;
        if (query == lastQuery && culture.Equals(lastCulture) && Unchanged(events)) return matches;

        var next = new (Event Event, string Name)[events.Count];
        var results = new List<(Event, int, int)>(query.Length == 0 ? events.Count : 0);
        var pattern = TryPattern(query);
        for (int i = 0; i < events.Count; ++i)
        {
            var item = events[i];
            string name = item.name;
            next[i] = (item, name);
            if (query.Length == 0)
            {
                results.Add((item, 0, 0));
                continue;
            }

            // Canonically equivalent Unicode strings can have different UTF-16 lengths.
            int index = culture.CompareInfo.IndexOf(name, query, CompareOptions.IgnoreCase, out int length);
            if (index >= 0)
            {
                results.Add((item, index, length));
                continue;
            }
            if (pattern == null) continue;

            // After a real timeout, keep finding literals without retrying a costly
            // expression for every remaining event or on every timer tick.
            try
            {
                var iterator = pattern.EnumerateMatches(name);
                if (!iterator.MoveNext()) continue;
                var match = iterator.Current;
                index = match.Index;
                int end = index + match.Length;
                // A regex dot matches a UTF-16 code unit. Avoid splitting an emoji
                // across separate text runs when the desktop highlights the match.
                if (match.Length > 0)
                {
                    if (index > 0 && char.IsSurrogatePair(name, index - 1)) --index;
                    if (char.IsSurrogatePair(name, end - 1)) ++end;
                }
                results.Add((item, index, end - index));
            }
            catch (RegexMatchTimeoutException) { pattern = null; }
        }

        snapshot = next;
        lastQuery = query;
        lastCulture = culture;
        return matches = results.AsReadOnly();
    }

    private bool Unchanged(IReadOnlyList<Event> events)
    {
        // Both the list and each event may be edited in place between timer ticks.
        if (events.Count != snapshot.Length) return false;
        for (int i = 0; i < snapshot.Length; ++i)
        {
            var item = events[i];
            if (!ReferenceEquals(item, snapshot[i].Event) || item.name != snapshot[i].Name) return false;
        }
        return true;
    }

    private static Regex? TryPattern(string query)
    {
        // The match timeout doesn't cover parsing. Keep long pasted text usable as a literal.
        if (query.Length > 512 || !query.AsSpan().ContainsAny(@".^$*+?()[]{}|\")) return null;
        try { return new Regex(query, RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(20)); }
        catch (ArgumentException) { return null; }
    }
}
