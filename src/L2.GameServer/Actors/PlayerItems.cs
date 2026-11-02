#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Player.java (the wearing of an item and its functions, the shots of a weapon and the automatic shots, the arrows of a bow, and the weight and expertise penalties, which the reference gives as skills) and the item handlers SoulShots and SpiritShots (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Combat;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Items;
using L2.GameServer.Skills;
using L2.GameServer.Stats;

namespace L2.GameServer.Actors;

/// <summary>
/// The items of a character as they act on it: the functions of a worn item, the shots and the automatic shots of the weapon, the arrows of a bow, the class
/// of the attack a weapon makes, and the penalties of the weight and of the grade. The penalties are the datapack's skills, applied through the effect list,
/// as the reference applies them.
/// </summary>
public sealed partial class Player : IEquipListener
{
    /// <summary>The skill of the expertise: its level is the grade a character can use without a penalty.</summary>
    private const int ExpertiseSkillId = 239;

    /// <summary>The skill of the weight penalty, whose level is the penalty's level, 1 to 4.</summary>
    private const int WeightPenaltySkillId = 4270;

    /// <summary>The skill of the weapon's grade penalty, whose level is the penalty's level, 1 to 4.</summary>
    private const int WeaponGradePenaltySkillId = 6209;

    /// <summary>The skill of the armour's grade penalty, whose level is the penalty's level, 1 to 4.</summary>
    private const int ArmorGradePenaltySkillId = 6213;

    /// <summary>The thresholds of the weight penalty, in thousandths of the weight limit: below the first there is no penalty.</summary>
    private static readonly int[] WeightThresholds = [500, 666, 800, 1000];

    /// <summary>The per-mille weight limit the reference's weight formula uses: the constitution bonus times 69000.</summary>
    private const double WeightLimitPerBonus = 69000;

    private readonly HashSet<int> _autoShots = [];
    private readonly Dictionary<int, int> _penaltyLevels = [];
    private readonly Dictionary<int, int> _setSkillLevels = [];

    /// <summary>The skills the worn +4 items give, so that one is applied once and taken away when its item comes off.</summary>
    private readonly HashSet<int> _enchant4SkillIds = [];

    /// <summary>
    /// The item ids of the automatic shots. A character that has one of them in its inventory uses it before each attack, and the reference's client
    /// does the same when the automatic shot is on.
    /// </summary>
    public IReadOnlyCollection<int> AutoShots => _autoShots;

    /// <summary>
    /// Uses the skills an item gives, as the reference's <c>ItemSkillsTemplate</c> handler does: the item's skill is applied at once, its reuse starts, and
    /// the item is spent by its default action. A skill with a stub effect, a condition the port cannot test, or a reuse that has not passed refuses the
    /// use before the item is spent. The item's own reuse delay is started by the client's path when this answers true (see <c>PlayerItemReuse.cs</c>).
    /// </summary>
    /// <returns>Whether the item was used.</returns>
    public bool UseItemSkills(ItemInstance item)
    {
        var references = item.Template.Skills;
        if (references.Count == 0)
        {
            return false;
        }

        var skills = new List<Skill>(references.Count);
        foreach (var reference in references)
        {
            if (Registry.SkillTable.Find(reference.Id, reference.Level) is { } skill)
            {
                skills.Add(skill);
            }
        }

        if (skills.Count == 0)
        {
            return false;
        }

        // A skill whose effect is a stub is refused before anything changes, as the cast flow refuses it.
        try
        {
            foreach (var skill in skills)
            {
                skill.EnsureEffects();
            }
        }
        catch (NotSupportedException)
        {
            return false;
        }

        var hasConsumeSkill = skills.Any(skill => skill.ItemConsumeId > 0);
        foreach (var skill in skills)
        {
            if (!skill.CheckConditions(this, this)
                || IsSkillDisabled(skill)
                || (!item.Template.IsPotion && !item.Template.IsElixir && !item.Template.IsScroll && IsCastingNow)
                || (skill.ItemConsumeCount > 0 && Inventory.GetItemCount(skill.ItemConsumeId) < skill.ItemConsumeCount)
                || skill.GetTargetList(this, onlyFirst: false, this).Count == 0)
            {
                return false;
            }

            SkillCastFlow.MakeTriggerCast(this, skill, this);
            if (skill.ItemConsumeCount > 0)
            {
                Inventory.ConsumeItem(skill.ItemConsumeId, skill.ItemConsumeCount);
            }
        }

        // The item itself is spent by its default action, unless one of its skills spends an item of its own.
        if (CheckItemConsume(item, hasConsumeSkill))
        {
            Inventory.DestroyItem(item, 1);
            Notifier?.SendItemChanges([new ItemUpdate(item, item.Count > 0 ? ItemUpdateKind.Modified : ItemUpdateKind.Removed)]);
        }

        Notifier?.SendUserInfo();
        return true;
    }

    /// <summary>
    /// The reference's <c>checkConsume</c>: a capsule or a reduced-skill item that acts at once is spent by its use, unless one of its skills spends an item.
    /// </summary>
    private static bool CheckItemConsume(ItemInstance item, bool hasConsumeSkill) =>
        item.Template.DefaultAction is ItemActionType.Capsule or ItemActionType.SkillReduce
        && !hasConsumeSkill
        && item.Template.ImmediateEffect;

    /// <summary>Turns the automatic use of a shot on. The shot is used before each attack, while the character has one.</summary>
    public void AddAutoShot(int itemId) => _autoShots.Add(itemId);

    /// <summary>Turns the automatic use of a shot off.</summary>
    public void RemoveAutoShot(int itemId) => _autoShots.Remove(itemId);

    /// <summary>
    /// The class of the attack the character makes. A weapon in the right hand gives its class, a bow among them; without a weapon the class of the template
    /// gives it, as it did before the items.
    /// </summary>
    public override WeaponType AttackType => Inventory.Weapon?.Template.WeaponType is { } type && type != WeaponType.None ? type : base.AttackType;

    /// <summary>
    /// The element of the character's attack: the worn weapon's attribute when it has one, otherwise the element of the highest power, as the reference's
    /// <c>CreatureStat.getAttackElement</c> reads the weapon first.
    /// </summary>
    public override int AttackElement =>
        Inventory.Weapon is { } weapon && weapon.AttackElementType >= 0 ? weapon.AttackElementType : base.AttackElement;

    /// <summary>The arrows of a bow, or the bolts of a crossbow, which the character spends on each shot. Null for any other attack.</summary>
    public override IAmmunition? Ammunition => HasActiveWeapon && AttackType.IsRanged() ? new InventoryAmmunition(this) : null;

    /// <summary>
    /// Connects the inventory to the character and applies what is worn when the character is made: the functions of each worn item, and the penalties that
    /// the weight and the grades give.
    /// </summary>
    internal void InitialiseEquipment()
    {
        Inventory.Listener = this;
        foreach (var item in Inventory.Items.Where(item => item.IsEquipped))
        {
            ApplyWornItem(item);
            RefreshEnchant4Skill(item);
        }

        RefreshPenalties();
    }

    /// <summary>Puts a worn item's functions on the character, and recomputes the penalties.</summary>
    void IEquipListener.OnEquipped(ItemInstance item)
    {
        ApplyWornItem(item);
        RefreshEnchant4Skill(item);
        RefreshPenalties();
    }

    /// <summary>Takes a worn item's functions off the character, and recomputes the penalties.</summary>
    void IEquipListener.OnUnequipped(ItemInstance item)
    {
        item.RemoveElementBonus(this);
        Stats.RemoveOwner(item);
        RefreshEnchant4Skill(item);
        RefreshPenalties();
    }

    /// <summary>
    /// Gives or takes away the skill an armour or a weapon of the datapack gives at an enchant level of 4 or more, as the reference's inventory does on
    /// equip and on unequip. Called after an enchant changes the level too, so an item that reaches +4 while worn gets its skill and one that falls below
    /// loses it.
    /// </summary>
    public void RefreshEnchant4Skill(ItemInstance item)
    {
        if (item.Template.Enchant4SkillRef is not { } reference)
        {
            return;
        }

        if (item.IsEquipped && item.EnchantLevel >= 4)
        {
            if (!_enchant4SkillIds.Add(reference.Id))
            {
                return;
            }

            if (Registry.SkillTable.Find(reference.Id, reference.Level) is { } skill)
            {
                AddSkill(skill);
                skill.ApplyEffects(this, this, self: false, passive: true, instant: false, abnormalTime: 0);
                Notifier?.SendSkillList();
            }

            return;
        }

        if (_enchant4SkillIds.Remove(reference.Id))
        {
            Effects.StopPassive(reference.Id);
            RemoveSkill(reference.Id);
            Notifier?.SendSkillList();
        }
    }

    /// <summary>The items the character carries changed, so the weight penalty is recomputed.</summary>
    void IEquipListener.OnInventoryChanged() => RefreshPenalties();

    /// <summary>
    /// The number of inventory places the character has: 80, as the reference's <c>getInventoryLimit</c> reads its settings for most races, and 100 for a
    /// dwarf. The GM's 250 is not read, because the reference reads it from a configuration key the port does not merge; the item list packet uses the same
    /// two values.
    /// </summary>
    public int InventoryLimit => Race == Race.Dwarf ? 100 : 80;

    /// <summary>
    /// The number of inventory places the character uses: the items it carries that are not quest items, as the reference's <c>getNonQuestSize</c> counts
    /// them. A stack counts once.
    /// </summary>
    public int NonQuestItemCount => Inventory.Items.Count(item => !item.Template.QuestItem);

    /// <summary>The Adena the character carries, over every stack.</summary>
    public long Adena => Inventory.GetItemCount(ItemTemplate.AdenaId);

    /// <summary>
    /// Spends Adena. Nothing is spent when the character does not carry enough, so a caller that needs the price to be paid checks the result.
    /// </summary>
    /// <returns>Whether the amount was spent.</returns>
    public bool ReduceAdena(long amount) => amount <= 0 || Inventory.ConsumeItem(ItemTemplate.AdenaId, amount);

    /// <summary>
    /// Uses a shot: its matching kind is charged for the character's next attack, and the shots the weapon takes are spent. A shot needs a weapon of its
    /// grade, and the kind must not be charged already. A fishing shot is not a shot for a weapon, so it is refused.
    /// </summary>
    /// <returns>Whether the shot was used.</returns>
    public bool UseShot(ItemInstance shot)
    {
        var weapon = Inventory.Weapon;
        if (weapon is null || weapon.Template.Grade != shot.Template.Grade || ShotTypeOf(shot.Template.Handler) is not { } kind)
        {
            return false;
        }

        if (IsChargedShot(kind))
        {
            return false;
        }

        var count = kind == ShotType.SoulShot ? Math.Max(1, weapon.Template.SoulShots) : Math.Max(1, weapon.Template.SpiritShots);
        if (shot.Count < count)
        {
            return false;
        }

        Inventory.DestroyItem(shot, count);
        ChargeShot(kind);
        return true;
    }

    /// <summary>
    /// Uses the automatic shots the character has, each one whose kind is not charged yet. It is called before an attack, so that the attack has its shot.
    /// </summary>
    public void UseAutoShots()
    {
        foreach (var itemId in _autoShots)
        {
            if (Inventory.FindByItemId(itemId) is { } shot)
            {
                UseShot(shot);
            }
        }
    }

    /// <summary>
    /// The paperdoll's worn item has its functions applied: each one without a condition, the enchant functions through <see cref="EnchantFuncs"/>, which
    /// read the item's current enchant level. The item's elemental attributes are applied too, as a power or a resistance, as the reference's inventory does
    /// on equip.
    /// </summary>
    private void ApplyWornItem(ItemInstance item)
    {
        foreach (var template in item.Template.StatFuncs)
        {
            if (template.AttachCondition is not null || template.ApplyCondition is not null)
            {
                continue;
            }

            Stats.AddFunc(template.Name is "enchant" or "enchanthp"
                ? EnchantFuncs.Create(template, item, Inventory.EnchantHpBonuses)
                : EffectFuncs.Create(template, item));
        }

        item.ApplyElementBonus(this);
    }

    /// <summary>
    /// Recomputes the three penalties from what the character carries and wears, and changes the skill that stands for each one when its level has moved:
    /// the weight, the weapon's grade and the armour's grade.
    /// </summary>
    public void RefreshPenalties()
    {
        SetPenalty(WeightPenaltySkillId, WeightPenaltyLevel());
        SetPenalty(WeaponGradePenaltySkillId, WeaponGradePenaltyLevel());
        SetPenalty(ArmorGradePenaltySkillId, ArmorGradePenaltyLevel());
        RefreshArmorSets();
    }

    /// <summary>
    /// Gives the skills of each armour set the character completes, and takes away those of the sets it no longer completes. A skill that two complete sets
    /// give is given once, at the higher of the two levels. A set's shield skills need the shield worn on top of the complete set, and its enchant skills
    /// need every part it names at +6 or more, as the reference's inventory checks them.
    /// </summary>
    private void RefreshArmorSets()
    {
        var worn = Inventory.Items.Where(item => item.IsEquipped).ToList();
        var templates = Inventory.WornTemplates;
        var wanted = new Dictionary<int, int>();
        foreach (var set in Inventory.ArmorSets.Where(set => set.IsComplete(templates)))
        {
            AddSetSkills(wanted, set.Skills);
            if (set.IsShieldWorn(templates))
            {
                AddSetSkills(wanted, set.ShieldSkills);
            }

            if (set.IsEnchanted6(worn))
            {
                AddSetSkills(wanted, set.Enchant6Skills);
            }
        }

        foreach (var skillId in _setSkillLevels.Where(pair => !wanted.TryGetValue(pair.Key, out var want) || want != pair.Value).Select(pair => pair.Key).ToList())
        {
            Effects.StopPassive(skillId);
            _setSkillLevels.Remove(skillId);
        }

        foreach (var (skillId, level) in wanted)
        {
            if (_setSkillLevels.ContainsKey(skillId) || Registry.SkillTable.Find(skillId, level) is not { } skill)
            {
                continue;
            }

            skill.ApplyEffects(this, this, self: false, passive: true, instant: false, abnormalTime: 0);
            _setSkillLevels[skillId] = level;
        }
    }

    /// <summary>Adds the skills of a set to the wanted ones, keeping the higher level when two sets give one skill.</summary>
    private static void AddSetSkills(Dictionary<int, int> wanted, IReadOnlyList<ArmorSetRules.SetSkill> skills)
    {
        foreach (var skill in skills)
        {
            wanted[skill.Id] = Math.Max(skill.Level, wanted.GetValueOrDefault(skill.Id));
        }
    }

    /// <summary>The weight the character can carry before it is overloaded: the constitution bonus, times the limit's factor, times the weight-limit stat.</summary>
    public long MaxLoad => (long)Stats.Calc(Stat.WeightLimit, Math.Floor(BaseBonus(BaseStat.Constitution) * WeightLimitPerBonus), null, null);

    /// <summary>The weight penalty's level: zero below half of the limit, and up to four at the limit and over.</summary>
    public int WeightPenaltyLevel()
    {
        var limit = MaxLoad;
        if (limit <= 0)
        {
            return 0;
        }

        var proportion = Inventory.Weight * 1000 / limit;
        var level = 0;
        foreach (var threshold in WeightThresholds)
        {
            if (proportion >= threshold)
            {
                level++;
            }
        }

        return level;
    }

    /// <summary>The weapon's grade penalty: how far the weapon's grade is above the character's expertise, up to four.</summary>
    public int WeaponGradePenaltyLevel() => Inventory.Weapon is { } weapon ? GradePenalty(weapon.Template.Grade) : 0;

    /// <summary>The armour's grade penalty: how far the highest grade of what is worn, other than the weapon, is above the expertise, up to four.</summary>
    public int ArmorGradePenaltyLevel()
    {
        var highest = Inventory.Items
            .Where(item => item.IsEquipped && item.Template.Kind != ItemKind.Weapon)
            .Select(item => item.Template.Grade)
            .DefaultIfEmpty(ItemGrade.None)
            .Max();
        return GradePenalty(highest);
    }

    /// <summary>The expertise level of the character: the level of its expertise skill, which is zero when it has none.</summary>
    public int ExpertiseLevel => SkillLevel(ExpertiseSkillId);

    /// <summary>The penalty of a grade: the grade's level minus the expertise, between zero and four.</summary>
    private int GradePenalty(ItemGrade grade) => Math.Clamp((int)grade - ExpertiseLevel, 0, 4);

    /// <summary>
    /// Makes the penalty skill of a kind stand at a level: the old level's effects are stopped, and the new level's are applied to the character. A level of
    /// zero leaves none.
    /// </summary>
    private void SetPenalty(int skillId, int level)
    {
        var current = _penaltyLevels.GetValueOrDefault(skillId);
        if (current == level)
        {
            return;
        }

        Effects.StopPassive(skillId);
        _penaltyLevels[skillId] = level;
        if (level > 0 && Registry.SkillTable.Find(skillId, level) is { } skill)
        {
            skill.ApplyEffects(this, this, self: false, passive: true, instant: false, abnormalTime: 0);
        }
    }

    /// <summary>The kind of shot a shot item's handler charges, or null for a handler that is not a weapon's shot.</summary>
    private static ShotType? ShotTypeOf(string handler) => handler switch
    {
        "SoulShots" or "BeastSoulShot" => ShotType.SoulShot,
        "SpiritShot" or "BeastSpiritShot" => ShotType.SpiritShot,
        "BlessedSpiritShot" => ShotType.BlessedSpiritShot,
        _ => null,
    };

    /// <summary>
    /// The arrows of a bow, or the bolts of a crossbow. A shot takes one from the inventory, and the attack is refused when there is none, as the reference's
    /// attack is.
    /// </summary>
    private sealed class InventoryAmmunition(Player owner) : IAmmunition
    {
        public bool TryConsume()
        {
            var kind = owner.Inventory.Weapon?.Template.WeaponType == WeaponType.Crossbow ? EtcItemType.Bolt : EtcItemType.Arrow;
            var ammunition = owner.Inventory.Items.FirstOrDefault(item => item.Template.EtcType == kind && !item.IsEquipped);
            if (ammunition is null)
            {
                return false;
            }

            owner.Inventory.DestroyItem(ammunition, 1);
            return true;
        }
    }
}
