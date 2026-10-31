using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Actors;

public sealed class PlayerTests
{
    [Fact]
    public void A_player_is_built_from_its_row_at_the_row_s_point_with_the_template_s_speeds_and_collision()
    {
        var registry = WorldFixture.Create().Registry;
        var record = CharacterRecords.Create(7, "Hero") with { X = 10, Y = 20, Z = 30, CurrentHp = 80, CurrentMp = 25 };

        var player = new Player(registry, record, PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([]));

        player.ObjectId.Should().Be(7);
        player.CharacterId.Should().Be(7);
        player.AccountName.Should().Be("alice");
        (player.X, player.Y, player.Z).Should().Be((10, 20, 30));
        player.CurrentHp.Should().Be(80);
        player.CurrentMp.Should().Be(25);
        player.MaxHp.Should().Be(151, "the level-one gain of 100 times the constitution multiplier of 33, which the test datapack gives as 1 + 33 / 64");
        player.WalkSpeed.Should().BeApproximately(85 * (1 + 30 / 64.0), 1e-9, "the walk speed of the template, with the dexterity multiplier of 30");
        player.RunSpeed.Should().BeApproximately(122 * (1 + 30 / 64.0), 1e-9, "the run speed of the template, with the dexterity multiplier of 30");
        player.MoveSpeed.Should().BeApproximately(85 * (1 + 30 / 64.0), 1e-9, "a character starts walking, so its move speed is the walk speed, with the dexterity multiplier");
        player.IsRunning.Should().BeFalse();
        player.CollisionRadius.Should().Be(7.5);
        player.CollisionHeight.Should().Be(24);
        player.IsFemale.Should().BeFalse();
    }

    [Fact]
    public void A_female_character_has_the_female_collision_of_its_template()
    {
        var registry = WorldFixture.Create().Registry;
        var record = CharacterRecords.Create(8, "Heroine") with { Sex = 1 };

        var player = new Player(registry, record, PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([]));

        player.IsFemale.Should().BeTrue();
        player.CollisionRadius.Should().Be(7.0);
        player.CollisionHeight.Should().Be(23.5);
    }

    [Fact]
    public void Dying_raises_the_death_once_and_leaves_the_character_with_no_hp()
    {
        var fixture = WorldFixture.Create();
        var player = PlayerFixtures.Create(fixture.Registry, 9, "Fallen");
        var deaths = 0;
        player.Died += _ => deaths++;

        player.Die();
        player.Die();

        player.IsDead.Should().BeTrue();
        player.CurrentHp.Should().Be(0);
        deaths.Should().Be(1, "a creature that is dead already is not killed again");
    }

    [Fact]
    public void Reviving_raises_each_vital_to_its_share_and_keeps_a_vital_that_is_above_it()
    {
        var fixture = WorldFixture.Create();
        var player = PlayerFixtures.Create(fixture.Registry, 10, "Phoenix");
        player.Die();

        player.Revive(hpShare: 0.65, mpShare: 0, cpShare: 0).Should().BeTrue();

        player.IsDead.Should().BeFalse();
        player.CurrentHp.Should().BeApproximately(151 * 0.65, 1e-9, "65 per cent of the maximum of 151");
        player.CurrentMp.Should().Be(50, "a zero share keeps the MP the character had");
        player.Revive(hpShare: 0.1, mpShare: 0, cpShare: 0).Should().BeFalse("a living character is not revived");
        player.CurrentHp.Should().BeApproximately(151 * 0.65, 1e-9, "the HP is not lowered by a revive");
    }
}
