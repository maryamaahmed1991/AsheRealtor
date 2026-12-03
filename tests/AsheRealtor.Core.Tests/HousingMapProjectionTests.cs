using System.Numerics;
using AsheRealtor.Core;

namespace AsheRealtor.Core.Tests;

public sealed class HousingMapProjectionTests
{
    [Theory]
    [InlineData(false, 1, 60)]
    [InlineData(true, 31, 61)]
    public void EachDivisionMapsExactlyThirtyHousesAndItsApartment(bool subdivision, int firstPlot, int apartmentRow)
    {
        var results = Enumerable.Range(0, 62)
            .Select(row => HousingMapProjection.GetPlotNumber(row, subdivision))
            .ToArray();
        Assert.Equal(Enumerable.Range(firstPlot, 30).Append(0), results.OfType<int>());
        Assert.Equal(0, results[apartmentRow]);
        Assert.Null(results[apartmentRow == 60 ? 61 : 60]);
        Assert.Null(HousingMapProjection.GetPlotNumber(-1, subdivision));
        Assert.Null(HousingMapProjection.GetPlotNumber(62, subdivision));
    }

    [Theory]
    // Mist plot 1 and subdivision plot 31, followed by Empyreum subdivision plot 31 and its apartment.
    [InlineData(-72.2356f, -107.701f, 0, 0, 0.42945743f, 0.39482325f)]
    [InlineData(-596.299f, -776.236f, 704, 704, 0.60517675f, 0.429457f)]
    [InlineData(-881f, -614f, 702, 655, 0.3251953f, 0.54003906f)]
    [InlineData(-704.677f, -876.346f, 702, 655, 0.49738574f, 0.2838418f)]
    public void UsesTheOffsetsFromTheMarkersOwnMap(float x, float z, int offsetX, int offsetY, float u, float v)
    {
        var actual = HousingMapProjection.ToTextureUv(new Vector2(x, z), new Vector2(offsetX, offsetY), 200);
        Assert.True(actual.HasValue);
        Assert.InRange(Vector2.Distance(actual.Value, new Vector2(u, v)), 0, 0.000002f);
    }

    [Fact]
    public void MapScaleIsAPercentageAndProjectionRejectsInvalidPositions()
    {
        var offset = Vector2.Zero;
        Assert.Equal(new Vector2(1, 0), HousingMapProjection.ToTextureUv(new Vector2(1024, -1024), offset, 100));
        Assert.Null(HousingMapProjection.ToTextureUv(Vector2.Zero, offset, 0));
        Assert.Null(HousingMapProjection.ToTextureUv(new Vector2(1025, 0), offset, 100));
        Assert.Null(HousingMapProjection.ToTextureUv(new Vector2(float.NaN, 0), offset, 100));
    }
}
