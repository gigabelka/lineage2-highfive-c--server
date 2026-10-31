// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/controller/AccountInfo.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.LoginServer.Accounts;

/// <summary>An account as the login server reads it.</summary>
/// <param name="Login">The login, lower case.</param>
/// <param name="PasswordHash">The Base64 SHA-1 of the password, as stored.</param>
/// <param name="AccessLevel">The access level, or -1 while a temporary ban is in effect.</param>
/// <param name="LastServer">The game server the account last played on.</param>
public sealed record AccountRecord(string Login, string PasswordHash, int AccessLevel, int LastServer);

/// <summary>
/// The row of the account query. Dapper fills the properties by name and converts the column types, which a constructor could not:
/// <c>lastServer</c> is a <c>TINYINT</c>, and the driver returns it as a byte-sized number.
/// </summary>
public sealed class AccountRow
{
    public string Login { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public int AccessLevel { get; set; }

    public int LastServer { get; set; }
}

/// <summary>One row of <c>accounts_ipauth</c>.</summary>
public sealed record IpAuthRow(string Ip, string Type);

/// <summary>The address rules of one account.</summary>
/// <param name="Allowed">The addresses allowed to log in. When the list is empty every address is allowed.</param>
/// <param name="Denied">The addresses refused.</param>
public sealed record AddressRules(IReadOnlyList<string> Allowed, IReadOnlyList<string> Denied)
{
    /// <summary>
    /// Whether a login from <paramref name="address"/> may proceed. A non-empty allow list must contain the address, and the
    /// deny list must not contain it. This is the reference's <c>canCheckin</c>.
    /// </summary>
    public bool Permits(string address) =>
        (Allowed.Count == 0 || Allowed.Contains(address, StringComparer.Ordinal))
        && !Denied.Contains(address, StringComparer.Ordinal);
}
