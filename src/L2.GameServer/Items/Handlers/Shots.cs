#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/items/{SoulShots,SpiritShots,BlessedSpiritShot,BeastSoulShot,BeastSpiritShot}.java (the use of
// a shot from the client; the charge itself is the reference's Player.useShot) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;

namespace L2.GameServer.Items.Handlers;

/// <summary>
/// The six shot handlers. Using a shot from the client charges it for the next attack through <see cref="Player.UseShot"/>, which checks the weapon's grade,
/// the number of shots the weapon takes and whether the kind is charged already. The fishing shot is not one of them, since the port has no fishing.
/// </summary>
public sealed class Shots : IItemHandler
{
    public IReadOnlyList<string> Keys =>
    [
        "SoulShots",
        "SpiritShot",
        "BlessedSpiritShot",
        "BeastSoulShot",
        "BeastSpiritShot",
    ];

    public bool OnItemUse(Player player, ItemInstance item, bool forceUse) => player.UseShot(item);
}
