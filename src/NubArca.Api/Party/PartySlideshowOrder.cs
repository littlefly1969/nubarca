using NubArca.Api.Domain;

namespace NubArca.Api.Party;

/// <summary>
/// The order a party's slideshow plays its two pools in: media sent BEFORE the
/// party (its "sent before" subalbum) and the party's own (everything else).
///
/// <para>Mixed is PROPORTIONAL, not one-and-one. Each pool keeps its own album
/// order and is spread evenly over one round: item <c>i</c> of a pool of
/// <c>n</c> sits at <c>(i + ½) / n</c>, and the two pools are merged by that
/// position. Fifty sent before and one taken at the party play the one once,
/// in the middle of the fifty — never every other slide.</para>
///
/// <para>Pure and deterministic: the television polls, and the same album must
/// come back in the same order every time so the slide on screen keeps its
/// place.</para>
/// </summary>
public static class PartySlideshowOrder
{
    public static IReadOnlyList<T> Arrange<T>(IReadOnlyList<T> items, Func<T, bool> isPreSubmitted, string? source)
    {
        var pre = items.Where(isPreSubmitted).ToList();
        var live = items.Where(i => !isPreSubmitted(i)).ToList();
        return source switch
        {
            PartySlideshowSources.PreSubmitted => pre,
            PartySlideshowSources.Live => live,
            _ => Interleave(pre, live),
        };
    }

    public static IReadOnlyList<T> Interleave<T>(IReadOnlyList<T> first, IReadOnlyList<T> second)
    {
        if (first.Count == 0) return second;
        if (second.Count == 0) return first;

        var result = new List<T>(first.Count + second.Count);
        int a = 0, b = 0;
        while (a < first.Count || b < second.Count)
        {
            if (b >= second.Count) { result.Add(first[a++]); continue; }
            if (a >= first.Count) { result.Add(second[b++]); continue; }
            // Compare (a + ½)/n with (b + ½)/m without floating point:
            // (2a + 1)·m against (2b + 1)·n. Ties go to the first pool.
            var left = (2L * a + 1) * second.Count;
            var right = (2L * b + 1) * first.Count;
            if (left <= right) result.Add(first[a++]);
            else result.Add(second[b++]);
        }
        return result;
    }
}
