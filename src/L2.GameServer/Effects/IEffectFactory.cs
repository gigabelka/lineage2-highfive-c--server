#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/handler/EffectHandler.java (the lookup of an effect handler by the name of its datapack element, and the creation of the effect with it) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Documents;

namespace L2.GameServer.Effects;

/// <summary>
/// Creates the effect of a datapack template: the handler its name picks, with the template's values. A skill calls it when an effect is first applied,
/// not when the skill is loaded, so a datapack whose effects have no handler yet still loads.
/// </summary>
public interface IEffectFactory
{
    /// <exception cref="NotSupportedException">The handler of the effect is not implemented yet.</exception>
    Effect Create(EffectTemplate effectTemplate);
}

/// <summary>
/// The factory of the datapack's effects. The 165 handlers are stubs until their waves of M6d land, so every creation names the effect it cannot make.
/// The effects that the tests need come from a factory of their own.
/// </summary>
public sealed class DatapackEffectFactory : IEffectFactory
{
    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always, until the handlers of M6d land.</exception>
    public Effect Create(EffectTemplate effectTemplate) =>
        throw new NotSupportedException($"The effect {effectTemplate.Name} has no handler yet; its wave comes with M6d.");
}
