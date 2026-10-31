using FluentAssertions;
using L2.Commons.Crypto;
using Xunit;

namespace L2.Commons.Tests.Crypto;

/// <remarks>The expected digests are the reference's Base64(SHA-1(UTF-8)) output, computed by the Java runtime.</remarks>
public sealed class PasswordHasherTests
{
    [Theory]
    [InlineData("password", "W6ph5Mm5Pz8GgiULbPgzG37mj9g=")]
    [InlineData("admin", "0DPiKuNIrrVmD8IUCuw1hQxNqZc=")]
    public void Hash_matches_the_reference_format(string password, string expected)
    {
        PasswordHasher.Hash(password).Should().Be(expected);
    }

    [Fact]
    public void Hash_is_twenty_bytes_in_base64()
    {
        var hash = PasswordHasher.Hash("any password");

        hash.Should().HaveLength(28, "a 20-byte SHA-1 digest encodes to 28 characters with one padding character");
        Convert.FromBase64String(hash).Should().HaveCount(20);
    }

    [Fact]
    public void Verify_accepts_the_matching_password_only()
    {
        var stored = PasswordHasher.Hash("password");

        PasswordHasher.Verify("password", stored).Should().BeTrue();
        PasswordHasher.Verify("Password", stored).Should().BeFalse();
    }
}
