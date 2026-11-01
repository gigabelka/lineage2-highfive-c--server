#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/FloodProtectors.java (the collection of the fifteen protectors of one client)
// (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Security;

/// <summary>
/// The flood protectors of one client. The reference creates one action per declared protector and exposes one <c>can...</c> method per action; the
/// port keeps the same shape. Only the protectors whose packets the port handles are consulted by the packet paths:
/// <see cref="CanSelectCharacter"/> by <c>CharacterSelect</c> and <see cref="CanUseServerBypass"/> by <c>RequestBypassToServer</c>. The others are
/// read from the configuration and kept for the packets the later milestones add; the reference does not consult several of its own entries either.
/// </summary>
public sealed class FloodProtectors
{
    private readonly FloodProtectorAction _useItem;
    private readonly FloodProtectorAction _rollDice;
    private readonly FloodProtectorAction _itemPetSummon;
    private readonly FloodProtectorAction _heroVoice;
    private readonly FloodProtectorAction _globalChat;
    private readonly FloodProtectorAction _subclass;
    private readonly FloodProtectorAction _dropItem;
    private readonly FloodProtectorAction _serverBypass;
    private readonly FloodProtectorAction _multiSell;
    private readonly FloodProtectorAction _transaction;
    private readonly FloodProtectorAction _manufacture;
    private readonly FloodProtectorAction _sendMail;
    private readonly FloodProtectorAction _characterSelect;
    private readonly FloodProtectorAction _itemAuction;
    private readonly FloodProtectorAction _playerAction;

    public FloodProtectors(IFloodProtectedClient client, FloodProtectorsConfig config, Func<int> gameTicks, ILogger logger)
    {
        FloodProtectorAction Action(FloodProtectorKind kind) => new(client, config[kind], gameTicks, logger);
        _useItem = Action(FloodProtectorKind.UseItem);
        _rollDice = Action(FloodProtectorKind.RollDice);
        _itemPetSummon = Action(FloodProtectorKind.ItemPetSummon);
        _heroVoice = Action(FloodProtectorKind.HeroVoice);
        _globalChat = Action(FloodProtectorKind.GlobalChat);
        _subclass = Action(FloodProtectorKind.Subclass);
        _dropItem = Action(FloodProtectorKind.DropItem);
        _serverBypass = Action(FloodProtectorKind.ServerBypass);
        _multiSell = Action(FloodProtectorKind.MultiSell);
        _transaction = Action(FloodProtectorKind.Transaction);
        _manufacture = Action(FloodProtectorKind.Manufacture);
        _sendMail = Action(FloodProtectorKind.SendMail);
        _characterSelect = Action(FloodProtectorKind.CharacterSelect);
        _itemAuction = Action(FloodProtectorKind.ItemAuction);
        _playerAction = Action(FloodProtectorKind.PlayerAction);
    }

    /// <summary>The settings of one protector of this client, which a test or a packet path can read.</summary>
    public FloodProtectorSettings this[FloodProtectorKind kind] => kind switch
    {
        FloodProtectorKind.UseItem => _useItem.Settings,
        FloodProtectorKind.RollDice => _rollDice.Settings,
        FloodProtectorKind.ItemPetSummon => _itemPetSummon.Settings,
        FloodProtectorKind.HeroVoice => _heroVoice.Settings,
        FloodProtectorKind.GlobalChat => _globalChat.Settings,
        FloodProtectorKind.Subclass => _subclass.Settings,
        FloodProtectorKind.DropItem => _dropItem.Settings,
        FloodProtectorKind.ServerBypass => _serverBypass.Settings,
        FloodProtectorKind.MultiSell => _multiSell.Settings,
        FloodProtectorKind.Transaction => _transaction.Settings,
        FloodProtectorKind.Manufacture => _manufacture.Settings,
        FloodProtectorKind.SendMail => _sendMail.Settings,
        FloodProtectorKind.CharacterSelect => _characterSelect.Settings,
        FloodProtectorKind.ItemAuction => _itemAuction.Settings,
        FloodProtectorKind.PlayerAction => _playerAction.Settings,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public bool CanUseItem() => _useItem.CanPerformAction();

    public bool CanRollDice() => _rollDice.CanPerformAction();

    public bool CanUsePetSummonItem() => _itemPetSummon.CanPerformAction();

    public bool CanUseHeroVoice() => _heroVoice.CanPerformAction();

    public bool CanUseGlobalChat() => _globalChat.CanPerformAction();

    public bool CanChangeSubclass() => _subclass.CanPerformAction();

    public bool CanDropItem() => _dropItem.CanPerformAction();

    public bool CanUseServerBypass() => _serverBypass.CanPerformAction();

    public bool CanUseMultiSell() => _multiSell.CanPerformAction();

    public bool CanPerformTransaction() => _transaction.CanPerformAction();

    public bool CanManufacture() => _manufacture.CanPerformAction();

    public bool CanSendMail() => _sendMail.CanPerformAction();

    public bool CanSelectCharacter() => _characterSelect.CanPerformAction();

    public bool CanUseItemAuction() => _itemAuction.CanPerformAction();

    public bool CanPerformPlayerAction() => _playerAction.CanPerformAction();
}
