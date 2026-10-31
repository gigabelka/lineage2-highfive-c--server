using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.World;

namespace L2.GameServer.Tests.Support;

/// <summary>A player for the world tests: a Human Fighter's row and template, with no items, at the sandbox point.</summary>
internal static class PlayerFixtures
{
    /// <summary>The Human Fighter's template: attributes 40, 30, 33, 21, 11 and 30, walk 85 and run 122, and the male collision of 7.5 by 24.</summary>
    public static readonly PlayerTemplate FighterTemplate = new(
        0,
        Strength: 40,
        Dexterity: 30,
        Constitution: 33,
        Intelligence: 21,
        Wittiness: 11,
        Mentality: 30,
        Walk: 85,
        Run: 122,
        SwimWalk: 50,
        SwimRun: 50,
        CollisionMale: new Collision(7.5, 24),
        CollisionFemale: new Collision(7.0, 23.5));

    public static Player Create(WorldRegistry registry, int objectId, string name) =>
        new(registry, CharacterRecords.Create(objectId, name, account: "account"), FighterTemplate, new PlayerInventory([]));
}
