// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/managers/IdManager.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Numerics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using L2.Commons.Config;

namespace L2.Commons.Ids;

/// <summary>
/// Hands out object ids from <c>[FirstObjectId, LastObjectId)</c> using a bitmap, as the reference
/// server's <c>IdManager</c> does.
/// </summary>
/// <remarks>
/// <para>
/// Allocation moves a cursor forward to the next free id. Releasing an id clears its bit but does
/// not move the cursor back, so a released id is reused only after the cursor has wrapped around.
/// That keeps a just-released id from being handed to a new object while clients may still refer
/// to the old one.
/// </para>
/// <para>
/// The bitmap grows on demand. A bit beyond the covered range counts as free, so growth never
/// changes which ids are free.
/// </para>
/// </remarks>
public sealed class IdAllocator
{
    private readonly object _gate = new();
    private readonly int _firstId;
    private readonly int _total;
    private readonly double _resizeThreshold;
    private readonly double _resizeMultiplier;
    private readonly ILogger _logger;
    private ulong[] _words;
    private int _capacity;
    private int _used;
    private int _cursor;

    /// <param name="config">Range and growth settings.</param>
    /// <param name="usedIds">Ids already taken in the database. Ids outside the range are ignored with a warning.</param>
    /// <param name="logger">Receives warnings about ignored ids.</param>
    public IdAllocator(IdManagerConfig config, IEnumerable<int> usedIds, ILogger? logger = null)
    {
        config.Validate();
        _logger = logger ?? NullLogger.Instance;
        _firstId = config.FirstObjectId;
        _total = config.LastObjectId - config.FirstObjectId;
        _resizeThreshold = config.ResizeThreshold;
        _resizeMultiplier = config.ResizeMultiplier;
        _capacity = (int)Math.Min(RoundUpToWord(Math.Max(0, config.InitialCapacity)), _total);
        _words = new ulong[WordsFor(_capacity)];

        foreach (var id in usedIds)
        {
            var bit = id - _firstId;
            if (bit < 0 || bit >= _total)
            {
                _logger.LogWarning("Used object id {Id} is outside [{First}, {Last}); ignored.", id, _firstId, _firstId + _total);
                continue;
            }

            if (bit >= _capacity)
            {
                Grow(bit + 1);
            }

            if (!IsSet(bit))
            {
                SetBit(bit);
                _used++;
            }
        }

        _cursor = FindFree(0);
    }

    /// <summary>Number of bits currently covered by the bitmap. For tests.</summary>
    internal int Capacity
    {
        get
        {
            lock (_gate)
            {
                return _capacity;
            }
        }
    }

    /// <summary>Number of ids still free.</summary>
    public int FreeCount
    {
        get
        {
            lock (_gate)
            {
                return _total - _used;
            }
        }
    }

    /// <summary>Returns the next free id.</summary>
    /// <exception cref="InvalidOperationException">Every id in the range is in use.</exception>
    public int GetNextId()
    {
        lock (_gate)
        {
            if (_cursor < 0)
            {
                throw new InvalidOperationException("No free object id is left in the configured range.");
            }

            var bit = _cursor;
            if (bit >= _capacity)
            {
                Grow(bit + 1);
            }

            SetBit(bit);
            _used++;

            if ((double)_used / _capacity >= _resizeThreshold && _capacity < _total)
            {
                Grow(_capacity + 1);
            }

            _cursor = FindFree(bit + 1);
            if (_cursor < 0)
            {
                _cursor = FindFree(0);
            }

            return _firstId + bit;
        }
    }

    /// <summary>
    /// Makes an id available again. The cursor is not moved back (see the type remarks), except
    /// when the allocator had run out of ids. Releasing an id that is not in use is logged and
    /// otherwise ignored.
    /// </summary>
    public void ReleaseId(int id)
    {
        var bit = id - _firstId;
        lock (_gate)
        {
            if (bit < 0 || bit >= _total)
            {
                _logger.LogWarning("Released object id {Id} is outside the configured range; ignored.", id);
                return;
            }

            if (bit >= _capacity || !IsSet(bit))
            {
                _logger.LogWarning("Released object id {Id} was not in use; ignored.", id);
                return;
            }

            ClearBit(bit);
            _used--;

            // The cursor only moves when there was nothing left to hand out; otherwise it stays put.
            if (_cursor < 0)
            {
                _cursor = bit;
            }
        }
    }

    /// <summary>
    /// First free bit at or after <paramref name="start"/>, or -1 when none is left. Bits at or
    /// beyond the covered capacity are free by definition.
    /// </summary>
    private int FindFree(int start)
    {
        for (var index = start; index < _capacity;)
        {
            var word = index >> 6;
            var free = ~_words[word] & (ulong.MaxValue << (index & 63));
            if (free != 0)
            {
                var found = (word << 6) + BitOperations.TrailingZeroCount(free);
                if (found < _capacity)
                {
                    return found;
                }

                break;
            }

            index = (word + 1) << 6;
        }

        var candidate = Math.Max(start, _capacity);
        return candidate < _total ? candidate : -1;
    }

    private void Grow(int minimumCapacity)
    {
        var grown = Math.Max(minimumCapacity, (long)Math.Ceiling(_capacity * _resizeMultiplier));
        _capacity = (int)Math.Min(RoundUpToWord(grown), _total);
        Array.Resize(ref _words, WordsFor(_capacity));
    }

    private bool IsSet(int bit) => (_words[bit >> 6] & (1UL << (bit & 63))) != 0;

    private void SetBit(int bit) => _words[bit >> 6] |= 1UL << (bit & 63);

    private void ClearBit(int bit) => _words[bit >> 6] &= ~(1UL << (bit & 63));

    private static int WordsFor(int bits) => (bits + 63) >> 6;

    private static long RoundUpToWord(long bits) => (bits + 63) / 64 * 64;
}
