using System.Runtime.CompilerServices;
using DaysCounter2.Utils;

internal static class SearchChecks
{
    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? message = null)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    internal static void Run()
    {
        var search = new EventSearch();
        var first = new Event { name = "a0b A.B a.b" };
        var second = new Event { name = "a1b a2b" };
        var shortName = new Event { name = "a" };
        var events = new List<Event> { first, second, shortName };
        var all = search.Filter(events, null);
        Check(all.Count == 3 && all.All(row => row.Index == 0 && row.Length == 0));
        Check(ReferenceEquals(all, search.Filter(events, "")));
        var matched = search.Filter(events, "a.b");
        Check(matched.Count == 2 && matched[0] == (first, 4, 3) && matched[1] == (second, 0, 3));
        Check(ReferenceEquals(matched, search.Filter(events.ToArray(), "a.b")));
        Check(!ReferenceEquals(matched, search.Filter(events, "A.B")));
        Check(search.Filter(events, " ").Count == 2);
        Check(search.Filter(events, @"\d+").First() == (first, 1, 1));
        Check(search.Filter(events, "^a$").Single() == (shortName, 0, 1));
        Check(search.Filter(events, "(?=1)").Single() == (second, 1, 0));

        // An edit, even to a previously hidden event, must invalidate cached rows.
        var before = search.Filter(events, "a.b");
        shortName.name = "A3b";
        var renamed = search.Filter(events, "a.b");
        Check(!ReferenceEquals(before, renamed) && renamed.Count == 3);
        events.Reverse();
        var reordered = search.Filter(events, "a.b");
        Check(!ReferenceEquals(renamed, reordered) && reordered[0].Event == shortName);
        events[0] = new Event { name = shortName.name };
        var replaced = search.Filter(events, "a.b");
        Check(!ReferenceEquals(reordered, replaced) && replaced[0].Event == events[0]);
        events.RemoveAt(0);
        Check(search.Filter(events, "a.b").Count == 2);
        events.Clear();
        Check(search.Filter(events, "a.b").Count == 0);

        var unicode = new Event { name = "🌙生日 [Café]" };
        events.Add(unicode);
        Check(search.Filter(events, "生日").Single() == (unicode, 2, 2));
        Check(search.Filter(events, "CAFÉ").Single() == (unicode, 6, 4));
        Check(search.Filter(events, "🌙").Single() == (unicode, 0, 2));
        Check(search.Filter(events, "^.").Single() == (unicode, 0, 2));
        Check(search.Filter(events, "[").Single() == (unicode, 5, 1));
        Check(search.Filter(events, "(((").Count == 0);
        var many = Enumerable.Repeat(second, 20_000).ToArray();
        Check(search.Filter(many, "^a[1-9]").Count == many.Length);

        // Long or pathological patterns must still allow literal results later in the list.
        string longQuery = new string('(', 10_000);
        events.Add(new Event { name = longQuery });
        Check(search.Filter(events, longQuery).Single().Length == longQuery.Length);
        const string costly = "^(a+)+$";
        var literal = new Event { name = costly };
        events = Enumerable.Range(0, 100).Select(_ => new Event { name = new string('a', 80) + "!" }).ToList();
        events.Add(literal);
        var fallback = search.Filter(events, costly);
        Check(fallback.Single() == (literal, 0, costly.Length));
        Check(ReferenceEquals(fallback, search.Filter(events, costly)));
        Console.WriteLine("PASS event filter, cached rows, Unicode highlights, regex fallback and timeout");
    }
}
