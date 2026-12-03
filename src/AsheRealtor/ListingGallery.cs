using System.Numerics;
using AsheRealtor.Core;
using Dalamud.Bindings.ImGui;

namespace AsheRealtor;

internal sealed class ListingGallery(Func<string, ImTextureID?> getTexture)
{
    private const string Viewer = "Example housing photos###realtor-photo-viewer";
    private static uint BadgeBorder => ImGui.GetColorU32(Vector4.Lerp(RealtorStyle.Secondary, RealtorStyle.Border, .30f));
    private int active;

    public void Draw(PropertyListing listing)
    {
        var photos = DemoPropertyDetails.For(listing).Photos;
        if (photos.Count == 0) return;
        var width = ImGui.GetContentRegionAvail().X;
        if (width < 8) return;

        ImGui.PushID(listing.Id);
        try
        {
            var font = ImGui.GetFontSize();
            var gap = MathF.Max(3, font * 0.24f);
            var compact = width < font * 32;
            var height = compact ? width * 0.71f : Math.Clamp(width * 0.39f, font * 11, font * 22);
            var visible = Math.Min(photos.Count, compact || width < font * 42 ? 3 : 5);
            var origin = ImGui.GetCursorScreenPos();
            for (var i = 0; i < visible; i++)
            {
                var (offset, size) = Tile(i, visible, width, height, gap, compact);
                var corner = origin + offset;
                ImGui.SetCursorScreenPos(corner);
                ImGui.PushID(i);
                var pressed = ImGui.InvisibleButton("##gallery-photo", size, ImGuiButtonFlags.MouseButtonLeft);
                var hovered = ImGui.IsItemHovered();
                ImGui.PopID();
                DrawPhoto(photos[i], corner, size, crop: true);
                if (i == 0) Badge("Example photos", corner, size, bottomRight: false);
                var showAll = i == visible - 1;
                var onButton = showAll && Badge($"See all {photos.Count} photos", corner, size, bottomRight: true);
                if (hovered)
                {
                    ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                    ImGui.SetTooltip(onButton ? "Open photo viewer" : photos[i].Caption);
                }
                if (pressed)
                {
                    active = onButton ? 0 : i;
                    ImGui.OpenPopup(Viewer);
                }
            }
            ImGui.SetCursorScreenPos(origin);
            ImGui.Dummy(new Vector2(width, height));
            DrawViewer(photos);
        }
        finally { ImGui.PopID(); }
    }

    public void DrawFeatures(PropertyListing listing)
    {
        var features = DemoPropertyDetails.For(listing).Features;
        var width = ImGui.GetContentRegionAvail().X;
        var font = ImGui.GetFontSize();
        var gap = font * 0.4f;
        var used = 0f;
        foreach (var feature in features)
        {
            var text = ImGui.CalcTextSize(feature.Label);
            var pad = new Vector2(font * 0.68f, font * 0.30f);
            var size = text + 2 * pad;
            var iconSpace = feature.Kind == ListingFeatureKind.Other ? 0 : font * 1.35f;
            size.X += iconSpace;
            if (used > 0 && used + gap + size.X <= width)
            {
                ImGui.SameLine(0, gap);
                used += gap;
            }
            else used = 0;

            var corner = ImGui.GetCursorScreenPos();
            ImGui.Dummy(size);
            var draw = ImGui.GetWindowDrawList();
            draw.AddRectFilled(corner, corner + size, ImGui.GetColorU32(RealtorStyle.Selected), size.Y / 2);
            draw.AddRect(corner, corner + size, BadgeBorder, size.Y / 2);
            if (iconSpace > 0) DrawFeatureIcon(draw, corner + pad, font, feature.Kind);
            draw.AddText(corner + pad + new Vector2(iconSpace, 0), ImGui.GetColorU32(RealtorStyle.Ink), feature.Label);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(feature.Detail);
            used += size.X;
        }
    }

    private static void DrawFeatureIcon(ImDrawListPtr draw, Vector2 origin, float size, ListingFeatureKind kind)
    {
        var accent = ImGui.GetColorU32(RealtorStyle.Accent);
        var stroke = MathF.Max(1, size * 0.085f);
        Vector2 Point(float x, float y) => origin + new Vector2(x, y) * size;
        void Line(float x, float y, float endX, float endY) => draw.AddLine(Point(x, y), Point(endX, endY), accent, stroke);
        switch (kind)
        {
            case ListingFeatureKind.InteriorFurnishings:
                draw.AddRect(Point(.18f, .14f), Point(.79f, .57f), accent, size * .12f, ImDrawFlags.None, stroke);
                Line(.10f, .64f, .88f, .64f);
                Line(.20f, .64f, .17f, .89f);
                Line(.78f, .64f, .82f, .89f);
                break;
            case ListingFeatureKind.OutdoorFurnishings:
                Line(.50f, .86f, .50f, .52f);
                Line(.50f, .62f, .16f, .46f);
                Line(.16f, .46f, .10f, .24f);
                Line(.10f, .24f, .39f, .31f);
                Line(.39f, .31f, .50f, .52f);
                Line(.50f, .52f, .61f, .25f);
                Line(.61f, .25f, .91f, .15f);
                Line(.91f, .15f, .81f, .43f);
                Line(.81f, .43f, .50f, .58f);
                break;
            case ListingFeatureKind.Submersibles:
                draw.AddRect(Point(.15f, .43f), Point(.94f, .80f), accent, size * .2f, ImDrawFlags.None, stroke);
                Line(.47f, .42f, .47f, .22f);
                Line(.47f, .22f, .64f, .22f);
                Line(.07f, .47f, .07f, .76f);
                Line(.07f, .61f, .17f, .61f);
                draw.AddCircleFilled(Point(.66f, .61f), stroke * .78f, accent);
                break;
        }
    }

    private void DrawViewer(IReadOnlyList<ListingPhoto> photos)
    {
        if (!ImGui.IsPopupOpen(Viewer)) return;
        var viewport = ImGui.GetMainViewport();
        var font = ImGui.GetFontSize();
        var size = Vector2.Min(viewport.WorkSize - new Vector2(font), new Vector2(65, 39) * font);
        ImGui.SetNextWindowSize(size, ImGuiCond.Appearing);
        ImGui.SetNextWindowPos(viewport.WorkPos + viewport.WorkSize / 2, ImGuiCond.Appearing, new Vector2(0.5f));
        if (!ImGui.BeginPopupModal(Viewer, ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoResize)) return;
        try
        {
            active = Math.Clamp(active, 0, photos.Count - 1);
            var photo = photos[active];
            var avail = ImGui.GetContentRegionAvail();
            var imageSize = new Vector2(Math.Max(1, avail.X), Math.Max(1, avail.Y - 2 * ImGui.GetFrameHeightWithSpacing() - 2 * font));
            DrawPhoto(photo, ImGui.GetCursorScreenPos(), imageSize, crop: false);
            ImGui.Dummy(imageSize);
            ImGui.TextWrapped($"{active + 1} / {photos.Count}   {photo.Caption}");
            if (ImGui.Button("Previous") || ImGui.IsKeyPressed(ImGuiKey.LeftArrow, false))
                active = (active + photos.Count - 1) % photos.Count;
            ImGui.SameLine();
            if (ImGui.Button("Next") || ImGui.IsKeyPressed(ImGuiKey.RightArrow, false)) active = (active + 1) % photos.Count;
            ImGui.SameLine();
            if (ImGui.Button("Close") || ImGui.IsKeyPressed(ImGuiKey.Escape, false)) ImGui.CloseCurrentPopup();
        }
        finally { ImGui.EndPopup(); }
    }

    private void DrawPhoto(ListingPhoto photo, Vector2 corner, Vector2 size, bool crop)
    {
        var draw = ImGui.GetWindowDrawList();
        var rounding = ImGui.GetFontSize() * 0.32f;
        draw.AddRectFilled(corner, corner + size, ImGui.GetColorU32(RealtorStyle.Surface), rounding);
        if (getTexture(photo.TexturePath) is not { } texture)
        {
            draw.PushClipRect(corner, corner + size, true);
            draw.AddText(corner + new Vector2(8, size.Y * 0.5f), ImGui.GetColorU32(RealtorStyle.Secondary), "Photo unavailable");
            draw.PopClipRect();
            return;
        }
        var photoAspect = (float)photo.Width / photo.Height;
        var frameAspect = size.X / size.Y;
        var uvSize = Vector2.One;
        if (crop)
        {
            uvSize = new Vector2(MathF.Min(1, frameAspect / photoAspect), MathF.Min(1, photoAspect / frameAspect));
        }
        else
        {
            var fit = MathF.Min(size.X / photo.Width, size.Y / photo.Height);
            var fitted = new Vector2(photo.Width, photo.Height) * fit;
            corner += (size - fitted) / 2;
            size = fitted;
        }
        var uv0 = (Vector2.One - uvSize) / 2;
        draw.AddImageRounded(texture, corner, corner + size, uv0, uv0 + uvSize, 0xFFFFFFFF, rounding);
    }

    private static bool Badge(string text, Vector2 corner, Vector2 tile, bool bottomRight)
    {
        var font = ImGui.GetFontSize();
        var pad = new Vector2(font * 0.5f, font * 0.24f);
        var size = ImGui.CalcTextSize(text) + 2 * pad;
        var inset = new Vector2(font * 0.4f);
        var position = bottomRight ? corner + tile - size - inset : corner + inset;
        position = Vector2.Max(corner, position);
        var hovered = ImGui.IsMouseHoveringRect(position, position + size);
        var draw = ImGui.GetWindowDrawList();
        draw.PushClipRect(corner, corner + tile, true);
        var background = bottomRight && hovered ? RealtorStyle.Selected : RealtorStyle.Panel;
        draw.AddRectFilled(position, position + size, ImGui.GetColorU32(background), font * 0.3f);
        draw.AddRect(position, position + size, BadgeBorder, font * 0.3f);
        draw.AddText(position + pad, ImGui.GetColorU32(bottomRight ? RealtorStyle.Accent : RealtorStyle.Ink), text);
        draw.PopClipRect();
        return hovered;
    }

    private static (Vector2 Offset, Vector2 Size) Tile(int i, int count, float w, float h, float gap, bool compact)
    {
        if (count == 1) return (Vector2.Zero, new Vector2(w, h));
        if (compact)
        {
            var top = h * 0.66f;
            if (i == 0) return (Vector2.Zero, new Vector2(w, top));
            var cell = (w - gap * (count - 2)) / (count - 1);
            return (new Vector2((i - 1) * (cell + gap), top + gap), new Vector2(cell, h - top - gap));
        }
        var hero = w * 0.54f;
        if (i == 0) return (Vector2.Zero, new Vector2(hero, h));
        var left = hero + gap;
        var side = w - left;
        if (count == 2) return (new Vector2(left, 0), new Vector2(side, h));
        var rowHeight = (h - gap) / 2;
        var upper = (count - 1) / 2;
        var topRow = i <= upper;
        var columns = topRow ? upper : count - 1 - upper;
        var column = topRow ? i - 1 : i - 1 - upper;
        var cellWidth = (side - gap * (columns - 1)) / columns;
        return (new Vector2(left + column * (cellWidth + gap), topRow ? 0 : rowHeight + gap), new Vector2(cellWidth, rowHeight));
    }
}
