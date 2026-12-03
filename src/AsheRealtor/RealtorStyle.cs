using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace AsheRealtor;

internal readonly struct RealtorStyle : IDisposable
{
    internal static readonly Vector4 Accent = new(1.00f, .74f, .48f, 1);
    internal static readonly Vector4 Selected = new(.42f, .24f, .15f, 1);
    internal static readonly Vector4 Surface = new(.12f, .15f, .18f, 1);
    internal static readonly Vector4 Hover = new(.18f, .23f, .27f, 1);
    internal static readonly Vector4 Ink = new(.92f, .94f, .96f, 1);
    internal static readonly Vector4 Secondary = new(.73f, .78f, .83f, 1);

    internal static RealtorStyle Push()
    {
        var scale = ImGuiHelpers.GlobalScale;
        ImGui.PushStyleColor(ImGuiCol.Text, Ink);
        ImGui.PushStyleColor(ImGuiCol.TextDisabled, Secondary);
        ImGui.PushStyleColor(ImGuiCol.ChildBg, new Vector4(.075f, .09f, .105f, 1));
        ImGui.PushStyleColor(ImGuiCol.Border, new Vector4(.25f, .28f, .30f, 1));
        ImGui.PushStyleColor(ImGuiCol.FrameBg, Surface);
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, Hover);
        ImGui.PushStyleColor(ImGuiCol.Button, Surface);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Hover);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Selected);
        ImGui.PushStyleColor(ImGuiCol.Tab, Surface);
        ImGui.PushStyleColor(ImGuiCol.TabActive, Selected);
        ImGui.PushStyleColor(ImGuiCol.TabHovered, Hover);
        ImGui.PushStyleColor(ImGuiCol.Header, Selected);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, Hover);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 4 * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 6 * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(9, 5) * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(7, 6) * scale);
        return new RealtorStyle();
    }

    public void Dispose()
    {
        ImGui.PopStyleVar(4);
        ImGui.PopStyleColor(14);
    }
}
