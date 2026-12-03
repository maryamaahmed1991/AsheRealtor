using System.Numerics;

namespace AsheRealtor.Core;

public static class HousingMapProjection
{
    public const int Apartment = 0;

    // Lumina exposes zero-based HousingMapMarkerInfo subrows. Each division has 30 houses and one apartment building.
    public static int? GetPlotNumber(int subrow, bool subdivision)
    {
        if (subrow == (subdivision ? 61 : 60)) return Apartment;
        var firstHouse = subdivision ? 30 : 0;
        return subrow >= firstHouse && subrow < firstHouse + 30 ? subrow + 1 : null;
    }

    public static Vector2? ToTextureUv(Vector2 worldXZ, Vector2 mapOffset, ushort sizeFactor)
    {
        if (sizeFactor == 0) return null;
        // The map center is pixel 1024 in its 2048-unit texture. SizeFactor is a percentage.
        var uv = new Vector2(0.5f) + (worldXZ + mapOffset) * (sizeFactor / (100f * 2048));
        return uv.X is >= 0 and <= 1 && uv.Y is >= 0 and <= 1 ? uv : null;
    }
}
