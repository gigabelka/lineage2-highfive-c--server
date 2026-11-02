#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/items/RollingDice.java (a dice item rolls a number and shows the die to the characters that
// see the roller) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;
using L2.GameServer.Zones;

namespace L2.GameServer.Items.Handlers;

/// <summary>
/// The dice item: it rolls a number from one to six, shows the die at a point in front of the character and tells the witnesses the number. The item is not
/// spent. The throw is guarded by the dice protector of <c>FloodProtector.ini</c>, as the reference's handler guards it.
/// </summary>
/// <remarks>
/// Three differences from the reference, recorded in <c>docs/items-enchant-henna.md</c>: the reference refuses a throw in the Olympiad, which the port does
/// not have; the die lands at the computed point instead of being moved onto the geodata, because the port ships no geodata; and the reference's system
/// message is the port's line of text.
/// </remarks>
public sealed class RollingDice : IItemHandler
{
    /// <summary>The line the reference sends when the dice protector refuses the throw.</summary>
    public const string TooSoonMessage = "You may not throw the dice at this time. Try again later.";

    /// <summary>The distance in front of the character at which the die lands, as the reference places it.</summary>
    private const double DiceDistance = 40;

    public IReadOnlyList<string> Keys => ["RollingDice"];

    public bool OnItemUse(Player player, ItemInstance item, bool forceUse)
    {
        var notifier = player.Notifier;
        if (notifier is null || !notifier.CanRollDice())
        {
            notifier?.SendMessage(TooSoonMessage);
            return false;
        }

        var number = Random.Shared.Next(1, 7);
        var (x, y, z) = LandingPoint(player);
        notifier.SendDice(player.ObjectId, item.ItemId, number, x, y, z);
        foreach (var witness in WorldRegistry.GetVisibleObjects<Player>(player))
        {
            witness.Notifier?.SendDice(player.ObjectId, item.ItemId, number, x, y, z);
        }

        var line = $"{player.Name} has rolled a {number}.";
        notifier.SendMessage(line);
        if (player.IsInsideZone(ZoneId.Peace))
        {
            foreach (var witness in WorldRegistry.GetVisibleObjects<Player>(player))
            {
                witness.Notifier?.SendMessage(line);
            }
        }
        else if (player.Party is { } party)
        {
            foreach (var member in party.Members)
            {
                if (member != player)
                {
                    member.Notifier?.SendMessage(line);
                }
            }
        }

        return true;
    }

    /// <summary>
    /// The point the die lands at: forty units in the direction the character faces, as the reference computes it. The reference then moves the point onto
    /// the geodata; the port has none, so the computed point is used.
    /// </summary>
    private static (int X, int Y, int Z) LandingPoint(Player player)
    {
        var angle = player.Heading / 182.044444444;
        var radian = angle * (Math.PI / 180);
        var course = Math.PI;
        var x = player.X + (int)(Math.Cos(Math.PI + radian + course) * DiceDistance);
        var y = player.Y + (int)(Math.Sin(Math.PI + radian + course) * DiceDistance);
        return (x, y, player.Z);
    }
}
