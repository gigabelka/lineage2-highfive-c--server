using L2.GameServer.Actors;
using L2.GameServer.Characters;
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
        CollisionFemale: new Collision(7.0, 23.5),
        PAtk: 4,
        MAtk: 6,
        PDef: 80,
        MDef: 41,
        CritRate: 4,
        PAtkSpd: 300,
        MAtkSpd: 333,
        AtkRange: 40,
        RndDam: 10);

    /// <summary>The level-up table of the test datapack, which holds class 0 at the level-one gains the fighter template uses.</summary>
    public static PlayerLevelUps LevelUps => TestDatapack.Shared.LevelUps;

    /// <summary>A fighter with a sword in its right hand, so that its weapon random damage is zero and its formulas are exact.</summary>
    public static Player CreateWithSword(WorldRegistry registry, int objectId, string name)
    {
        var sword = new ItemInstance(
            9001,
            new ItemTemplate(2369, "Squire's Sword", ItemKind.Weapon, BodyPart.RHand),
            1,
            0,
            ItemLocation.Paperdoll,
            Paperdoll.RightHand);
        return new Player(registry, CharacterRecords.Create(objectId, name, account: "account"), FighterTemplate, LevelUps, new PlayerInventory([sword]));
    }

    /// <summary>A fighter with the given items on its paperdoll, for the checks that read what a character wears.</summary>
    public static Player CreateWearing(WorldRegistry registry, int objectId, string name, params ItemInstance[] worn) =>
        new(registry, CharacterRecords.Create(objectId, name, account: "account"), FighterTemplate, LevelUps, new PlayerInventory(worn));

    public static Player Create(WorldRegistry registry, int objectId, string name, int level = 1, int clanId = 0, int karma = 0, int classId = 0, int accessLevel = 0) =>
        new(registry, CharacterRecords.Create(objectId, name, account: "account", classId: classId, level: level, karma: karma, clanId: clanId, accessLevel: accessLevel), FighterTemplate, LevelUps, new PlayerInventory([], WorldFixture.NextObjectId));
}
