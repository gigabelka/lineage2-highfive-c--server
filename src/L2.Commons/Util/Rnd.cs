// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/util/Rnd.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.Commons.Util;

/// <summary>
/// Random helpers with the reference server's <c>Rnd</c> bounds. <c>Get(bound)</c> excludes the
/// bound; <c>Get(origin, bound)</c> includes both ends. Non-positive bounds return zero.
/// </summary>
/// <remarks>
/// <see cref="Seed"/> makes every call go through one seeded generator, so a run can be repeated.
/// The reference server cannot do this (its <c>ThreadLocalRandom</c> is unseeded); the parity
/// comparisons in milestone M11 need it.
/// </remarks>
public static class Rnd
{
    private static readonly object Gate = new();
    private static Random? _seeded;

    /// <summary>Switches every helper to a generator seeded with <paramref name="seed"/>.</summary>
    public static void Seed(int seed)
    {
        lock (Gate)
        {
            _seeded = new Random(seed);
        }
    }

    /// <summary>Returns to the unseeded system generator.</summary>
    public static void ResetSeed()
    {
        lock (Gate)
        {
            _seeded = null;
        }
    }

    public static bool NextBoolean() => Next(random => random.Next(2) == 1);

    public static int Get(int bound) => bound <= 0 ? 0 : Next(random => random.Next(bound));

    public static int Get(int origin, int bound) =>
        origin >= bound ? origin : (int)Next(random => random.NextInt64(origin, (long)bound + 1));

    public static double NextDouble() => Next(random => random.NextDouble());

    /// <summary>A standard normal sample (mean 0, standard deviation 1), by the Box-Muller transform.</summary>
    public static double NextGaussian() => Next(random =>
    {
        var u1 = 1.0 - random.NextDouble();
        var u2 = random.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
    });

    private static T Next<T>(Func<Random, T> draw)
    {
        var seeded = _seeded;
        if (seeded is null)
        {
            return draw(Random.Shared);
        }

        lock (Gate)
        {
            return draw(seeded);
        }
    }
}
