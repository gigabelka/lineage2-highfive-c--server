using FluentAssertions;
using L2.Commons.Crypto;
using L2.GameServer.Security;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Security;

/// <summary>
/// The second password: the dialog it asks for, the first save, the check with its count of wrong answers, the ban at the maximum, and the change. The
/// reference's rules (six to eight digits, a forbidden list) are checked against the shipped file.
/// </summary>
public sealed class SecondaryAuthTests
{
    private static readonly SecondaryAuthConfig Config = new(
        Enabled: true,
        MaxAttempts: 3,
        BanTime: TimeSpan.FromMinutes(5),
        RecoveryLink: "https://example.invalid/recover",
        ForbiddenPasswords: new HashSet<string>(StringComparer.Ordinal) { "123456" });

    [Fact]
    public void An_account_with_no_password_asks_for_a_new_one()
    {
        var auth = Auth(new FakeStore(), out _);

        auth.Window.Should().Be(SecondaryAuthWindow.New);
        auth.PasswordExists.Should().BeFalse();
    }

    [Fact]
    public void A_first_password_is_saved_as_the_sha1_base64_hash()
    {
        var auth = Auth(new FakeStore(), out var store);

        auth.Save("654321").Should().Be(SecondaryAuthOutcome.Ok);

        auth.PasswordExists.Should().BeTrue();
        store.Password.Should().Be(PasswordHasher.Hash("654321"));
        store.Password.Should().HaveLength(28);
    }

    [Theory]
    [InlineData("123456")] // forbidden
    [InlineData("12345")] // too short
    [InlineData("123456789")] // too long
    [InlineData("12345a")] // not numeric
    public void A_password_that_breaks_the_pattern_is_refused_and_not_written(string password)
    {
        var auth = Auth(new FakeStore(), out var store);

        auth.Save(password).Should().Be(SecondaryAuthOutcome.WrongPattern);

        auth.PasswordExists.Should().BeFalse();
        store.Password.Should().BeNull();
    }

    [Fact]
    public void A_saved_password_asks_for_the_password_and_a_right_answer_authenticates()
    {
        var store = new FakeStore();
        var auth = Auth(store, out _);
        auth.Save("654321");

        auth.Window.Should().Be(SecondaryAuthWindow.Prompt);
        auth.Check("654321").Should().Be(SecondaryAuthOutcome.Ok);

        auth.IsAuthed.Should().BeTrue();
        auth.Window.Should().Be(SecondaryAuthWindow.Ok);
        store.WrongAttempts.Should().Be(0);
    }

    [Fact]
    public void Wrong_answers_are_counted_and_the_maximum_bans_and_resets_the_stored_count()
    {
        var store = new FakeStore();
        var auth = Auth(store, out _);
        auth.Save("654321");

        auth.Check("111111").Should().Be(SecondaryAuthOutcome.WrongPassword);
        auth.WrongAttempts.Should().Be(1);
        auth.Check("222222").Should().Be(SecondaryAuthOutcome.WrongPassword);
        auth.WrongAttempts.Should().Be(2);
        auth.Check("333333").Should().Be(SecondaryAuthOutcome.Banned);

        auth.IsAuthed.Should().BeFalse();
        store.WrongAttempts.Should().Be(0, "the reference resets the stored count after the ban");
        auth.WrongAttempts.Should().Be(3);
    }

    [Fact]
    public void A_change_checks_the_old_password_and_clears_the_authentication()
    {
        var store = new FakeStore();
        var auth = Auth(store, out _);
        auth.Save("654321");
        auth.Check("654321").Should().Be(SecondaryAuthOutcome.Ok);
        auth.IsAuthed.Should().BeTrue();

        auth.Change("654321", "777777").Should().Be(SecondaryAuthOutcome.Ok);

        auth.IsAuthed.Should().BeFalse();
        auth.Check("777777").Should().Be(SecondaryAuthOutcome.Ok);
        store.Password.Should().Be(PasswordHasher.Hash("777777"));
    }

    [Fact]
    public void A_change_with_a_wrong_old_password_counts_as_a_wrong_answer()
    {
        var auth = Auth(new FakeStore(), out _);
        auth.Save("654321");

        auth.Change("111111", "777777").Should().Be(SecondaryAuthOutcome.WrongPassword);

        auth.WrongAttempts.Should().Be(1);
        auth.Check("654321").Should().Be(SecondaryAuthOutcome.Ok);
    }

    [Fact]
    public void A_second_first_password_and_a_change_without_one_are_refused()
    {
        var auth = Auth(new FakeStore(), out _);

        auth.Change("654321", "777777").Should().Be(SecondaryAuthOutcome.Refused);
        auth.Save("654321").Should().Be(SecondaryAuthOutcome.Ok);
        auth.Save("777777").Should().Be(SecondaryAuthOutcome.Refused);
    }

    [Fact]
    public void The_stored_rows_are_read_and_a_use_before_the_read_is_an_error()
    {
        var store = new FakeStore();
        var unread = new SecondaryPasswordAuth(Config, store, "account");
        Assert.Throws<InvalidOperationException>(() => unread.Save("654321"));

        store.Password = PasswordHasher.Hash("654321");
        store.WrongAttempts = 2;
        var auth = new SecondaryPasswordAuth(Config, store, "account");
        auth.Load();

        auth.IsLoaded.Should().BeTrue();
        auth.WrongAttempts.Should().Be(2);
        auth.Check("654321").Should().Be(SecondaryAuthOutcome.Ok);
    }

    [Fact]
    public void The_shipped_file_is_disabled_with_the_reference_values()
    {
        var config = SecondaryAuthConfig.Load(RepositoryPaths.ConfigDirectory);

        config.Enabled.Should().BeFalse();
        config.MaxAttempts.Should().Be(5);
        config.BanTime.Should().Be(TimeSpan.FromMinutes(480));
        config.ForbiddenPasswords.Should().Contain("123456").And.Contain("000000");
        config.RecoveryLink.Should().NotBeEmpty();
    }

    [Fact]
    public void A_custom_file_is_read_and_validated_against_its_schema()
    {
        var root = Path.Combine(Path.GetTempPath(), "l2-secauth-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "config"));
            Directory.CreateDirectory(Path.Combine(root, "data", "xsd"));
            File.Copy(Path.Combine(RepositoryPaths.DatapackRoot, "data", "xsd", "SecondaryAuth.xsd"), Path.Combine(root, "data", "xsd", "SecondaryAuth.xsd"));
            File.WriteAllText(
                Path.Combine(root, "config", "SecondaryAuth.xml"),
                """
                <?xml version="1.0" encoding="UTF-8"?>
                <list xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:noNamespaceSchemaLocation="../data/xsd/SecondaryAuth.xsd">
                  <enabled>true</enabled>
                  <maxAttempts>2</maxAttempts>
                  <banTime>10</banTime>
                  <recoveryLink>https://example.invalid</recoveryLink>
                  <forbiddenPasswords><password>111111</password></forbiddenPasswords>
                </list>
                """);

            var config = SecondaryAuthConfig.Load(Path.Combine(root, "config"));

            config.Enabled.Should().BeTrue();
            config.MaxAttempts.Should().Be(2);
            config.BanTime.Should().Be(TimeSpan.FromMinutes(10));
            config.IsForbiddenPassword("111111").Should().BeTrue();
            config.IsForbiddenPassword("222222").Should().BeFalse();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static SecondaryPasswordAuth Auth(FakeStore store, out FakeStore used)
    {
        used = store;
        var auth = new SecondaryPasswordAuth(Config, store, "account");
        auth.Load();
        return auth;
    }

    private sealed class FakeStore : ISecondaryAuthStore
    {
        public string? Password { get; set; }

        public int WrongAttempts { get; set; }

        public StoredSecondaryAuth Read(string account) => new(Password, WrongAttempts);

        public void WritePassword(string account, string hash) => Password = hash;

        public void UpdatePassword(string account, string hash) => Password = hash;

        public void WriteWrongAttempts(string account, int attempts) => WrongAttempts = attempts;
    }
}
