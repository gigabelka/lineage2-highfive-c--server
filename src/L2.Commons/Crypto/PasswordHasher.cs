// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/controller/LoginController.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace L2.Commons.Crypto;

/// <summary>
/// The password format of the <c>accounts</c> table: the Base64 encoding of the SHA-1 digest of the UTF-8 password. The format
/// is fixed by the existing rows and by the Java server, so the weak digest is kept on purpose; it is not a choice for new code.
/// </summary>
public static class PasswordHasher
{
    [SuppressMessage("Security", "CA5350:Do not use weak cryptographic algorithms", Justification = "SHA-1 is the stored account format, fixed by the existing database rows and the reference server.")]
    public static string Hash(string password) => Convert.ToBase64String(SHA1.HashData(Encoding.UTF8.GetBytes(password)));

    /// <summary>Compares a password with a stored hash in constant time over the encoded hash.</summary>
    public static bool Verify(string password, string storedHash)
    {
        var expected = Encoding.UTF8.GetBytes(Hash(password));
        var stored = Encoding.UTF8.GetBytes(storedHash);
        return CryptographicOperations.FixedTimeEquals(expected, stored);
    }
}
