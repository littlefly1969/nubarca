namespace NubArca.Api.Ai.SubjectCutout;

// What one inference produced, for the requests that follow it: the cutout the
// owner is looking at is the one that is rendered with a bubble, copied,
// downloaded, saved or sent, byte for byte, without running the model again.
//
// Process memory only, bounded in bytes and time, never written anywhere. A
// key names the owner, the photo, the exact bytes behind it (its blob), the
// touched point and the model configuration, so another owner, another
// version of the photo, another point or another model never reads an entry.
// Entries never authorize: the service re-checks the photo is still the
// caller's own, eligible photo before every lookup. Singleton.
public sealed class SubjectCutoutCache
{
    public const long DefaultBudgetBytes = 64L * 1024 * 1024;
    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromMinutes(10);

    private readonly TimeProvider _clock;
    private readonly long _budget;
    private readonly TimeSpan _lifetime;
    private readonly object _gate = new();
    private readonly Dictionary<SubjectCutoutCacheKey, LinkedListNode<Entry>> _entries = new();
    private readonly LinkedList<Entry> _recency = new(); // most recently used first
    private long _bytes;

    public SubjectCutoutCache(TimeProvider clock) : this(clock, DefaultBudgetBytes, DefaultLifetime) { }

    public SubjectCutoutCache(TimeProvider clock, long budgetBytes, TimeSpan lifetime)
    {
        _clock = clock;
        _budget = budgetBytes;
        _lifetime = lifetime;
    }

    public long Bytes { get { lock (_gate) return _bytes; } }
    public int Count { get { lock (_gate) return _entries.Count; } }

    public SubjectCutoutImage? Get(SubjectCutoutCacheKey key)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var node)) return null;
            if (node.Value.ExpiresAt <= _clock.GetUtcNow()) { Remove(node); return null; }
            _recency.Remove(node); _recency.AddFirst(node);
            return node.Value.Image;
        }
    }

    public void Set(SubjectCutoutCacheKey key, SubjectCutoutImage image)
    {
        var size = image.Png.LongLength;
        if (size > _budget) return; // never worth evicting everything for one entry
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var existing)) Remove(existing);
            var now = _clock.GetUtcNow();
            // Expired entries first, then the least recently used.
            for (var node = _recency.Last; node is not null;)
            {
                var previous = node.Previous;
                if (node.Value.ExpiresAt <= now) Remove(node);
                node = previous;
            }
            while (_bytes + size > _budget && _recency.Last is { } oldest) Remove(oldest);
            var added = _recency.AddFirst(new Entry(key, image, now + _lifetime));
            _entries[key] = added;
            _bytes += size;
        }
    }

    // A photo whose bytes changed, or that left the owner, keeps no entry.
    public void Forget(Guid ownerUserId, Guid fileItemId)
    {
        lock (_gate)
        {
            for (var node = _recency.First; node is not null;)
            {
                var next = node.Next;
                if (node.Value.Key.OwnerUserId == ownerUserId && node.Value.Key.FileItemId == fileItemId) Remove(node);
                node = next;
            }
        }
    }

    private void Remove(LinkedListNode<Entry> node)
    {
        _recency.Remove(node);
        _entries.Remove(node.Value.Key);
        _bytes -= node.Value.Image.Png.LongLength;
    }

    private sealed record Entry(SubjectCutoutCacheKey Key, SubjectCutoutImage Image, DateTimeOffset ExpiresAt);
}

// Point null: every subject. Model: the configuration that decides the pixels.
public readonly record struct SubjectCutoutCacheKey(
    Guid OwnerUserId, Guid FileItemId, Guid BlobObjectId, float? PointX, float? PointY, string Model);
