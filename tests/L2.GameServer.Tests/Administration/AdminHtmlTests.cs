using FluentAssertions;
using L2.GameServer.Administration;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Administration;

/// <summary>The pages of the administrative window: a real page is read, a missing page is told so, and a path cannot leave the directory.</summary>
public sealed class AdminHtmlTests
{
    [Fact]
    public void A_page_of_the_administrative_directory_is_read()
    {
        var html = Html();

        html.Read("main_menu.htm").Should().Contain("Main Admin Menu");
    }

    [Fact]
    public void A_path_that_leaves_the_administrative_directory_is_refused()
    {
        var html = Html();

        var act = () => html.Read("../AccessLevels.xml");

        act.Should().Throw<ArgumentException>().WithMessage("*outside*");
    }

    [Fact]
    public void A_missing_page_is_answered_with_the_reference_text()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();

        fixture.Html.Show(admin, "does-not-exist.htm");

        notifier.Pages.Should().ContainSingle().Which.Should().Contain("My text is missing");
    }

    private static AdminHtml Html() => new(Path.Combine(RepositoryPaths.DatapackRoot, "data", "html", "admin"));
}
