using RngHelpdesk.Contracts.Security;

namespace RngHelpdesk.Operations.Tests.Security;

public class AppRoleTests
{
    [Fact]
    public void Authority_OrdersMemberThroughSiteAdministrator()
    {
        AppRole[] ascending =
            [AppRole.Member, AppRole.Administrator, AppRole.Onyx, AppRole.Zenyte, AppRole.DeputyOwner, AppRole.Owner, AppRole.SiteAdministrator];

        Assert.Equal(ascending, ascending.OrderBy(r => r.Authority()).ToArray());
    }

    [Fact]
    public void VisibleTo_HidesSiteAdministratorFromEveryoneElse()
    {
        Assert.Equal(AppRole.Administrator, AppRole.SiteAdministrator.VisibleTo(AppRole.Owner));
        Assert.Equal(AppRole.Administrator, AppRole.SiteAdministrator.VisibleTo(AppRole.Member));
        Assert.Equal(AppRole.SiteAdministrator, AppRole.SiteAdministrator.VisibleTo(AppRole.SiteAdministrator));
        Assert.Equal(AppRole.Onyx, AppRole.Onyx.VisibleTo(AppRole.Owner));
    }

    [Fact]
    public void StoredValuesNeverChange()
    {
        Assert.Equal(2, (int)AppRole.DeputyOwner);
        Assert.Equal(3, (int)AppRole.Owner);
    }
}
