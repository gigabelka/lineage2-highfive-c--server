#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/security/SecondaryPasswordAuth.java (loadPassword, savePassword, changePassword,
// checkPassword, openDialog and validatePassword) (GPL, Copyright (c) 2013 L2jMobius; see PLAN.md, Licensing).
// See NOTICE in the repository root.
using L2.Commons.Crypto;

namespace L2.GameServer.Security;

/// <summary>The dialog the second password asks for, as the reference's <c>Ex2ndPasswordCheck</c> window types.</summary>
public enum SecondaryAuthWindow
{
    /// <summary>The account has no password yet; the client asks for a new one.</summary>
    New,

    /// <summary>The account has a password; the client asks for it.</summary>
    Prompt,

    /// <summary>The second password is not needed, because the feature is off or the account already answered it.</summary>
    Ok,
}

/// <summary>What a save, a change or a check did.</summary>
public enum SecondaryAuthOutcome
{
    /// <summary>The password matched, was saved, or was changed.</summary>
    Ok,

    /// <summary>The answer was wrong; the count of wrong answers went up.</summary>
    WrongPassword,

    /// <summary>The account reached the maximum of wrong answers and must be banned and disconnected.</summary>
    Banned,

    /// <summary>The new password is not six to eight digits, or it is one the client refuses.</summary>
    WrongPattern,

    /// <summary>A first password was saved while one exists, or a change was asked without one; the reference disconnects the client.</summary>
    Refused,
}

/// <summary>
/// The second password of one account. The reference loads it when the account logs in, saves the Base64 SHA-1 of the password in
/// <c>account_gsdata</c>, counts the wrong answers there, and bans the account at the login half when they reach the configured maximum.
/// </summary>
/// <remarks>
/// The class does not send packets or ban: it returns what happened, and the client translates it into the reference's
/// <c>Ex2ndPasswordCheck</c>, <c>Ex2ndPasswordVerify</c> and <c>Ex2ndPasswordAck</c> packets. The ban is the caller's, through the link's
/// temporary ban; the mail the reference also sends is not ported, because the link drops its <c>SendMail</c> packet.
/// </remarks>
public sealed class SecondaryPasswordAuth(SecondaryAuthConfig config, ISecondaryAuthStore store, string account)
{
    private string? _password;
    private int _wrongAttempts;

    /// <summary>Whether the stored rows were read. A client may not select a character before that, so that a slow read cannot be taken for no password.</summary>
    public bool IsLoaded { get; private set; }

    /// <summary>Whether the account has set a second password.</summary>
    public bool PasswordExists => _password is not null;

    /// <summary>Whether the account answered its second password in this connection.</summary>
    public bool IsAuthed { get; private set; }

    /// <summary>The number of wrong answers since the last success, for the <c>Ex2ndPasswordVerify</c> packet.</summary>
    public int WrongAttempts => _wrongAttempts;

    /// <summary>The dialog the selection should show.</summary>
    public SecondaryAuthWindow Window => !PasswordExists ? SecondaryAuthWindow.New : IsAuthed ? SecondaryAuthWindow.Ok : SecondaryAuthWindow.Prompt;

    /// <summary>Reads the password and the wrong-answer count of the account.</summary>
    public void Load()
    {
        var stored = store.Read(account);
        _password = stored.Password;
        _wrongAttempts = stored.WrongAttempts;
        IsLoaded = true;
    }

    /// <summary>Saves a first password. A wrong pattern is refused without writing anything.</summary>
    public SecondaryAuthOutcome Save(string password)
    {
        RequireLoaded();
        if (PasswordExists)
        {
            return SecondaryAuthOutcome.Refused;
        }

        if (!Validate(password))
        {
            return SecondaryAuthOutcome.WrongPattern;
        }

        var hash = PasswordHasher.Hash(password);
        store.WritePassword(account, hash);
        _password = hash;
        return SecondaryAuthOutcome.Ok;
    }

    /// <summary>Changes the password. The old one is checked with the same count of wrong answers as a selection would.</summary>
    public SecondaryAuthOutcome Change(string oldPassword, string newPassword)
    {
        RequireLoaded();
        if (!PasswordExists)
        {
            return SecondaryAuthOutcome.Refused;
        }

        var check = Check(oldPassword, skipAuth: true);
        if (check != SecondaryAuthOutcome.Ok)
        {
            return check;
        }

        if (!Validate(newPassword))
        {
            return SecondaryAuthOutcome.WrongPattern;
        }

        var hash = PasswordHasher.Hash(newPassword);
        store.UpdatePassword(account, hash);
        _password = hash;
        IsAuthed = false;
        return SecondaryAuthOutcome.Ok;
    }

    /// <summary>
    /// Checks an answer. A wrong answer is stored, and the maximum of them bans the account: the stored count is reset and the caller bans and
    /// disconnects it, as the reference does.
    /// </summary>
    /// <param name="skipAuth">Whether a match checks the password without marking the connection as authenticated; the change of a password uses it.</param>
    public SecondaryAuthOutcome Check(string password, bool skipAuth = false)
    {
        RequireLoaded();
        if (!string.Equals(PasswordHasher.Hash(password), _password, StringComparison.Ordinal))
        {
            _wrongAttempts++;
            if (_wrongAttempts < config.MaxAttempts)
            {
                store.WriteWrongAttempts(account, _wrongAttempts);
                return SecondaryAuthOutcome.WrongPassword;
            }

            store.WriteWrongAttempts(account, 0);
            return SecondaryAuthOutcome.Banned;
        }

        if (!skipAuth)
        {
            IsAuthed = true;
        }

        store.WriteWrongAttempts(account, 0);
        return SecondaryAuthOutcome.Ok;
    }

    /// <summary>The reference's rule: six to eight digits that are not in the forbidden list.</summary>
    private bool Validate(string password)
    {
        if (password.Length is < 6 or > 8)
        {
            return false;
        }

        foreach (var character in password)
        {
            if (character is < '0' or > '9')
            {
                return false;
            }
        }

        return !config.IsForbiddenPassword(password);
    }

    private void RequireLoaded()
    {
        if (!IsLoaded)
        {
            throw new InvalidOperationException("The second password of the account has not been read yet.");
        }
    }
}
