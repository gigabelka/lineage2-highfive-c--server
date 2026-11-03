#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/GameClient.java, ConnectionState.java and GamePacketHandler.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Net.Sockets;
using System.Security.Cryptography;
using L2.GameServer.Actors;
using L2.GameServer.Administration;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Link;
using L2.GameServer.Movement;
using L2.GameServer.Sandbox;
using L2.GameServer.Security;
using L2.GameServer.World;
using L2.Network.Config;
using L2.Network.Packets;
using L2.Network.Transport;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Clients;

/// <summary>
/// The stages a game client passes through. The reference has six; the port has four: the three the character selection needs, and <c>InGame</c>,
/// which the enter-world packet moves a client to. The reference's other stages come with the milestones that use them.
/// </summary>
public enum GameClientState
{
    Connected,
    Authenticated,
    Entering,
    InGame,
}

/// <summary>
/// One client connection of the game server. The client sends <c>ProtocolVersion</c> first, <c>AuthLogin</c> second, and then the character
/// packets. A packet is dispatched only in the state that allows it, and a packet that is unknown or out of state is logged once and ignored,
/// never answered with a disconnect.
/// </summary>
public sealed partial class GameClient : Client<GameClient>, IFloodProtectedClient
{
    private readonly GameClientServices _services;
    private readonly ILogger _logger;
    private readonly FloodProtectors _flood;
    private volatile GameClientState _state = GameClientState.Connected;
    private volatile IReadOnlyList<CharacterRecord> _selection = [];
    private volatile SecondaryPasswordAuth? _secondaryAuth;

    public GameClient(Socket socket, NetworkConfig config, PacketExecutor executor, ILogger logger, GameClientServices services)
        : base(socket, config, executor, logger)
    {
        _services = services;
        _logger = logger;
        Key = RandomNumberGenerator.GetBytes(8);
        _flood = new FloodProtectors(this, services.Flood ?? FloodProtectorsConfig.Disabled, services.GameTicks ?? (() => 0), logger);
    }

    /// <summary>The eight bytes the key packet carries to the client.</summary>
    internal byte[] Key { get; }

    internal GameClientServices Services => _services;

    internal GameClientState State => _state;

    /// <summary>The protocol revision the client declared, once the server accepted it.</summary>
    internal int ProtocolVersion { get; set; }

    /// <summary>Whether the client declared an allowed revision. <c>AuthLogin</c> is refused until it did.</summary>
    internal bool ProtocolOk { get; set; }

    /// <summary>The account this client logs in with, in lower case. Set once the login half is asked about it.</summary>
    internal string? Account { get; set; }

    /// <summary>The play request the login half accepted. Null until then.</summary>
    internal GameSessionKey? Session { get; private set; }

    /// <summary>The character the client entered at the selection. Null until it selects one.</summary>
    internal CharacterRecord? SelectedCharacter { get; private set; }

    /// <summary>The list of characters the client was last shown. A slot in a character packet is an index into this list.</summary>
    internal IReadOnlyList<CharacterRecord> Selection => _selection;

    /// <summary>
    /// Moves the client to <see cref="GameClientState.Authenticated"/> with the play request the login half accepted, and sends its character list.
    /// The list is read on a worker thread: the caller holds the lock of the account table, and the read blocks on the database.
    /// </summary>
    internal void Accept(GameSessionKey session)
    {
        Session = session;
        _state = GameClientState.Authenticated;
        _ = Task.Run(() =>
        {
            // The second password is read before the list is sent, so a character cannot be selected while its rows are still unread.
            LoadSecondaryAuth();
            SendCharacterList();
        });
    }

    /// <summary>
    /// The character the client is playing, from the enter-world packet until the connection closes. Null before that.
    /// </summary>
    internal Player? Player { get; private set; }

    /// <summary>
    /// Takes a character out of the world. It holds no target and no longer thinks for its attack, and then it leaves the world, so the characters that
    /// saw it are told.
    /// </summary>
    private void LeaveWorld(Player player)
    {
        player.ForgetTarget();
        _services.PlayerAi?.Remove(player);
        player.DecayMe();
    }

    /// <summary>
    /// The account is released first, so the login half hears of the logout at once; then the character leaves the world and its place and vitals are
    /// written. A failed write is logged: the account is already released, and the character keeps the values of its last good save.
    /// </summary>
    protected override void OnDisconnected()
    {
        _services.Authentication.OnClientDisconnected(this);
        var player = Player;
        if (player is null)
        {
            return;
        }

        LeaveWorld(player);
        try
        {
            _services.Loader.Save(player);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "The character {ObjectId} could not be saved when it left the world.", player.ObjectId);
        }
    }

    protected override ReadablePacket<GameClient>? ParsePacket(ref PacketReader reader)
    {
        var opcode = reader.ReadByte();
        if (opcode == GameClientOpcodes.Extended)
        {
            var sub = reader.ReadUInt16();
            return Route(GameClientPackets.Extended, sub, $"0xD0 0x{sub:X4}", extended: true);
        }

        return Route(GameClientPackets.Standard, opcode, $"0x{opcode:X2}");
    }

    /// <summary>The creation screen's templates: the nine starting classes, in the reference's order.</summary>
    internal void SendNewCharacterTemplates()
    {
        var templates = NewCharacterSuccessPacket.StartingClassIds
            .Select(classId => _services.Data.Templates.Find(classId))
            .OfType<PlayerTemplate>()
            .ToList();
        WritePacket(new NewCharacterSuccessPacket(templates));
    }

    /// <summary>
    /// The client picks a character by its slot. The reference loads the character here. The port sends what the selection screen needs and waits
    /// in <see cref="GameClientState.Entering"/> for the enter-world packet, which the next part of the milestone adds.
    /// </summary>
    internal void SelectCharacter(int slot)
    {
        if (!_flood.CanSelectCharacter())
        {
            return;
        }

        if (!CheckSecondaryAuth())
        {
            return;
        }

        var character = FindInSelection(slot);
        if (character is null)
        {
            return;
        }

        // A banned character (negative access level) closes the connection, as the reference does.
        if (character.AccessLevel < 0)
        {
            Close(new ServerClosePacket());
            return;
        }

        var template = _services.Data.Templates.Find(character.ClassId);
        if (template is null)
        {
            _logger.LogWarning(
                "Character {ObjectId} plays class {ClassId}, which has no template in the datapack; it cannot be selected.",
                character.ObjectId,
                character.ClassId);
            return;
        }

        SelectedCharacter = character;
        _state = GameClientState.Entering;
        WritePacket(new SsqInfoPacket());
        WritePacket(new CharacterSelectedPacket(character, template, Session!.Value.PlayOk1, _services.GameMinute()));
    }

    /// <summary>
    /// The client deletes the character in a slot, and then gets its list again with the first character active, as the reference does. A slot
    /// that is not in the list deletes nothing, and the list is sent all the same.
    /// </summary>
    internal void DeleteCharacter(int slot)
    {
        var character = FindInSelection(slot);
        if (character is not null)
        {
            _services.Characters.Delete(character);
            WritePacket(new CharDeleteSuccessPacket());
        }

        var characters = _services.Characters.Load(Account ?? string.Empty);
        _selection = characters;
        WritePacket(CharacterListPacket(characters, activeSlot: 0));
    }

    /// <summary>
    /// The client creates a character. A refusal is answered with its reason. An accepted creation is answered with <c>CharCreateOk</c>, and the
    /// selection is read again, so the new character has its slot. The reference keeps the new list in the client without sending it, and so does
    /// the port.
    /// </summary>
    internal void CreateCharacter(CharacterCreationRequest request)
    {
        var account = Account ?? string.Empty;
        var refusal = _services.Creation.Create(account, request);
        if (refusal is not null)
        {
            WritePacket(new CharCreateFailPacket(refusal.Value));
            return;
        }

        _selection = _services.Characters.Load(account);
        WritePacket(new CharCreateOkPacket());
    }

    /// <summary>
    /// The client enters the world with the character it selected. The character is loaded with its items and placed at the point it left the world
    /// at, then the client is sent its own info and its items. A failed load disconnects the client, as a failed read of the list does, so that the
    /// client is not left in a state with no character. The other packets of the reference's enter-world sequence come with the milestones that
    /// add the systems they describe (see game-network-protocol.md).
    /// </summary>
    internal void EnterWorld()
    {
        var character = SelectedCharacter;
        if (character is null)
        {
            Disconnect();
            return;
        }

        Player player;
        try
        {
            player = _services.Loader.Load(character);
            player.Notifier = new GameClientNotifier(this, player, _services.Data.Experience, _services.Data.Elementals);
            player.SpawnMe(player.X, player.Y, player.Z);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "The character {ObjectId} could not be loaded; the client is disconnected.", character.ObjectId);
            Disconnect();
            return;
        }

        Player = player;
        _services.PlayerAi?.Add(player);
        RestoreSummon(player);
        _state = GameClientState.InGame;
        WritePacket(new UserInfoPacket(player, _services.Data.Experience));
        WritePacket(new ItemListPacket(player.Inventory.Items, showWindow: false));
        WritePacket(new HennaInfoPacket(player));

        // The skills the character learned, restored and rewarded by the load. The reference sends the list at the end of EnterWorld, after the item
        // skills of the inventory are applied; here the worn +4 item's skill is added when the equipment is initialised, and an armour set's skills are
        // effects on the character rather than known skills.
        WritePacket(new SkillListPacket(player));

        // The reuse delays the character left the world with. The reference tells the client the delays of the items it carries and of an etc item's
        // shared group, so the icons of the group stay greyed for the time that is left.
        foreach (var stamp in player.ItemReuseStamps.Values)
        {
            var remaining = player.ItemRemainingReuseMs(stamp.ItemObjectId);
            if (remaining > 0
                && stamp.SharedReuseGroup > 0
                && player.Inventory.FindByObjectId(stamp.ItemObjectId) is { Template.Kind: ItemKind.EtcItem })
            {
                player.Notifier?.SendSharedGroupReuse(stamp.ItemId, stamp.SharedReuseGroup, remaining, stamp.ReuseMs);
            }
        }

        // A character that left the world with no HP enters dead. The client is told after its items, as the reference tells it.
        player.Died += OnDied;
        if (player.CurrentHp < 0.5)
        {
            player.Die();
        }
    }

    /// <summary>
    /// The client asks to return to a point after its death. A request from a character that is alive is ignored. The sandbox has no clan hall, castle,
    /// siege headquarters or fortress, and the fixed resurrection needs an item the port does not give yet, so those points are refused. Every other point
    /// is the village: the character is moved to the sandbox point in the shared world, and then revived with the shares the configuration gives back.
    /// The reference sends the move before the revive, and so does the port.
    /// </summary>
    internal void RestartAtVillage(int pointType)
    {
        var player = Player;
        if (player is null || !player.IsDead)
        {
            return;
        }

        if (pointType is 1 or 2 or 3 or 5 or 6 or 27)
        {
            _logger.LogWarning("Character {ObjectId} asked to restart at point {PointType}, which the sandbox does not offer; the request is refused.", player.ObjectId, pointType);
            return;
        }

        var point = _services.Sandbox.StartPoint;
        player.SetInstanceId(WorldRegistry.UniverseInstanceId);
        player.SetXyz(point.X, point.Y, point.Z);
        WritePacket(new TeleportToLocationPacket(player.ObjectId, point.X, point.Y, point.Z, point.Heading));
        player.Revive(_services.Config.RespawnRestoreHp, _services.Config.RespawnRestoreMp, _services.Config.RespawnRestoreCp);
        WritePacket(new RevivePacket(player.ObjectId));
    }

    /// <summary>
    /// The client returns from the game to the character selection. The character leaves the world and is saved, as the reference's
    /// <c>storeAndDelete</c> does. The account stays in game with the login half, because the client is still connected, and the client is sent its
    /// character list again. A request from a client with no character in the world is ignored, as the reference ignores it. A failed save is logged,
    /// as the disconnect logs it: the character returns to the selection with the values of its last good save.
    /// </summary>
    internal void RestartToSelection()
    {
        var player = Player;
        if (player is null)
        {
            return;
        }

        // The reference refuses a restart while an enchant scroll is active, with the refusal response and an ActionFailed that the port does not have.
        if (player.ActiveEnchantItemId != Player.NoObject)
        {
            WritePacket(new RestartResponsePacket(accepted: false));
            return;
        }

        player.Died -= OnDied;
        LeaveWorld(player);
        try
        {
            _services.Loader.Save(player);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "The character {ObjectId} could not be saved when it returned to the selection.", player.ObjectId);
        }

        Player = null;
        SelectedCharacter = null;
        _state = GameClientState.Authenticated;
        player.Notifier = null;
        WritePacket(new RestartResponsePacket(accepted: true));
        SendCharacterList();
    }

    /// <summary>
    /// The client leaves the game. The reference refuses the request when the character cannot log out, with <c>ActionFailed</c>; the port refuses it
    /// only while an enchant scroll is active, because it has no combat, trade or olympiad states yet. The reference also stores the instance exit
    /// and offers the offline trade; the port has neither. Otherwise the client is sent <c>LeaveWorld</c> and the connection closes behind it; the
    /// disconnect releases the account, takes the character out of the world and saves it, as <c>Disconnection.storeAndDeleteWith</c> does.
    /// </summary>
    internal void LogoutFromGame()
    {
        var player = Player;
        if (player is null)
        {
            Disconnect();
            return;
        }

        if (player.ActiveEnchantItemId != Player.NoObject)
        {
            WritePacket(new ActionFailedPacket());
            return;
        }

        Close(new LeaveWorldPacket());
    }

    /// <summary>
    /// The client walks to a point. A walk to the point the client started from stops the character where it stands, as the reference does. The walk is
    /// the straight line of the movement layer, so a target off the map is ignored, and so is a walk of a dead character. The reference's refusals that
    /// are answered with <c>ActionFailed</c> (too heavy, speaking to an NPC, a door in the way) are not answered: the port has none of those states.
    /// </summary>
    internal void MoveTo(int targetX, int targetY, int targetZ, int originX, int originY, int originZ)
    {
        var player = Player;
        if (player is null || player.IsDead)
        {
            return;
        }

        // A walk the client asks for replaces the attack the character was on, as the reference's client move replaces its intention.
        player.Ai.SetIntentionIdle();
        if (targetX == originX && targetY == originY && targetZ == originZ)
        {
            player.StopMove();
            return;
        }

        player.MoveToLocation(targetX, targetY, targetZ);
    }

    /// <summary>
    /// The client reports where it is while it moves. The check of the movement layer decides whether the server takes the report, corrects the client
    /// with its own place, or ignores the report. A height out of range, or a place out of the map, is answered with the place the server has, as the
    /// reference answers it with its last server position. The port keeps no older place, so the place it has is the one it sends.
    /// </summary>
    internal void ValidatePosition(int x, int y, int z)
    {
        var player = Player;
        if (player is null)
        {
            return;
        }

        var check = ClientPositionCheck.Check(player.Position, x, y, z, player.ClientZ, player.MoveSpeed);
        if (check.Dropped)
        {
            return;
        }

        if (check.RestoreLastServerPosition)
        {
            SendPlace(player);
            return;
        }

        player.ClientZ = z;
        if (check.NewPosition is { } position)
        {
            if (!WorldGeometry.IsInsideX(position.X) || !WorldGeometry.IsInsideY(position.Y))
            {
                SendPlace(player);
                return;
            }

            player.SetXyz(position.X, position.Y, position.Z);
        }

        if (check.SendCorrection)
        {
            WritePacket(new ValidateLocationPacket(player.ObjectId, player.Position));
        }
    }

    /// <summary>
    /// A text the client typed after <c>//</c>. The reference builds the command name by prefixing it; a client that already sends the prefix, as the HTML
    /// bypass does, is not prefixed twice. A character that is not a game master is refused by the dispatcher, silently.
    /// </summary>
    internal void AdminCommand(string text)
    {
        var player = Player;
        if (player is null)
        {
            return;
        }

        var command = text.Trim();
        if (command.Length == 0)
        {
            return;
        }

        if (!command.StartsWith("admin_", StringComparison.OrdinalIgnoreCase))
        {
            command = "admin_" + command;
        }

        _services.Admin?.OnCommand(player, command);
    }

    /// <summary>
    /// The command of an HTML page link. An administrative command goes to the administrator's dispatcher; a line that starts with a dot is a voiced command.
    /// Anything else has no handler in the port and is logged at debug level, not recorded as an ignored packet: the opcode itself is understood.
    /// </summary>
    internal void Bypass(string command)
    {
        if (!_flood.CanUseServerBypass())
        {
            return;
        }

        var player = Player;
        if (player is null)
        {
            return;
        }

        var text = command.Trim();
        if (text.StartsWith("-h ", StringComparison.Ordinal))
        {
            text = text[3..].TrimStart();
        }

        if (text.StartsWith("admin_", StringComparison.OrdinalIgnoreCase))
        {
            _services.Admin?.OnCommand(player, text);
            return;
        }

        if (text.StartsWith('.') && _services.Voiced is not null)
        {
            _services.Voiced.OnCommand(player, text);
            return;
        }

        _logger.LogDebug("The bypass '{Bypass}' of {Character} has no handler.", text, player.Name);
    }

    /// <summary>
    /// A chat line. The port has no chat channels, so an ordinary line is not broadcast. A voiced command (a line that starts with a dot) goes to the voiced
    /// dispatcher, and a line that starts with two slashes is taken as an administrator's command, which some clients send this way.
    /// </summary>
    internal void Say(string text)
    {
        var player = Player;
        if (player is null)
        {
            return;
        }

        var line = text.Trim();
        if (line.StartsWith("//", StringComparison.Ordinal))
        {
            AdminCommand(line[2..]);
        }
        else if (line.StartsWith('.'))
        {
            _services.Voiced?.OnCommand(player, line);
        }
    }

    private void SendPlace(Player player) =>
        WritePacket(new TeleportToLocationPacket(player.ObjectId, player.X, player.Y, player.Z, player.Heading));

    /// <summary>The character died while it is in the world. The dialog of the death is the reference's <c>Die</c> packet, which can teleport.</summary>
    private void OnDied(Creature creature) => WritePacket(new DiePacket(creature.ObjectId, canTeleport: true));

    /// <summary>
    /// Brings back the servitor the character had out when it left the world. A servitor that cannot be brought back is logged, and the character enters
    /// the world without it.
    /// </summary>
    private void RestoreSummon(Player player)
    {
        try
        {
            _services.Loader.RestoreSummon(player);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "The servitor of the character {ObjectId} could not be restored; it enters the world without one.", player.ObjectId);
        }
    }

    private void SendCharacterList()
    {
        try
        {
            var characters = _services.Characters.Load(Account ?? string.Empty);
            _selection = characters;
            WritePacket(CharacterListPacket(characters, activeSlot: -1));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The reference shows an empty list here; the port disconnects, so that a failed read is not taken for an account with no characters.
            _logger.LogError(exception, "The characters of account {Account} could not be read; the client is disconnected.", Account);
            Disconnect();
        }
    }

    private CharSelectionInfoPacket CharacterListPacket(IReadOnlyList<CharacterRecord> characters, int activeSlot) => new(
        Account ?? string.Empty,
        Session!.Value.PlayOk1,
        characters,
        activeSlot,
        _services.Config.MaxCharactersPerAccount,
        _services.Data.Experience,
        _services.Time.GetUtcNow().ToUnixTimeMilliseconds());

    private CharacterRecord? FindInSelection(int slot)
    {
        var selection = _selection;
        return slot >= 0 && slot < selection.Count ? selection[slot] : null;
    }

    private ReadablePacket<GameClient>? Route<TKey>(IReadOnlyDictionary<TKey, GameClientPacketEntry> table, TKey key, string label, bool extended = false)
        where TKey : notnull
    {
        if (!table.TryGetValue(key, out var entry))
        {
            _services.Ignored.Record(label, "unknown", _services.PacketDebug?.DebugUnknownPackets ?? true);
            return null;
        }

        if (entry.State != _state && entry.AlsoIn != _state)
        {
            _services.Ignored.Record(label, $"sent in the {_state} state", _services.PacketDebug?.DebugUnknownPackets ?? true);
            return null;
        }

        var packet = entry.Create();
        var debug = _services.PacketDebug;
        if (debug is not null && (extended ? debug.DebugExClientPackets : debug.DebugClientPackets))
        {
            var name = PacketName(packet);
            if (debug.IsLogged(name))
            {
                _logger.LogDebug("Client packet {Opcode} {Packet} read from {Client}.", label, name, DescribeClient());
            }
        }

        return packet;
    }

    /// <summary>The class name of a packet without its <c>Packet</c> suffix, which is the name the excluded list uses.</summary>
    private static string PacketName(object packet)
    {
        var name = packet.GetType().Name;
        return name.EndsWith("Packet", StringComparison.Ordinal) ? name[..^"Packet".Length] : name;
    }

    /// <summary>Logs a queued server packet when the packet-debug switch is on.</summary>
    protected override void OnPacketQueued(L2.Network.Packets.WritablePacket<GameClient> packet)
    {
        var debug = _services.PacketDebug;
        if (debug is not { DebugServerPackets: true })
        {
            return;
        }

        var name = PacketName(packet);
        if (debug.IsLogged(name))
        {
            _logger.LogDebug("Server packet {Packet} queued for {Client}.", name, DescribeClient());
        }
    }

    // The flood protector's view of this connection.

    bool IFloodProtectedClient.IsGameMaster =>
        Player is { } player && (_services.Admin?.Data.GetAccessLevel(player.AccessLevel).IsGm ?? false);

    string IFloodProtectedClient.DescribeClient() => DescribeClient();

    void IFloodProtectedClient.Kick() => Disconnect();

    /// <summary>
    /// Bans the account at the login half for the duration the punishment gives, and then closes the connection. A client with no account is
    /// closed without a ban, because the login half has no name to ban.
    /// </summary>
    void IFloodProtectedClient.BanAccount(TimeSpan duration)
    {
        if (Account is { Length: > 0 } account)
        {
            var address = RemoteEndPoint?.Address.ToString() ?? string.Empty;
            _services.Link.SendTempBan(account, address, _services.Time.GetUtcNow().Add(duration).ToUnixTimeMilliseconds());
        }

        Disconnect();
    }

    private string DescribeClient()
    {
        if (Player is { } player)
        {
            return $"{player.Name}({player.ObjectId})";
        }

        return Account is { Length: > 0 } account ? account : RemoteEndPoint?.ToString() ?? "unknown client";
    }

    // The second password.

    /// <summary>The second password of the account, once its rows are read. Null while the feature is off or before the read.</summary>
    internal SecondaryPasswordAuth? SecondaryAuth => _secondaryAuth;

    private void LoadSecondaryAuth()
    {
        var config = _services.SecondaryAuth;
        if (config is not { Enabled: true })
        {
            return;
        }

        try
        {
            var auth = new SecondaryPasswordAuth(config, _services.SecondaryAuthStore ?? throw new InvalidOperationException(
                "The second password is enabled but no store is registered."), Account ?? string.Empty);
            auth.Load();
            _secondaryAuth = auth;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "The second password of account {Account} could not be read; the client is disconnected.", Account);
            Disconnect();
        }
    }

    /// <summary>Whether a character may be selected now. A feature that is off allows it; a loaded password that is not answered opens its dialog.</summary>
    private bool CheckSecondaryAuth()
    {
        if (_services.SecondaryAuth is not { Enabled: true })
        {
            return true;
        }

        var auth = _secondaryAuth;
        if (auth is not { IsLoaded: true })
        {
            // The rows are still being read. The client has not been sent its list yet, so it cannot name a character it was shown.
            return false;
        }

        if (auth.IsAuthed)
        {
            return true;
        }

        OpenSecondaryAuthDialog();
        return false;
    }

    /// <summary>Answers <c>RequestEx2ndPasswordCheck</c>: the reference sends the OK window when the feature is off or already answered.</summary>
    internal void SecondaryAuthCheck()
    {
        if (_services.SecondaryAuth is not { Enabled: true } || _secondaryAuth is { IsAuthed: true })
        {
            WritePacket(new Ex2ndPasswordCheckPacket((int)SecondaryAuthWindow.Ok));
            return;
        }

        OpenSecondaryAuthDialog();
    }

    /// <summary>Sends the dialog named by the stored state: a new password, the password, or no dialog.</summary>
    internal void OpenSecondaryAuthDialog()
    {
        var window = _secondaryAuth?.Window ?? SecondaryAuthWindow.New;
        WritePacket(new Ex2ndPasswordCheckPacket((int)window));
    }

    /// <summary>Answers <c>RequestEx2ndPasswordVerify</c> with the reference's three modes.</summary>
    internal void SecondaryAuthVerify(string password)
    {
        if (_services.SecondaryAuth is not { Enabled: true })
        {
            return;
        }

        var auth = _secondaryAuth;
        if (auth is not { IsLoaded: true })
        {
            return;
        }

        switch (auth.Check(password))
        {
            case SecondaryAuthOutcome.Ok:
                WritePacket(new Ex2ndPasswordVerifyPacket(Ex2ndPasswordVerifyPacket.PasswordOk, auth.WrongAttempts));
                break;
            case SecondaryAuthOutcome.WrongPassword:
                WritePacket(new Ex2ndPasswordVerifyPacket(Ex2ndPasswordVerifyPacket.PasswordWrong, auth.WrongAttempts));
                break;
            case SecondaryAuthOutcome.Banned:
                BanForSecondPassword(auth);
                break;
        }
    }

    /// <summary>Answers <c>RequestEx2ndPasswordReq</c>: a first password, or the change of the existing one.</summary>
    internal void SecondaryAuthRequest(int changePassword, string password, string? newPassword)
    {
        if (_services.SecondaryAuth is not { Enabled: true })
        {
            return;
        }

        var auth = _secondaryAuth;
        if (auth is not { IsLoaded: true })
        {
            return;
        }

        var outcome = changePassword switch
        {
            0 => auth.Save(password),
            2 when newPassword is not null => auth.Change(password, newPassword),
            _ => SecondaryAuthOutcome.Refused,
        };
        switch (outcome)
        {
            case SecondaryAuthOutcome.Ok:
                WritePacket(new Ex2ndPasswordAckPacket(Ex2ndPasswordAckPacket.Success));
                break;
            case SecondaryAuthOutcome.WrongPattern:
                WritePacket(new Ex2ndPasswordAckPacket(Ex2ndPasswordAckPacket.WrongPattern));
                break;
            case SecondaryAuthOutcome.WrongPassword:
                WritePacket(new Ex2ndPasswordVerifyPacket(Ex2ndPasswordVerifyPacket.PasswordWrong, auth.WrongAttempts));
                break;
            case SecondaryAuthOutcome.Banned:
                BanForSecondPassword(auth);
                break;
            case SecondaryAuthOutcome.Refused:
                Disconnect();
                break;
        }
    }

    /// <summary>
    /// The maximum of wrong answers: the account is banned at the login half, and the connection closes with the ban packet, as the reference's
    /// <c>close(new Ex2ndPasswordVerify(PASSWORD_BAN, ...))</c> does. The mail the reference also sends is not ported.
    /// </summary>
    private void BanForSecondPassword(SecondaryPasswordAuth auth)
    {
        if (Account is { Length: > 0 } account)
        {
            var address = RemoteEndPoint?.Address.ToString() ?? string.Empty;
            var until = _services.Time.GetUtcNow().Add(_services.SecondaryAuth!.BanTime).ToUnixTimeMilliseconds();
            _services.Link.SendTempBan(account, address, until);
        }

        _logger.LogWarning("Account {Account} answered its second password wrongly {Count} times; it is banned and disconnected.", Account, auth.WrongAttempts);
        Close(new Ex2ndPasswordVerifyPacket(Ex2ndPasswordVerifyPacket.PasswordBan, _services.SecondaryAuth!.MaxAttempts));
    }
}

/// <summary>
/// What every game client reaches: the configuration, the link, the table of accounts, the characters and their creation, the datapack tables,
/// the clock of the time the client sees, and the log of ignored packets. <see cref="GameMinute"/> is the in-game minute of the day.
/// </summary>
public sealed record GameClientServices(
    GameClientConfig Config,
    ILoginLink Link,
    GameAuthentication Authentication,
    IgnoredPacketLog Ignored,
    CharacterList Characters,
    CharacterCreation Creation,
    CharacterLoader Loader,
    SandboxConfig Sandbox,
    GameData Data,
    TimeProvider Time,
    Func<int> GameMinute,
    AdminCommandHandler? Admin = null,
    VoicedCommandHandler? Voiced = null,
    FloodProtectorsConfig? Flood = null,
    SecondaryAuthConfig? SecondaryAuth = null,
    ISecondaryAuthStore? SecondaryAuthStore = null,
    PacketDebugSettings? PacketDebug = null,
    Func<int>? GameTicks = null,
    Handlers.HandlerRegistries? Handlers = null,
    Items.EnchantSettings? Enchant = null,
    AI.PlayerAiTaskManager? PlayerAi = null);
