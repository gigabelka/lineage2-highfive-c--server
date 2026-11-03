using L2.GameServer.Actors;
using L2.GameServer.Items;
using L2.GameServer.World;

namespace L2.GameServer.Tests.Support;

/// <summary>A character's client, replaced by a list of everything it would have been told.</summary>
internal sealed class RecordingNotifier : IPlayerNotifier
{
    public List<string> Messages { get; } = [];

    public List<string> Pages { get; } = [];

    public int ItemsSent { get; private set; }

    public int UserInfosSent { get; private set; }

    public int SkillListsSent { get; private set; }

    public List<(int X, int Y, int Z, int Heading)> Teleports { get; } = [];

    public int RevivesSent { get; private set; }

    public List<bool> DeathsSent { get; } = [];

    /// <summary>How many times the character was told to disconnect, as an administrative kick does.</summary>
    public int Disconnects { get; private set; }

    /// <summary>The scroll ids the client was asked to choose the item with.</summary>
    public List<int> EnchantChoices { get; } = [];

    /// <summary>The answers to the target choices: the item's object id, or zero for a refusal.</summary>
    public List<int> EnchantTargetResults { get; } = [];

    /// <summary>The answers to the support item choices: its object id, or zero for a refusal.</summary>
    public List<int> EnchantSupportResults { get; } = [];

    /// <summary>The result codes of the attempts.</summary>
    public List<EnchantResultCode> EnchantResults { get; } = [];

    /// <summary>The calculator item ids the client was asked to open.</summary>
    public List<int> Calculators { get; } = [];

    /// <summary>The dice rolls the client was shown: the roller, the item, the number and the point.</summary>
    public List<(int ObjectId, int ItemId, int Number, int X, int Y, int Z)> Dice { get; } = [];

    /// <summary>The shared reuse group updates the client was told: the item, the group, the time left and the delay.</summary>
    public List<(int ItemId, int Group, long RemainingMs, int ReuseMs)> SharedGroupReuses { get; } = [];

    /// <summary>Whether the dice protector allows a throw. A test sets it to false to refuse one.</summary>
    public bool DiceAllowed { get; set; } = true;

    /// <summary>The elemental stones whose attribute choice the client was asked for.</summary>
    public List<ItemInstance> AttributeEnchantChoices { get; } = [];

    /// <summary>The powers the attribute enchant attempts reported.</summary>
    public List<int> AttributeEnchantResults { get; } = [];

    /// <summary>The changes of each inventory update.</summary>
    public List<IReadOnlyList<ItemUpdate>> ItemChanges { get; } = [];

    /// <summary>The objects the character was shown when they came into view, in order.</summary>
    public List<WorldObject> ObjectsSeen { get; } = [];

    /// <summary>The objects the character was told to forget when they left its view, in order.</summary>
    public List<WorldObject> ObjectsForgotten { get; } = [];

    /// <summary>The ground items the character was shown being picked up: the item and the character that took it.</summary>
    public List<(GroundItem Item, int PlayerObjectId)> ItemsPicked { get; } = [];

    /// <summary>The walks the character was shown: the creature, and the point it walks to.</summary>
    public List<(Creature Creature, int X, int Y, int Z)> Walks { get; } = [];

    /// <summary>The creatures the character was shown stopping.</summary>
    public List<Creature> Stops { get; } = [];

    /// <summary>The swings the character was shown: the attacker, the target, the damage and the flags of the hit.</summary>
    public List<(Creature Attacker, Creature Target, int Damage, int Flags)> AttacksSeen { get; } = [];

    /// <summary>The creatures the character was told have started their automatic attack.</summary>
    public List<Creature> AutoAttackStarts { get; } = [];

    /// <summary>The creatures the character was told have stopped their automatic attack.</summary>
    public List<Creature> AutoAttackStops { get; } = [];

    /// <summary>How many clicks or requests the client was refused with an <c>ActionFailed</c>.</summary>
    public int ActionFailures { get; private set; }

    /// <summary>The selections the character was shown: the object's id and the colour.</summary>
    public List<(int ObjectId, int LevelDifference)> MyTargetsSelected { get; } = [];

    /// <summary>The objects whose position the character was told to correct.</summary>
    public List<WorldObject> LocationsValidated { get; } = [];

    /// <summary>The creatures whose HP the character was sent.</summary>
    public List<Creature> StatusesSent { get; } = [];

    /// <summary>The selections of other characters the character was shown: the selector and the object it selected.</summary>
    public List<(Player Selector, WorldObject Target)> TargetsSeenSelected { get; } = [];

    /// <summary>The creatures the character was shown with no target any more.</summary>
    public List<Creature> TargetsSeenUnselected { get; } = [];

    public void SendHtml(string html) => Pages.Add(html);

    public void SendMessage(string message) => Messages.Add(message);

    public void SendItems() => ItemsSent++;

    public void SendUserInfo() => UserInfosSent++;

    public void SendSkillList() => SkillListsSent++;

    public void SendEnchantChoice(int scrollItemId) => EnchantChoices.Add(scrollItemId);

    public void SendEnchantTargetResult(int objectId) => EnchantTargetResults.Add(objectId);

    public void SendEnchantSupportResult(int objectId) => EnchantSupportResults.Add(objectId);

    public void SendEnchantResult(EnchantResultCode code) => EnchantResults.Add(code);

    public void SendCalculator(int calculatorId) => Calculators.Add(calculatorId);

    public void SeeObject(WorldObject obj) => ObjectsSeen.Add(obj);

    public void ForgetObject(WorldObject obj) => ObjectsForgotten.Add(obj);

    public void SeeItemPicked(GroundItem item, int playerObjectId) => ItemsPicked.Add((item, playerObjectId));

    public void SeeMove(Creature creature, int destinationX, int destinationY, int destinationZ) => Walks.Add((creature, destinationX, destinationY, destinationZ));

    public void SeeStop(Creature creature) => Stops.Add(creature);

    public void SeeAttack(Creature attacker, Creature target, int damage, int flags) => AttacksSeen.Add((attacker, target, damage, flags));

    public void SeeAutoAttackStart(Creature creature) => AutoAttackStarts.Add(creature);

    public void SeeAutoAttackStop(Creature creature) => AutoAttackStops.Add(creature);

    public void SendActionFailed() => ActionFailures++;

    public void SendMyTargetSelected(Creature target, int levelDifference) => MyTargetsSelected.Add((target.ObjectId, levelDifference));

    public void SendValidateLocation(WorldObject obj) => LocationsValidated.Add(obj);

    public void SendStatus(Creature target) => StatusesSent.Add(target);

    public void SeeTargetSelected(Player selector, WorldObject target) => TargetsSeenSelected.Add((selector, target));

    public void SeeTargetUnselected(Creature who) => TargetsSeenUnselected.Add(who);

    public void SendDice(int objectId, int itemId, int number, int x, int y, int z) => Dice.Add((objectId, itemId, number, x, y, z));

    public void SendSharedGroupReuse(int itemId, int group, long remainingMs, int reuseMs) =>
        SharedGroupReuses.Add((itemId, group, remainingMs, reuseMs));

    public bool CanRollDice() => DiceAllowed;

    public void SendAttributeEnchantChoice(ItemInstance stone) => AttributeEnchantChoices.Add(stone);

    public void SendAttributeEnchantResult(int powerToAdd) => AttributeEnchantResults.Add(powerToAdd);

    public void SendItemChanges(IReadOnlyList<ItemUpdate> changes) => ItemChanges.Add(changes);

    /// <summary>The deposit windows the client was sent: their type and items.</summary>
    public List<(int Type, IReadOnlyList<ItemInstance> Items)> WarehouseDeposits { get; } = [];

    /// <summary>The withdrawal windows the client was sent: their type and items.</summary>
    public List<(int Type, IReadOnlyList<ItemInstance> Items)> WarehouseWithdrawals { get; } = [];

    public void SendWarehouseDepositList(int warehouseType, IReadOnlyList<ItemInstance> items) => WarehouseDeposits.Add((warehouseType, items));

    public void SendWarehouseWithdrawalList(int warehouseType, IReadOnlyList<ItemInstance> items) => WarehouseWithdrawals.Add((warehouseType, items));

    /// <summary>The recipient lists the client was sent: the account's characters a package may go to.</summary>
    public List<IReadOnlyList<(int ObjectId, string Name)>> PackageRecipients { get; } = [];

    /// <summary>The package windows the client was sent: the recipient, the Adena and the items.</summary>
    public List<(int Recipient, long Adena, IReadOnlyList<ItemInstance> Items)> PackageSendableLists { get; } = [];

    public void SendPackageRecipientList(IReadOnlyList<(int ObjectId, string Name)> recipients) => PackageRecipients.Add(recipients);

    public void SendPackageSendableList(int recipientObjectId, long adena, IReadOnlyList<ItemInstance> items) =>
        PackageSendableLists.Add((recipientObjectId, adena, items));

    /// <summary>The items of each attribute release window the client was sent.</summary>
    public List<IReadOnlyList<ItemInstance>> AttributeReleaseWindows { get; } = [];

    /// <summary>The releases the client was told about: the item's object id and the element.</summary>
    public List<(int ObjectId, int Element)> AttributeReleaseResults { get; } = [];

    public void SendAttributeReleaseWindow(IReadOnlyList<ItemInstance> items) => AttributeReleaseWindows.Add(items);

    public void SendAttributeReleaseResult(int objectId, int element) => AttributeReleaseResults.Add((objectId, element));

    /// <summary>The hennas of each equip list the client was sent.</summary>
    public List<IReadOnlyList<L2.GameServer.Data.Henna>> HennaEquipLists { get; } = [];

    public void SendHennaEquipList(IReadOnlyList<L2.GameServer.Data.Henna> hennas) => HennaEquipLists.Add(hennas);

    public void SendTeleport(int x, int y, int z, int heading) => Teleports.Add((x, y, z, heading));

    public void SendRevive() => RevivesSent++;

    public void SendDie(bool canTeleport) => DeathsSent.Add(canTeleport);

    public void Disconnect() => Disconnects++;
}
