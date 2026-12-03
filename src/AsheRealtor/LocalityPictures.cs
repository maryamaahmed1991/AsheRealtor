namespace AsheRealtor;

internal static class LocalityPictures
{
    public static string? TexturePath(int territoryId) => Core.DemoPropertyDetails.DistrictPhoto(territoryId)?.TexturePath;
}
