using AsheRealtor.Core;
using Xunit;

namespace AsheRealtor.Core.Tests;

public sealed class EstateEvidenceTests
{
    [Theory]
    [InlineData(339, "Mist")]
    [InlineData(340, "The Lavender Beds")]
    [InlineData(341, "The Goblet")]
    [InlineData(641, "Shirogane")]
    [InlineData(979, "Empyreum")]
    public void AddressesTranslateToTheInGameWardAndPlot(ushort territory, string district)
    {
        var address = EstateEvidence.ResolveAddress(53, "Exodus", 53, territory, 29, 59, 0);
        Assert.Equal(new EstateAddress(53, "Exodus", territory, district, 30, 60), address);
    }

    [Theory]
    [InlineData(0, 0, 339, 0, 0, 0)]
    [InlineData(53, 54, 339, 0, 0, 0)]
    [InlineData(53, 53, 777, 0, 0, 0)]
    [InlineData(53, 53, 339, 30, 0, 0)]
    [InlineData(53, 53, 339, 0, 60, 0)]
    [InlineData(53, 53, 339, 0, 128, 0)]
    [InlineData(53, 53, 339, 0, 129, 0)]
    [InlineData(53, 53, 339, 0, 0, 1)]
    [InlineData(53, 53, 339, 0, 0, 1023)]
    public void RejectsMismatchedWorldInvalidPlotsApartmentsAndRooms(ushort home, ushort world,
        ushort territory, byte ward, byte unit, short room)
    {
        Assert.Null(EstateEvidence.ResolveAddress(home, "Exodus", world, territory, ward, unit, room));
    }

    [Fact]
    public void AllowsFirstPlotAndRequiresAWorldName()
    {
        Assert.Equal("Exodus · Mist · Ward 1, Plot 1",
            EstateEvidence.ResolveAddress(53, "Exodus", 53, 339, 0, 0, 0)?.ToString());
        Assert.Null(EstateEvidence.ResolveAddress(53, "", 53, 339, 0, 0, 0));
    }

    [Fact]
    public void DistinguishesTheNamedMasterFromAnOrdinaryMember()
    {
        Assert.Equal(EstateAuthority.MasterObserved, Evaluate());
        Assert.Equal(EstateAuthority.OtherMaster, Evaluate(master: "Another Character"));
    }

    [Fact]
    public void IncompleteAndConflictingIdentityAlwaysLeaveAuthorityUnknown()
    {
        Assert.Equal(EstateAuthority.Unknown, Evaluate(activeId: 0, memberId: 0));
        Assert.Equal(EstateAuthority.Unknown, Evaluate(memberId: 56));
        Assert.Equal(EstateAuthority.Unknown, Evaluate(company: 0, rosterCompany: 0));
        Assert.Equal(EstateAuthority.Unknown, Evaluate(rosterCompany: 1));
        Assert.Equal(EstateAuthority.Unknown, Evaluate(profileWorld: 99));
        Assert.Equal(EstateAuthority.Unknown, Evaluate(memberWorld: 99));
        Assert.Equal(EstateAuthority.Unknown, Evaluate(memberName: "Another Character"));
        Assert.Equal(EstateAuthority.Unknown, Evaluate(master: ""));
        Assert.Equal(EstateAuthority.Unknown, Evaluate(activeName: "", memberName: ""));
    }

    private static EstateAuthority Evaluate(ulong activeId = 55, ulong memberId = 55, ulong company = 77,
        ulong rosterCompany = 77, ushort profileWorld = 53, ushort memberWorld = 53,
        string activeName = "Example Character", string memberName = "Example Character", string master = "Example Character") =>
        EstateEvidence.CompareMaster(activeId, 53, activeName, company, profileWorld, master, rosterCompany,
            memberId, memberWorld, memberName);
}
