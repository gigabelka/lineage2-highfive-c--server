#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/FloodProtectorSettings.java, FloodProtectorConfig.java and FloodProtectorAction.java
// (the settings of one protector and the punishment they carry) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Config;

namespace L2.GameServer.Security;

/// <summary>The punishment a flood protector applies when a client keeps flooding after <see cref="FloodProtectorSettings.PunishmentLimit"/> requests.</summary>
public enum FloodPunishment
{
    /// <summary>No punishment; the requests are refused and counted.</summary>
    None,

    /// <summary>The connection is closed and the character is saved, as a kick would.</summary>
    Kick,

    /// <summary>The account is banned at the login half for <see cref="FloodProtectorSettings.PunishmentTime"/>.</summary>
    Ban,

    /// <summary>
    /// The reference jails the character. The port has no jail, so the client is kicked and the reason is logged instead; the difference is recorded in
    /// <c>docs/hardening.md</c>.
    /// </summary>
    Jail,
}

/// <summary>
/// One flood protector: how many server ticks must pass between two allowed requests, whether the flooding is logged, and how a client that keeps
/// flooding is punished.
/// </summary>
/// <param name="Type">The name of the protector, as the reference logs it, such as <c>ServerBypassFloodProtector</c>.</param>
/// <param name="ProtectionInterval">Ticks of 100 ms in which one request is allowed. Zero allows every request.</param>
/// <param name="LogFlooding">Whether the first refused request of an interval and the count of the refused ones are logged.</param>
/// <param name="PunishmentLimit">The number of refused requests in one interval that triggers the punishment. Zero disables it.</param>
/// <param name="Punishment">The punishment to apply when <paramref name="PunishmentLimit"/> is reached.</param>
/// <param name="PunishmentTime">How long the ban lasts. <see cref="TimeSpan.Zero"/> means the expiration the reference computes for a zero time, which is now.</param>
public sealed record FloodProtectorSettings(
    string Type,
    int ProtectionInterval,
    bool LogFlooding,
    int PunishmentLimit,
    FloodPunishment Punishment,
    TimeSpan PunishmentTime);

/// <summary>The fifteen flood protectors of <c>FloodProtector.ini</c>, keyed by the names the reference logs.</summary>
public sealed record FloodProtectorsConfig(IReadOnlyDictionary<FloodProtectorKind, FloodProtectorSettings> Settings)
{
    private static readonly (FloodProtectorKind Kind, string Key, int DefaultInterval)[] Rows =
    [
        (FloodProtectorKind.UseItem, "UseItem", 4),
        (FloodProtectorKind.RollDice, "RollDice", 42),
        (FloodProtectorKind.ItemPetSummon, "ItemPetSummon", 16),
        (FloodProtectorKind.HeroVoice, "HeroVoice", 100),
        (FloodProtectorKind.GlobalChat, "GlobalChat", 5),
        (FloodProtectorKind.Subclass, "Subclass", 20),
        (FloodProtectorKind.DropItem, "DropItem", 10),
        (FloodProtectorKind.ServerBypass, "ServerBypass", 5),
        (FloodProtectorKind.MultiSell, "MultiSell", 1),
        (FloodProtectorKind.Transaction, "Transaction", 10),
        (FloodProtectorKind.Manufacture, "Manufacture", 3),
        (FloodProtectorKind.SendMail, "SendMail", 100),
        (FloodProtectorKind.CharacterSelect, "CharacterSelect", 30),
        (FloodProtectorKind.ItemAuction, "ItemAuction", 9),
        (FloodProtectorKind.PlayerAction, "PlayerAction", 3),
    ];

    /// <summary>Every protector at an interval of zero: nothing is refused. Tests and a client stack that does not read the file use it.</summary>
    public static FloodProtectorsConfig Disabled { get; } = new(Rows.ToDictionary(
        row => row.Kind,
        row => new FloodProtectorSettings(row.Kind + "FloodProtector", 0, false, 0, FloodPunishment.None, TimeSpan.Zero)));

    /// <summary>Reads the fifteen protectors from <c>FloodProtector.ini</c>.</summary>
    public static FloodProtectorsConfig From(IniConfigReader ini) => new(Rows.ToDictionary(
        row => row.Kind,
        row =>
        {
            var prefix = "FloodProtector" + row.Key;
            return new FloodProtectorSettings(
                row.Kind + "FloodProtector",
                ini.GetInt(prefix + "Interval", row.DefaultInterval),
                ini.GetBool(prefix + "LogFlooding", false),
                ini.GetInt(prefix + "PunishmentLimit", 0),
                ParsePunishment(ini.GetString(prefix + "PunishmentType", "none")),
                TimeSpan.FromMinutes(ini.GetInt(prefix + "PunishmentTime", 0)));
        }));

    /// <summary>The settings of one protector.</summary>
    public FloodProtectorSettings this[FloodProtectorKind kind] => Settings[kind];

    /// <summary>An unknown punishment name is none, as the reference treats it: it logs the unknown type and applies nothing.</summary>
    private static FloodPunishment ParsePunishment(string value) =>
        Enum.TryParse<FloodPunishment>(value, ignoreCase: true, out var parsed) ? parsed : FloodPunishment.None;
}

/// <summary>The fifteen protectors the reference declares, in its order.</summary>
public enum FloodProtectorKind
{
    UseItem,
    RollDice,
    ItemPetSummon,
    HeroVoice,
    GlobalChat,
    Subclass,
    DropItem,
    ServerBypass,
    MultiSell,
    Transaction,
    Manufacture,
    SendMail,
    CharacterSelect,
    ItemAuction,
    PlayerAction,
}
