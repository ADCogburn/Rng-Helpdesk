using RngHelpdesk.Contracts.Guides;

namespace RngHelpdesk.Operations.Tests.Guides;

public class GuideLinksTests
{
    [Fact]
    public void Extract_FindsPlainAndAliasedLinksIgnoringCaseAndDuplicates()
    {
        var found = GuideLinks.Extract("A [[Door Altar]] and [[door altar|the altar]] and [[ Kril ]].");

        Assert.Equal(["door altar", "kril"], found);
    }

    [Fact]
    public void Extract_IgnoresCodeAndMalformedLinks()
    {
        Assert.Empty(GuideLinks.Extract("`[[a]]` and\n```\n[[b]]\n```\n[[]] [[ ]] [[c] [d]]"));
    }
}
