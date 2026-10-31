namespace L2.LoginServer.Accounts;

/// <summary>The account data the login server reads and writes. The MySQL implementation is <see cref="MySqlAccountStore"/>.</summary>
public interface IAccountStore
{
    /// <summary>Finds an account. The access level is -1 while a temporary ban is in effect.</summary>
    Task<AccountRecord?> FindAsync(string login, CancellationToken cancellationToken);

    /// <summary>Creates an account with access level 0 and the default last server.</summary>
    Task<AccountRecord> CreateAsync(string login, string passwordHash, string address, CancellationToken cancellationToken);

    Task<AddressRules> GetAddressRulesAsync(string login, CancellationToken cancellationToken);

    /// <summary>Records the time and the address of a login.</summary>
    Task RecordLoginAsync(string login, string address, CancellationToken cancellationToken);

    Task SetLastServerAsync(string login, int serverId, CancellationToken cancellationToken);

    Task SetAccessLevelAsync(string login, int accessLevel, CancellationToken cancellationToken);

    /// <summary>Stores the absolute time, in Unix milliseconds, until which the account is banned.</summary>
    Task SetTemporaryBanAsync(string login, long untilMilliseconds, CancellationToken cancellationToken);

    /// <summary>Changes the password only when the current hash matches. Returns whether the change was made.</summary>
    Task<bool> ChangePasswordAsync(string login, string currentHash, string newHash, CancellationToken cancellationToken);

    /// <summary>Stores the address and the hops that a client reported.</summary>
    Task SetTracertAsync(string login, string address, IReadOnlyList<string> hops, CancellationToken cancellationToken);
}
