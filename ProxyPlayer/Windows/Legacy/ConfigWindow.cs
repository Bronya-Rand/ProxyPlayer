using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using ProxyPlayer.Models;

namespace ProxyPlayer.Windows.Legacy;

public class ConfigWindow : Window, IDisposable
{
    private readonly Configuration configuration;

    public ConfigWindow(Plugin plugin) : base("ProxyPlayer Configuration###ProxyPlayerConfig")
    {
        Flags = ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar |
                ImGuiWindowFlags.NoScrollWithMouse;

        Size = new Vector2(300, 120);
        SizeCondition = ImGuiCond.Always;

        configuration = plugin.Configuration;
    }

    public void Dispose()
    {
        GC.SuppressFinalize(this);
    }

    public override void Draw()
    {
        // Display Layout
        var displayLayout = configuration.PlayerDisplayLayout;
        var displayLayoutPlaceholder = displayLayout.ToFriendlyString();
        ImGui.Text("Player Layout:");
        using var displayCombo = ImRaii.Combo("###ProxyPlayerDisplayLayout", displayLayoutPlaceholder);
        if (displayCombo)
        {
            foreach (var layout in Enum.GetValues<DisplayLayout>())
                if (ImGui.Selectable(layout.ToFriendlyString(), layout == displayLayout))
                {
                    configuration.PlayerDisplayLayout = layout;
                    configuration.Save();
                }
        }

        // KTK Toggle
        var useNative = configuration.UseNative;
        if (ImGui.Checkbox("Use Native UI over ImGui###ProxyPlayerNativeCheckbox", ref useNative))
        {
            configuration.UseNative = useNative;
            configuration.Save();
        }

        var closeOnEscape = configuration.CloseOnEscape;
        if (ImGui.Checkbox("Close player with Escape###ProxyPlayerCloseOnEscape", ref closeOnEscape))
        {
            configuration.CloseOnEscape = closeOnEscape;
            configuration.Save();
        }
    }
}
