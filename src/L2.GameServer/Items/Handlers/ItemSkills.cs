#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/items/{ItemSkills,ItemSkillsTemplate,Elixir}.java (the use of an item that gives a skill, and
// the Elixir variant that only refuses a pet's use) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;

namespace L2.GameServer.Items.Handlers;

/// <summary>
/// The use of an item that gives a skill: a potion, a scroll, a capsule or an elixir. The work is <see cref="Player.UseItemSkills"/>, because the item and
/// the character's skills are the character's state. The elixir's separate class in the reference only adds the check that the user is a character, which
/// every item use of the port already is.
/// </summary>
public sealed class ItemSkills : IItemHandler
{
    /// <summary>The names the datapack gives the handler: its own, the template's, and the elixir's.</summary>
    public IReadOnlyList<string> Keys => ["ItemSkills", "ItemSkillsTemplate", "Elixir"];

    public bool OnItemUse(Player player, ItemInstance item, bool forceUse) => player.UseItemSkills(item);
}
