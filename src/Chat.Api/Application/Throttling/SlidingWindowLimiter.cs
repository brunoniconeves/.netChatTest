using Microsoft.Extensions.Caching.Memory;

namespace Chat.Api.Application.Throttling;

/// <summary>
/// Bounded in-memory sliding-window rate limiter.
/// Stores at most N timestamps per key (ring buffer) and expires keys automatically.
/// </summary>
public sealed class SlidingWindowLimiter
{
    private readonly IMemoryCache _cache;

    public SlidingWindowLimiter(IMemoryCache cache)
    {
        _cache = cache;
    }

    public bool TryAcquire(string key, int maxEvents, TimeSpan window, DateTime nowUtc)
    {
        // One key => one small fixed-size buffer.
        var state = _cache.GetOrCreate(key, entry =>
        {
            entry.Size = 1;
            entry.SlidingExpiration = window + window; // keep around a bit longer than the window
            return new RingState(maxEvents);
        })!;

        lock (state.Lock)
        {
            state.PruneOlderThan(nowUtc - window);
            if (state.Count >= maxEvents)
            {
                return false;
            }

            state.Add(nowUtc);
            return true;
        }
    }

    private sealed class RingState
    {
        public object Lock { get; } = new();
        private readonly DateTime[] _timesUtc;
        private int _start;
        private int _count;

        public RingState(int capacity)
        {
            _timesUtc = new DateTime[Math.Max(1, capacity)];
        }

        public int Count => _count;

        public void Add(DateTime timeUtc)
        {
            if (_count < _timesUtc.Length)
            {
                var idx = (_start + _count) % _timesUtc.Length;
                _timesUtc[idx] = timeUtc;
                _count++;
                return;
            }

            // Overwrite oldest (should be rare because caller checks Count first).
            _timesUtc[_start] = timeUtc;
            _start = (_start + 1) % _timesUtc.Length;
        }

        public void PruneOlderThan(DateTime cutoffUtc)
        {
            while (_count > 0 && _timesUtc[_start] < cutoffUtc)
            {
                _start = (_start + 1) % _timesUtc.Length;
                _count--;
            }
        }
    }
}


