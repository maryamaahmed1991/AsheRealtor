using System.Globalization;
using System.Numerics;
using AsheRealtor.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using Lumina.Excel.Exceptions;
using Lumina.Excel.Sheets;

namespace AsheRealtor;

internal readonly record struct DistrictMapPin(int Plot, Vector2 Uv);
internal sealed record DistrictMapLayout(string TexturePath, DistrictMapPin[] Pins);
internal enum MapListingType { Rental, Lottery }

internal sealed class DistrictMap(Func<int, bool, DistrictMapLayout?> readLayout, Func<string, ImTextureID?> getTexture)
{
    private enum PinLayer : byte { Dot, Numbered, Listed, Selected, Hovered }

    public const int Apartment = HousingMapProjection.Apartment;
    private const float MaxZoom = 4;
    private const uint Teal = 0xFFD3DD76;
    private static readonly string[] Labels = Enumerable.Range(0, 61)
        .Select(index => index == Apartment ? "A" : index.ToString(CultureInfo.InvariantCulture)).ToArray();
    private readonly Dictionary<(int, bool), DistrictMapLayout?> layouts = [];
    private (int, bool)? showing;
    private float zoom = 1;
    private Vector2 pan;
    private bool dragged;

    public DistrictMap(IDataManager data, ITextureProvider textures)
        : this((territory, subdivision) => DistrictMapData.Read(data.GetSubrowExcelSheet<HousingMapMarkerInfo>(), territory, subdivision),
            path => textures.GetFromGame(path).GetWrapOrDefault()?.Handle) { }

    public int? Draw(int territoryId, bool subdivision, IReadOnlySet<int> activePlots, int? selectedPlot, MapListingType type)
    {
        var key = (territoryId, subdivision);
        if (showing != key)
        {
            showing = key;
            Reset();
        }
        if (!layouts.TryGetValue(key, out var layout))
        {
            try { layout = readLayout(territoryId, subdivision); }
            catch (Exception error) when (error is SheetNotFoundException or MismatchedColumnHashException or UnsupportedLanguageException)
            {
                layout = null;
            }
            layouts[key] = layout;
        }
        if (layout is null || layout.Pins.Length == 0)
        {
            ImGui.TextWrapped("District map data is unavailable. Select a property from the listings.");
            return null;
        }

        ImGui.PushID("district-map");
        try
        {
            DrawToolbar(type);
            var size = ImGui.GetContentRegionAvail();
            if (size.X < 10 || size.Y < 10) return null;
            var origin = ImGui.GetCursorScreenPos();
            var pressed = ImGui.InvisibleButton("##canvas", size, ImGuiButtonFlags.MouseButtonLeft);
            var hovered = ImGui.IsItemHovered();
            if (ImGui.IsItemActivated()) dragged = false;
            var font = ImGui.GetFontSize();
            var radius = font * 0.68f;
            var low = layout.Pins[0].Uv;
            var high = low;
            foreach (var pin in layout.Pins)
            {
                low = Vector2.Min(low, pin.Uv);
                high = Vector2.Max(high, pin.Uv);
            }
            var bounds = Vector2.Max(high - low, new Vector2(0.01f));
            var inset = MathF.Min(font * 2.2f, MathF.Min(size.X, size.Y) * 0.16f);
            var fit = MathF.Min((size.X - 2 * inset) / bounds.X, (size.Y - 2 * inset) / bounds.Y);
            var scale = fit * zoom;
            if (ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
            {
                pan -= ImGui.GetIO().MouseDelta / scale;
                dragged = true;
            }
            var middle = (low + high) * 0.5f;
            var center = Vector2.Clamp(middle + pan, low, high);
            pan = center - middle;
            var mapOrigin = origin + size / 2 - center * scale;
            var mouse = ImGui.GetMousePos();
            DistrictMapPin? nearest = null;
            var nearestDistance = radius * radius * 1.55f;
            if (hovered && !dragged)
            {
                foreach (var pin in layout.Pins)
                {
                    var distance = Vector2.DistanceSquared(mouse, mapOrigin + pin.Uv * scale);
                    if (distance > nearestDistance) continue;
                    nearest = pin;
                    nearestDistance = distance;
                }
            }

            var draw = ImGui.GetWindowDrawList();
            draw.PushClipRect(origin, origin + size, true);
            try
            {
                draw.AddRectFilled(origin, origin + size, ImGui.GetColorU32(RealtorStyle.Surface));
                if (getTexture(layout.TexturePath) is { } texture)
                    draw.AddImage(texture, mapOrigin, mapOrigin + new Vector2(scale));
                else
                    draw.AddText(origin + new Vector2(5), ImGui.GetColorU32(RealtorStyle.Secondary), "Map texture unavailable");
                DrawPins(draw, layout.Pins, mapOrigin, scale, radius, activePlots, selectedPlot, nearest?.Plot, type);
            }
            finally { draw.PopClipRect(); }

            if (nearest is { } hit)
            {
                var name = hit.Plot == Apartment ? "Apartment building" : $"Plot {hit.Plot}";
                var description = type == MapListingType.Lottery ? "FC housing lottery" : "Rental listing";
                ImGui.SetTooltip(activePlots.Contains(hit.Plot) ? $"{name} · {description}" : name);
            }
            if (hovered && nearest.HasValue) ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            if (ImGui.IsItemActive() && dragged) ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeAll);
            var clicked = pressed && !dragged ? nearest?.Plot : null;
            if (!ImGui.IsMouseDown(ImGuiMouseButton.Left)) dragged = false;
            return clicked;
        }
        finally { ImGui.PopID(); }
    }

    private void DrawToolbar(MapListingType type)
    {
        if (ImGui.SmallButton("-##out")) zoom = MathF.Max(1, zoom / 1.45f);
        ImGui.SameLine();
        if (ImGui.SmallButton("+##in")) zoom = MathF.Min(MaxZoom, zoom * 1.45f);
        ImGui.SameLine();
        if (ImGui.SmallButton("Fit")) Reset();
        if (ImGui.GetContentRegionAvail().X > ImGui.GetFontSize() * 16) ImGui.SameLine();
        var position = ImGui.GetCursorScreenPos();
        var font = ImGui.GetFontSize();
        var center = position + new Vector2(font * 0.5f, ImGui.GetTextLineHeight() * 0.52f);
        var draw = ImGui.GetWindowDrawList();
        var outline = ImGui.GetColorU32(RealtorStyle.Ink);
        if (type == MapListingType.Lottery)
        {
            DrawDiamond(draw, center, new Vector2(font * .48f), outline);
            DrawDiamond(draw, center, new Vector2(font * .38f), ImGui.GetColorU32(RealtorStyle.Primary));
        }
        else
        {
            draw.AddCircleFilled(center, font * 0.38f, outline);
            draw.AddCircleFilled(center, font * 0.28f, Teal);
        }
        ImGui.Dummy(new Vector2(font, ImGui.GetTextLineHeight()));
        ImGui.SameLine(0, 2);
        ImGui.TextUnformatted(type == MapListingType.Lottery ? "Lottery plot    A  Apartments" : "Rental    A  Apartments");
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Drag to pan. Use + and - to zoom.");
    }

    private static void DrawPins(ImDrawListPtr draw, DistrictMapPin[] pins, Vector2 origin, float scale, float radius,
        IReadOnlySet<int> listed, int? selected, int? hovered, MapListingType type)
    {
        // Reserve the full badges for listings, selection, and hover before laying out neighboring plot numbers.
        // All hit targets stay at their real coordinates, including plots displayed as dots at the current zoom.
        Span<PinLayer> layers = stackalloc PinLayer[pins.Length];
        Span<Vector2> reserved = stackalloc Vector2[pins.Length];
        var ink = ImGui.GetColorU32(RealtorStyle.Ink);
        var white = ImGui.GetColorU32(RealtorStyle.Panel);
        var count = 0;
        for (var i = 0; i < pins.Length; ++i)
        {
            var plot = pins[i].Plot;
            var layer = plot == hovered ? PinLayer.Hovered : plot == selected ? PinLayer.Selected :
                listed.Contains(plot) ? PinLayer.Listed : PinLayer.Dot;
            layers[i] = layer;
            if (layer != PinLayer.Dot) reserved[count++] = pins[i].Uv;
        }

        var clearance = (2 * radius + 2) / scale;
        var clearanceSquared = clearance * clearance;
        for (var i = 0; i < pins.Length; ++i)
        {
            if (layers[i] != PinLayer.Dot) continue;
            var pin = pins[i];
            var overlaps = false;
            foreach (var center in reserved[..count])
            {
                if (Vector2.DistanceSquared(pin.Uv, center) >= clearanceSquared) continue;
                overlaps = true;
                break;
            }
            if (overlaps)
            {
                var position = origin + pin.Uv * scale;
                draw.AddCircleFilled(position, radius * 0.31f + 1, white, 16);
                draw.AddCircleFilled(position, radius * 0.31f, ink, 16);
            }
            else
            {
                layers[i] = PinLayer.Numbered;
                reserved[count++] = pin.Uv;
            }
        }

        for (var layer = PinLayer.Numbered; layer <= PinLayer.Hovered; ++layer)
        {
            for (var i = 0; i < pins.Length; ++i)
            {
                if (layers[i] != layer) continue;
                DrawPin(draw, pins[i], origin, scale, radius, listed.Contains(pins[i].Plot), type, layer >= PinLayer.Selected, ink, white);
            }
        }
    }

    private static void DrawPin(ImDrawListPtr draw, DistrictMapPin pin, Vector2 origin, float scale, float radius,
        bool listed, MapListingType type, bool emphasized, uint ink, uint white)
    {
        var p = origin + pin.Uv * scale;
        var lottery = listed && type == MapListingType.Lottery;
        if (lottery)
        {
            var extent = new Vector2(1.55f, 1.3f) * radius;
            if (emphasized) DrawDiamond(draw, p, extent + new Vector2(4), ink);
            DrawDiamond(draw, p, extent + new Vector2(emphasized ? 2.5f : 1.3f), white);
            DrawDiamond(draw, p, extent, ImGui.GetColorU32(RealtorStyle.Primary));
        }
        else
        {
            var fill = listed ? Teal : ink;
            if (emphasized)
            {
                draw.AddCircleFilled(p, radius + 4, ink, 24);
                draw.AddCircleFilled(p, radius + 2.6f, white, 24);
            }
            draw.AddCircleFilled(p, radius + 1.2f, listed ? ink : white, 24);
            draw.AddCircleFilled(p, radius, fill, 24);
        }
        var label = Labels[pin.Plot];
        var textSize = ImGui.CalcTextSize(label);
        draw.AddText(Vector2.Round(p - textSize * 0.5f), listed && !lottery ? ink : white, label);
    }

    private static void DrawDiamond(ImDrawListPtr draw, Vector2 center, Vector2 extent, uint color)
    {
        var horizontal = new Vector2(extent.X, 0);
        var vertical = new Vector2(0, extent.Y);
        draw.AddQuadFilled(center - vertical, center + horizontal, center + vertical, center - horizontal, color);
    }

    private void Reset()
    {
        zoom = 1;
        pan = Vector2.Zero;
        dragged = false;
    }
}
