using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Stats;

public sealed class StatTests
{
    [Fact]
    public void The_port_has_the_127_statistics_of_the_reference()
    {
        StatNames.Count.Should().Be(127);
    }

    [Fact]
    public void Every_statistic_has_a_datapack_name_and_the_name_reads_back_to_it()
    {
        var names = Enum.GetValues<Stat>().Select(stat => stat.XmlName()).ToList();

        names.Should().OnlyHaveUniqueItems("two statistics with one name would read the wrong one");
        foreach (var stat in Enum.GetValues<Stat>())
        {
            StatNames.FromXmlName(stat.XmlName()).Should().Be(stat);
        }
    }

    [Theory]
    [InlineData("pAtk", Stat.PowerAttack)]
    [InlineData("mAtkSpd", Stat.MagicAttackSpeed)]
    [InlineData("STR", Stat.StatStr)]
    [InlineData("runSpd", Stat.MoveSpeed)]
    [InlineData("rShld", Stat.ShieldRate)]
    [InlineData("critDmg", Stat.CriticalDamage)]
    [InlineData("regHp", Stat.RegenerateHpRate)]
    public void The_datapack_names_map_to_the_reference_statistics(string name, Stat expected)
    {
        StatNames.FromXmlName(name).Should().Be(expected);
    }

    [Fact]
    public void A_name_that_no_statistic_has_is_refused_as_malformed_data()
    {
        var act = () => StatNames.FromXmlName("notAStat");

        act.Should().Throw<InvalidDataException>().WithMessage("*notAStat*");
    }

    [Fact]
    public void Names_match_exactly_as_the_reference_matches_them()
    {
        StatNames.TryFromXmlName("PAtk", out _).Should().BeFalse("the reference compares the name exactly");
    }
}

public sealed class StatCalculatorTests
{
    private static readonly Creature Effector = PlayerFixtures.Create(WorldFixture.Create().Registry, 1, "Effector");

    [Fact]
    public void Functions_run_in_ascending_order_whatever_the_order_they_were_added_in()
    {
        // A set at order 0 then a multiplication at 20 then an addition at 30 gives (10 * 3) + 5, whichever way round they are added.
        var calculator = StatCalculator.Empty
            .With(new AddFunc(Stat.MaxHp, 30, null, 5, null))
            .With(new MulFunc(Stat.MaxHp, 20, null, 3, null))
            .With(new SetFunc(Stat.MaxHp, 0, null, 10, null));

        calculator.Calc(Effector, null, null, 1).Should().Be(35);
    }

    [Fact]
    public void A_function_added_after_one_of_the_same_order_runs_after_it()
    {
        // Equal orders keep the order of addition: the set comes last here, so its value is the result.
        var calculator = StatCalculator.Empty
            .With(new AddFunc(Stat.MaxHp, 5, null, 1, null))
            .With(new SetFunc(Stat.MaxHp, 5, null, 10, null));

        calculator.Calc(Effector, null, null, 0).Should().Be(10);
    }

    [Fact]
    public void A_calculator_is_copied_when_a_function_is_added_so_a_shared_set_does_not_change()
    {
        var shared = StatCalculator.Empty.With(new AddFunc(Stat.MaxHp, 30, null, 1, null));

        var changed = shared.With(new AddFunc(Stat.MaxHp, 30, null, 100, null));

        shared.Count.Should().Be(1, "a monster that shares the set must not get the buff");
        changed.Count.Should().Be(2);
        shared.Calc(Effector, null, null, 0).Should().Be(1);
    }

    [Fact]
    public void Removing_an_owner_takes_out_its_functions_and_reports_that_it_did()
    {
        var owner = new object();
        var calculator = StatCalculator.Empty
            .With(new AddFunc(Stat.MaxHp, 30, owner, 5, null))
            .With(new AddFunc(Stat.MaxHp, 30, new object(), 7, null));

        var without = calculator.WithoutOwner(owner, out var removed);

        removed.Should().BeTrue();
        without.Count.Should().Be(1);
        without.Calc(Effector, null, null, 0).Should().Be(7);
    }

    [Fact]
    public void Removing_an_owner_that_added_nothing_returns_the_same_set()
    {
        var calculator = StatCalculator.Empty.With(new AddFunc(Stat.MaxHp, 30, new object(), 5, null));

        var same = calculator.WithoutOwner(new object(), out var removed);

        removed.Should().BeFalse();
        same.Should().BeSameAs(calculator);
    }

    [Fact]
    public void A_condition_that_fails_leaves_the_value_as_it_was()
    {
        var never = new NeverCondition();

        new AddFunc(Stat.MaxHp, 30, null, 5, never).Calc(Effector, null, null, 1).Should().Be(1);
        new AddFunc(Stat.MaxHp, 30, null, 5, null).Calc(Effector, null, null, 1).Should().Be(6, "a function with no condition always applies");
    }

    [Fact]
    public void Division_by_zero_gives_infinity_as_the_reference_double_arithmetic_does()
    {
        // The reference catches an exception that a double division never throws, so its value is the IEEE result.
        new DivFunc(Stat.MaxHp, 20, null, 0, null).Calc(Effector, null, null, 1).Should().Be(double.PositiveInfinity);
    }

    private sealed class NeverCondition : IStatCondition
    {
        public bool Test(Creature effector, Creature? effected, IFormulaSkill? skill) => false;
    }
}
