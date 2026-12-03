namespace AsheRealtor;

internal static class LocalityPictures
{
    // The five district Phasmascapes (items 41824–41828) each use a 512×256 neighborhood panorama.
    public static string? TexturePath(int territoryId) => territoryId switch
    {
        339 => "bgcommon/hou/indoor/general/1375/texture/fun_b0_m1375_0d_d.tex",
        340 => "bgcommon/hou/indoor/general/1374/texture/fun_b0_m1374_0d_d.tex",
        341 => "bgcommon/hou/indoor/general/1373/texture/fun_b0_m1373_0d_d.tex",
        641 => "bgcommon/hou/indoor/general/1376/texture/fun_b0_m1376_0d_d.tex",
        979 => "bgcommon/hou/indoor/general/1377/texture/fun_b0_m1377_0d_d.tex",
        _ => null,
    };
}
