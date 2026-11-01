#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/effects/EffectFlag.java (getMask, which is 1 shifted by the member's position) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.

namespace L2.GameServer.Effects;

/// <summary>The bit of an <see cref="EffectFlagKind"/> in a creature's mask, which is one bit for each flag.</summary>
public static class EffectFlagMask
{
    /// <summary>The bit of one flag: 1 shifted by the flag's position, as the reference computes it.</summary>
    public static int Of(EffectFlagKind flag) => 1 << (int)flag;

    /// <summary>The mask of several flags.</summary>
    public static int Of(IEnumerable<EffectFlagKind> flags)
    {
        var mask = 0;
        foreach (var flag in flags)
        {
            mask |= Of(flag);
        }

        return mask;
    }
}
