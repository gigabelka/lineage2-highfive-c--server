#nullable enable
namespace L2.GameServer.Administration;

/// <summary>
/// One row of <c>config/AccessLevels.xml</c>: the level, its name and colours, the level whose rights it inherits, and the permissions the reference
/// reads from it. The field set follows <c>data/xsd/AccessLevels.xsd</c>; every <c>access</c> element supplies all of them.
/// </summary>
/// <param name="Level">The numeric access level a character's <c>accesslevel</c> column holds. A negative level is banned.</param>
/// <param name="Name">The display name of the level, such as <c>General GM</c>.</param>
/// <param name="NameColor">The colour of the character's name, as a 24-bit RGB value.</param>
/// <param name="TitleColor">The colour of the character's title, as a 24-bit RGB value.</param>
/// <param name="ChildAccess">The level whose rights this one inherits, or 0 when it inherits none.</param>
/// <param name="IsGm">Whether the level is a game master: only such a level may run an administrative command.</param>
/// <param name="AllowPeaceAttack">Whether the level may attack in a peace zone.</param>
/// <param name="AllowFixedRes">Whether the level may use a fixed resurrection.</param>
/// <param name="AllowTransaction">Whether the level may trade, sell and use a warehouse.</param>
/// <param name="AllowAltG">Whether the level may use the <c>Alt+G</c> commands.</param>
/// <param name="GiveDamage">Whether the level can deal damage.</param>
/// <param name="TakeAggro">Whether a monster can take the level as an aggressor.</param>
/// <param name="GainExp">Whether the level gains experience in a party.</param>
public sealed record AccessLevel(
    int Level,
    string Name,
    int NameColor,
    int TitleColor,
    int ChildAccess,
    bool IsGm,
    bool AllowPeaceAttack,
    bool AllowFixedRes,
    bool AllowTransaction,
    bool AllowAltG,
    bool GiveDamage,
    bool TakeAggro,
    bool GainExp)
{
    /// <summary>The level of a banned account.</summary>
    public const int BannedLevel = -1;

    /// <summary>The default colours of an access level that names none.</summary>
    private const int DefaultColor = 0xFFFFFF;

    /// <summary>
    /// The level the reference returns for a character whose level is not declared, and for the banned level when the file declares none: an ordinary
    /// player's level, with the reference's defaults for the flags.
    /// </summary>
    public static AccessLevel User { get; } = new(
        0,
        "User",
        DefaultColor,
        DefaultColor,
        ChildAccess: 0,
        IsGm: false,
        AllowPeaceAttack: false,
        AllowFixedRes: false,
        AllowTransaction: true,
        AllowAltG: false,
        GiveDamage: true,
        TakeAggro: true,
        GainExp: true);

    /// <summary>The level of a banned account, with the same permissions as an ordinary player. It is used when the file does not declare level -1.</summary>
    public static AccessLevel Banned { get; } = User with { Level = BannedLevel, Name = "Banned" };
}
