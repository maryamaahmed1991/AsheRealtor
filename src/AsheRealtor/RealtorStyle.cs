using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace AsheRealtor;

internal readonly struct RealtorStyle : IDisposable
{
    internal static readonly Vector4 Ink = Rgb(0x152F46);
    internal static readonly Vector4 Secondary = Rgb(0x405D72);
    internal static readonly Vector4 Accent = Rgb(0x125C9D);
    internal static readonly Vector4 Primary = Rgb(0x1768AB);
    internal static readonly Vector4 OnPrimary = Vector4.One;
    internal static readonly Vector4 Panel = Vector4.One;
    internal static readonly Vector4 Surface = Rgb(0xF1F6FA);
    internal static readonly Vector4 Selected = Rgb(0xDCEFFD);
    internal static readonly Vector4 Hover = Rgb(0xDCEBF5);
    internal static readonly Vector4 Border = Rgb(0xC3D5E1);
    private static readonly Vector4 Sky = Rgb(0xC6E3F7);
    private static readonly Vector4 Pressed = Rgb(0xB7D8EF);
    private static readonly Vector4 PrimaryPressed = Rgb(0x104D82);
    private static readonly Vector4 Canvas = Rgb(0xF7FAFC);

    private static readonly (ImGuiCol Slot, Vector4 Color)[] Colors =
    [
        (ImGuiCol.Text, Ink),
        (ImGuiCol.TextDisabled, Secondary),
        (ImGuiCol.WindowBg, Canvas),
        (ImGuiCol.ChildBg, Panel),
        (ImGuiCol.PopupBg, Panel),
        (ImGuiCol.Border, Border),
        (ImGuiCol.BorderShadow, Vector4.Zero),
        (ImGuiCol.TitleBg, Surface),
        (ImGuiCol.TitleBgActive, Sky),
        (ImGuiCol.TitleBgCollapsed, Surface),
        (ImGuiCol.MenuBarBg, Surface),
        (ImGuiCol.FrameBg, Panel),
        (ImGuiCol.FrameBgHovered, Hover),
        (ImGuiCol.FrameBgActive, Selected),
        (ImGuiCol.Button, Surface),
        (ImGuiCol.ButtonHovered, Hover),
        (ImGuiCol.ButtonActive, Pressed),
        (ImGuiCol.Header, Selected),
        (ImGuiCol.HeaderHovered, Hover),
        (ImGuiCol.HeaderActive, Pressed),
        (ImGuiCol.Tab, Surface),
        (ImGuiCol.TabHovered, Hover),
        (ImGuiCol.TabActive, Sky),
        (ImGuiCol.TabUnfocused, Surface),
        (ImGuiCol.TabUnfocusedActive, Selected),
        (ImGuiCol.CheckMark, Accent),
        (ImGuiCol.SliderGrab, Primary),
        (ImGuiCol.SliderGrabActive, PrimaryPressed),
        (ImGuiCol.ScrollbarBg, Surface),
        (ImGuiCol.ScrollbarGrab, Rgb(0x8CA9BE)),
        (ImGuiCol.ScrollbarGrabHovered, Rgb(0x6689A1)),
        (ImGuiCol.ScrollbarGrabActive, Accent),
        (ImGuiCol.Separator, Border),
        (ImGuiCol.SeparatorHovered, Primary),
        (ImGuiCol.SeparatorActive, Accent),
        (ImGuiCol.ResizeGrip, Border),
        (ImGuiCol.ResizeGripHovered, Primary),
        (ImGuiCol.ResizeGripActive, Accent),
        (ImGuiCol.TableHeaderBg, Rgb(0xE3EFF7)),
        (ImGuiCol.TableRowBg, Panel),
        (ImGuiCol.TableRowBgAlt, Surface),
        (ImGuiCol.TableBorderLight, Border),
        (ImGuiCol.TableBorderStrong, Rgb(0x93ACBF)),
        (ImGuiCol.TextSelectedBg, Sky),
        (ImGuiCol.NavHighlight, Primary),
        (ImGuiCol.ModalWindowDimBg, new Vector4(.12f, .25f, .35f, .30f)),
    ];

    private static Vector4 Rgb(int hex) =>
        new(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1);

    internal static void PushColors()
    {
        foreach (var (slot, color) in Colors)
            ImGui.PushStyleColor(slot, color);
    }

    internal static void PopColors() => ImGui.PopStyleColor(Colors.Length);

    internal static RealtorStyle PushLayout()
    {
        var scale = ImGuiHelpers.GlobalScale;
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 5 * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 7 * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, 6 * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildBorderSize, scale);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(9, 5) * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(7, 6) * scale);
        return new RealtorStyle();
    }

    public void Dispose() => ImGui.PopStyleVar(7);

    internal static bool BeginTab(string label)
    {
        if (!ImGui.BeginTabItem(label)) return false;
        var scale = ImGuiHelpers.GlobalScale;
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var y = max.Y - scale;
        ImGui.GetWindowDrawList().AddLine(new Vector2(min.X + 2 * scale, y),
            new Vector2(max.X - 2 * scale, y), ImGui.GetColorU32(Accent), 2 * scale);
        return true;
    }

    internal static bool Choice(string label, bool selected)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, selected ? Selected : Panel);
        ImGui.PushStyleColor(ImGuiCol.Border, selected ? Accent : Border);
        ImGui.PushStyleColor(ImGuiCol.Text, selected ? Accent : Ink);
        try { return ImGui.Button(label); }
        finally { ImGui.PopStyleColor(3); }
    }

    internal static bool PrimaryButton(string label, Vector2 size = default)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, OnPrimary);
        ImGui.PushStyleColor(ImGuiCol.Button, Primary);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Accent);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, PrimaryPressed);
        ImGui.PushStyleColor(ImGuiCol.Border, Accent);
        try { return ImGui.Button(label, size); }
        finally { ImGui.PopStyleColor(5); }
    }
}
