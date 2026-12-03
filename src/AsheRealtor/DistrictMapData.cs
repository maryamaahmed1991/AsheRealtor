using System.Numerics;
using AsheRealtor.Core;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace AsheRealtor;

internal static class DistrictMapData
{
    public static DistrictMapLayout? Read(SubrowExcelSheet<HousingMapMarkerInfo> markers, int territoryId, bool subdivision)
    {
        if (territoryId is not (339 or 340 or 341 or 641 or 979)) return null;
        var group = markers.GetRowOrDefault((uint)territoryId);
        if (group is null) return null;

        var pins = new List<DistrictMapPin>(31);
        uint? mapId = null;
        string? texturePath = null;
        foreach (var row in group.Value)
        {
            if (HousingMapProjection.GetPlotNumber(row.SubrowId, subdivision) is not { } plot) continue;
            if (!row.Map.IsValid || (mapId.HasValue && mapId != row.Map.RowId)) return null;
            var map = row.Map.Value;
            if (map.TerritoryType.RowId != (uint)territoryId) return null;
            if (texturePath is null)
            {
                mapId = map.RowId;
                var id = map.Id.ExtractText();
                if (id.Length == 0) return null;
                texturePath = $"ui/map/{id}/{id.Replace("/", "")}_m.tex";
            }

            var world = new Vector2(row.X, row.Z);
            var offset = new Vector2(map.OffsetX, map.OffsetY);
            if (HousingMapProjection.ToTextureUv(world, offset, map.SizeFactor) is not { } uv) return null;
            pins.Add(new DistrictMapPin(plot, uv));
        }
        return pins.Count == 31 && texturePath is not null ? new DistrictMapLayout(texturePath, pins.ToArray()) : null;
    }
}
