namespace AsheRealtor.Core;

public enum EstateAuthority
{
    Unknown,
    OtherMaster,
    MasterObserved,
}

public sealed record EstateAddress(ushort WorldId, string WorldName, ushort TerritoryTypeId, string District, int Ward, int Plot)
{
    public override string ToString() => $"{WorldName} · {District} · Ward {Ward}, Plot {Plot}";
}

public sealed record EstateSnapshot(
    ulong ContentId, ulong CompanyId, EstateAddress? FreeCompany, EstateAuthority Authority, string Status);

public static class EstateEvidence
{
    public static EstateAddress? ResolveAddress(ushort homeWorld, string worldName, ushort estateWorld,
        ushort territory, byte wardIndex, byte unit, short roomNumber)
    {
        if (homeWorld == 0 || homeWorld != estateWorld || string.IsNullOrWhiteSpace(worldName) ||
            wardIndex >= 30 || unit >= 60 || roomNumber != 0)
            return null;

        var district = DistrictName(territory);
        return district is null ? null : new EstateAddress(homeWorld, worldName, territory, district, wardIndex + 1, unit + 1);
    }

    internal static string? DistrictName(int territory) => territory switch
    {
        339 => "Mist",
        340 => "The Lavender Beds",
        341 => "The Goblet",
        641 => "Shirogane",
        979 => "Empyreum",
        _ => null,
    };

    public static EstateAuthority CompareMaster(ulong activeCharacterId, ushort homeWorld, string activeName,
        ulong companyId, ushort profileWorld, string masterName, ulong rosterCompanyId,
        ulong memberId, ushort memberWorld, string memberName)
    {
        if (activeCharacterId == 0 || memberId != activeCharacterId || homeWorld == 0 ||
            memberWorld != homeWorld || profileWorld != homeWorld || companyId == 0 || rosterCompanyId != companyId ||
            string.IsNullOrWhiteSpace(masterName) || string.IsNullOrWhiteSpace(activeName) ||
            !string.Equals(memberName, activeName, StringComparison.Ordinal))
            return EstateAuthority.Unknown;

        return string.Equals(masterName, activeName, StringComparison.Ordinal)
            ? EstateAuthority.MasterObserved
            : EstateAuthority.OtherMaster;
    }
}
