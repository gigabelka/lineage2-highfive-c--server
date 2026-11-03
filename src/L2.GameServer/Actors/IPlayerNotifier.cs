#nullable enable
using L2.GameServer.Items;
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// The client of a character: what a game command tells it, and the few questions a command asks it. A character that a client drives has one; a bridge
/// agent, and a character in a unit test, has none, and every notification is then dropped.
/// </summary>
public interface IPlayerNotifier
{
    /// <summary>Shows an HTML page in the character's window.</summary>
    void SendHtml(string html);

    /// <summary>Shows a short line of text, as the reference's <c>sendSysMessage</c> does.</summary>
    void SendMessage(string message);

    /// <summary>Sends the character's item list again, as the reference's <c>sendItemList</c> does.</summary>
    void SendItems();

    /// <summary>Sends the character's own info again, after a change the client has to show.</summary>
    void SendUserInfo();

    /// <summary>Sends the skills the character knows again, after one is learned or taken away, as the reference's <c>sendSkillList</c> does.</summary>
    void SendSkillList();

    /// <summary>
    /// Asks the client to choose the item to enchant with the scroll it just used, as the reference's <c>ChooseInventoryItem</c> does. The client enters its
    /// item-selection mode and answers with the target and, optionally, a support item.
    /// </summary>
    void SendEnchantChoice(int scrollItemId);

    /// <summary>
    /// Answers the choice of the item to enchant with the item's object id, or with zero when the scroll does not fit it, as the reference's
    /// <c>ExPutEnchantTargetItemResult</c> does.
    /// </summary>
    void SendEnchantTargetResult(int objectId);

    /// <summary>
    /// Answers the choice of the support item with its object id, or with zero when it does not fit, as the reference's
    /// <c>ExPutEnchantSupportItemResult</c> does.
    /// </summary>
    void SendEnchantSupportResult(int objectId);

    /// <summary>Tells the client the result of an enchant attempt, as the reference's <c>EnchantResult</c> does.</summary>
    void SendEnchantResult(EnchantResultCode code);

    /// <summary>Asks the client to open the calculator of the item it used, as the reference's <c>ShowCalculator</c> does. The item is not spent.</summary>
    void SendCalculator(int calculatorId);

    /// <summary>Shows a dice roll at the point the die lands, as the reference's <c>Dice</c> does; the roller and the characters that see it receive it.</summary>
    void SendDice(int objectId, int itemId, int number, int x, int y, int z);

    /// <summary>
    /// Tells the client how long an item stays disabled by its reuse delay or by the shared group it belongs to, as the reference's
    /// <c>ExUseSharedGroupItem</c> does. The client greys the icons of the group's items for that long.
    /// </summary>
    void SendSharedGroupReuse(int itemId, int group, long remainingMs, int reuseMs);

    /// <summary>
    /// Whether the client's dice protector allows another throw, as the reference reads it through <c>FloodProtectors.canRollDice</c>. A character with no
    /// client has none to ask, so the dice handler refuses the throw.
    /// </summary>
    bool CanRollDice();

    /// <summary>
    /// Asks the client to choose the item the elemental stone it just used will raise, as the reference's <c>ExChooseInventoryAttributeItem</c> does. The
    /// stone's element and the highest level its kind reaches are shown with it.
    /// </summary>
    void SendAttributeEnchantChoice(ItemInstance stone);

    /// <summary>Tells the client the power an attribute enchant attempt added, as the reference's <c>ExAttributeEnchantResult</c> does.</summary>
    void SendAttributeEnchantResult(int powerToAdd);

    /// <summary>Tells the client what changed in the inventory, as the reference's <c>InventoryUpdate</c> does.</summary>
    void SendItemChanges(IReadOnlyList<ItemUpdate> changes);

    /// <summary>
    /// Opens the deposit window of a warehouse with the items the character may deposit and the Adena it carries, as the reference's
    /// <c>WareHouseDepositList</c> does. The sandbox has no warehouse keeper, so the administrative command opens it.
    /// </summary>
    /// <param name="warehouseType">The window's kind: one for a private warehouse or a freight, four for a clan warehouse.</param>
    /// <param name="items">The items to show.</param>
    void SendWarehouseDepositList(int warehouseType, IReadOnlyList<ItemInstance> items);

    /// <summary>Opens the withdrawal window of a warehouse with its items, as the reference's <c>WareHouseWithdrawalList</c> does.</summary>
    void SendWarehouseWithdrawalList(int warehouseType, IReadOnlyList<ItemInstance> items);

    /// <summary>
    /// Opens the list of the account's characters a freight package may be sent to, as the reference's <c>PackageToList</c> does. The sandbox has no
    /// freight keeper, so the administrative command opens it.
    /// </summary>
    void SendPackageRecipientList(IReadOnlyList<(int ObjectId, string Name)> recipients);

    /// <summary>Opens the list of the items a package may carry to a recipient, as the reference's <c>PackageSendableList</c> does.</summary>
    void SendPackageSendableList(int recipientObjectId, long adena, IReadOnlyList<ItemInstance> items);

    /// <summary>
    /// Opens the window of the items whose elemental attribute may be released, with the price of each, as the reference's
    /// <c>ExShowBaseAttributeCancelWindow</c> does. The sandbox has no merchant with the reference's release bypass, so the administrative command opens it.
    /// </summary>
    void SendAttributeReleaseWindow(IReadOnlyList<ItemInstance> items);

    /// <summary>Tells the client that an attribute was taken off an item, as the reference's <c>ExBaseAttributeCancelResult</c> does.</summary>
    void SendAttributeReleaseResult(int objectId, int element);

    /// <summary>
    /// Opens the window of the hennas the character may draw, as the reference's <c>HennaEquipList</c> does. A client opens it from a symbol maker NPC; the
    /// sandbox has none, so the administrative command opens it.
    /// </summary>
    void SendHennaEquipList(IReadOnlyList<Data.Henna> hennas);

    /// <summary>
    /// Shows another object to the character when it comes into view: a character as the reference's <c>CharInfo</c> does, an NPC as its <c>NpcInfo</c>
    /// does, a servitor as its <c>PetInfo</c> or <c>NpcInfo</c>, and an item on the ground as its <c>DropItem</c> or <c>SpawnItem</c>.
    /// </summary>
    void SeeObject(WorldObject obj);

    /// <summary>Removes an object from the character's view, as the reference's <c>DeleteObject</c> does, when the object leaves it.</summary>
    void ForgetObject(WorldObject obj);

    /// <summary>
    /// Tells the character that a character picked an item up from the ground, as the reference's <c>GetItem</c> does; the picker and the characters that
    /// see it are told.
    /// </summary>
    void SeeItemPicked(GroundItem item, int playerObjectId);

    /// <summary>Tells the character that another creature has started to walk to a point, as the reference's <c>MoveToLocation</c> does.</summary>
    void SeeMove(Creature creature, int destinationX, int destinationY, int destinationZ);

    /// <summary>Tells the character that another creature has stopped where it stands, as the reference's <c>StopMove</c> does.</summary>
    void SeeStop(Creature creature);

    /// <summary>
    /// Tells the character that a creature has swung at another, as the reference's <c>Attack</c> does; the attacker and the characters that see it are told.
    /// The flags carry the miss, the critical, the shield and the soulshot with the grade of the weapon, packed as the reference's <c>Hit</c> packs them.
    /// </summary>
    void SeeAttack(Creature attacker, Creature target, int damage, int flags);

    /// <summary>Tells the character that a creature has started its automatic attack, as the reference's <c>AutoAttackStart</c> does.</summary>
    void SeeAutoAttackStart(Creature creature);

    /// <summary>Tells the character that a creature has stopped its automatic attack, as the reference's <c>AutoAttackStop</c> does.</summary>
    void SeeAutoAttackStop(Creature creature);

    /// <summary>Tells the client that a click or a request was refused, as the reference's <c>ActionFailed</c> does, so that it leaves its waiting state.</summary>
    void SendActionFailed();

    /// <summary>
    /// Tells the character that it has selected a creature, as the reference's <c>MyTargetSelected</c> does. The colour is the level difference against an
    /// attackable creature, and zero otherwise.
    /// </summary>
    void SendMyTargetSelected(Creature target, int levelDifference);

    /// <summary>Corrects the character's view of an object's position, as the reference's <c>ValidateLocation</c> does for a target it has selected.</summary>
    void SendValidateLocation(WorldObject obj);

    /// <summary>Sends the maximum and the current HP of a creature the character targets, as the reference's <c>StatusUpdate</c> does.</summary>
    void SendStatus(Creature target);

    /// <summary>Tells the character that another character has selected an object, as the reference's <c>TargetSelected</c> does for the characters that see it.</summary>
    void SeeTargetSelected(Player selector, WorldObject target);

    /// <summary>Tells the character that a creature has no target any more, as the reference's <c>TargetUnselected</c> does. The creature is told too.</summary>
    void SeeTargetUnselected(Creature who);

    /// <summary>Moves the character on the client to the point the server has for it.</summary>
    void SendTeleport(int x, int y, int z, int heading);

    /// <summary>Tells the client that the character was revived.</summary>
    void SendRevive();

    /// <summary>Tells the client that the character died.</summary>
    void SendDie(bool canTeleport);

    /// <summary>
    /// Closes the connection of the character, as the reference's <c>Disconnection.storeAndDeleteWith</c> does. The character leaves the world and is saved
    /// by the disconnect. A character that no client drives has nothing to close, so an administrative kick of one does nothing.
    /// </summary>
    void Disconnect();
}
