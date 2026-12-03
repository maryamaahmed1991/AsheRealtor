using System.Text;
using AsheRealtor.Core;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace AsheRealtor;

internal sealed class EstateReader(IFramework framework, IClientState client, IPlayerState player, ICondition conditions)
{
    public unsafe EstateSnapshot Read()
    {
        if (!framework.IsInFrameworkUpdateThread)
            return Unavailable("Check again after the game finishes updating.");
        if (!client.IsLoggedIn || !player.IsLoaded || player.ContentId == 0 || conditions[ConditionFlag.LoggingOut] ||
            conditions[ConditionFlag.BetweenAreas] || conditions[ConditionFlag.BetweenAreas51])
            return Unavailable("Wait until your character has finished loading.");

        var home = player.HomeWorld;
        var characterId = player.ContentId;
        if (home.RowId is 0 or > ushort.MaxValue || home.RowId != player.CurrentWorld.RowId || !home.IsValid)
            return Unavailable("Check your FC estate on your home world.", characterId);
        if (HousingManager.Instance() == null)
            return Unavailable("Housing data is unavailable. Try again after loading.", characterId);

        var house = HousingManager.GetOwnedHouseId(EstateType.FreeCompanyEstate);
        if (house.Id is 0 or ulong.MaxValue)
            return Unavailable("The client currently reports no FC estate.", characterId);
        var homeId = (ushort)home.RowId;
        var address = EstateEvidence.ResolveAddress(homeId, home.Value.Name.ExtractText(), house.WorldId,
            house.TerritoryTypeId, house.WardIndex, house.Unit.Value, house.RoomNumber);
        if (address is null)
            return Unavailable("The FC estate address could not be validated.", characterId);

        var agent = AgentFreeCompany.Instance();
        if (agent == null || !agent->IsAgentActive() || !agent->IsAddonReady() || !agent->IsAddonShown())
            return Unavailable("Open your Free Company window and select Members, then check again.", characterId, address);
        var externalProfile = AgentFreeCompanyProfile.Instance();
        if (externalProfile != null && externalProfile->IsAddonShown())
            return Unavailable("Close the inspected company profile and return to your own Members tab.", characterId, address);

        var company = agent->InfoProxyFreeCompany;
        var members = agent->InfoProxyFreeCompanyMember;
        // The game's FC roster holds up to 200 rows per page. CharDataSpan uses EntryCount directly.
        if (company == null || company->ActiveListItemNum != 1 || members == null || members->CharData == null ||
            members->EntryCount is 0 or > 200 ||
            company->Id == 0 || company->Id != members->FreeCompanyId || company->HomeWorldId != homeId)
            return Unavailable("Wait for your Free Company Members tab to populate, then check again.", characterId, address);

        foreach (ref readonly var member in members->CharDataSpan)
        {
            if (member.ContentId != characterId)
                continue;
            var authority = EstateEvidence.CompareMaster(characterId, homeId, player.CharacterName, company->Id,
                company->HomeWorldId, ReadName(company->Master), members->FreeCompanyId, member.ContentId,
                member.HomeWorld, ReadName(member.Name));
            var status = authority switch
            {
                EstateAuthority.MasterObserved => "Your FC profile names this character as master.",
                EstateAuthority.OtherMaster => "Your FC profile names another character as master.",
                _ => "The FC profile and your member entry could not establish master status.",
            };
            return new EstateSnapshot(characterId, company->Id, address, authority, status);
        }
        return Unavailable("Open the FC member-list page containing your character, then check again.", characterId, address);
    }

    private static EstateSnapshot Unavailable(string detail, ulong characterId = 0, EstateAddress? address = null) =>
        new(characterId, 0, address, EstateAuthority.Unknown, detail);

    // Read only the supplied fixed-size buffer, even when a native string is incomplete.
    private static string ReadName(ReadOnlySpan<byte> bytes)
    {
        var length = bytes.IndexOf((byte)0);
        return length <= 0 ? string.Empty : Encoding.UTF8.GetString(bytes[..length]);
    }
}
