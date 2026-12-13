using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Windowing;

namespace KulasFFXIScytheAnimations.Windows;

public sealed class MainWindow : Window, IDisposable
{
    private readonly Plugin plugin;
    private int newWeaponId;

    private static readonly Vector4 Good = new(0.45f, 0.85f, 0.45f, 1f);
    private static readonly Vector4 Warn = new(0.95f, 0.75f, 0.30f, 1f);

    public MainWindow(Plugin plugin)
        : base("Kula's FFXI Scythe Animations##KulasScytheMain")
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(520, 360),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public void Dispose() { }

    public override void Draw()
    {
        var config = plugin.Configuration;
        var service = plugin.Scythes;

        DrawHeader(service.HeaderIconId);
        ImGui.Separator();

        // Penumbra status
        if (service.IsPenumbraAvailable())
            ImGui.TextColored(Good, "Penumbra: connected");
        else
            ImGui.TextColored(Warn, "Penumbra: not loaded. This plugin needs Penumbra.");

        // Main switch
        var enabled = config.Enabled;
        if (ImGui.Checkbox("Keep scythes open while sheathed", ref enabled))
        {
            config.Enabled = enabled;
            config.Save();
            if (enabled) plugin.RunApply();
            else plugin.RunRemove();
        }

        var patchDraw = config.PatchDrawAnimation;
        if (ImGui.Checkbox("Also patch the draw animation (no fold flicker on draw)", ref patchDraw))
        {
            config.PatchDrawAnimation = patchDraw;
            config.Save();
            if (config.Enabled) plugin.RunApply();
        }

        // Reapply rebuilds the patched files and hands them to Penumbra again.
        // It only makes sense while the feature is on, so it is greyed out otherwise.
        ImGui.BeginDisabled(!config.Enabled);
        if (ImGui.Button("Reapply"))
            plugin.RunApply();
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(config.Enabled
                ? "Rebuild the patched scythe files and send them to Penumbra again.\nUse this after a game patch or if a scythe starts folding again."
                : "Turn on the checkbox above first.");
        ImGui.SameLine();
        ImGui.TextColored(service.IsApplied ? Good : Warn, service.LastMessage);

        ImGui.TextWrapped("Weapon animations stay loaded in memory, so after turning this on or off, change zones or relog to see the change.");

        ImGui.Spacing();
        DrawExtraIds(config);

        ImGui.Spacing();
        DrawResults(service);
    }

    private static void DrawHeader(uint iconId)
    {
        if (iconId != 0)
        {
            // Loaded live from the player's own game data.
            var wrap = Plugin.TextureProvider.GetFromGameIcon(new GameIconLookup(iconId)).GetWrapOrEmpty();
            ImGui.Image(wrap.Handle, new Vector2(40, 40));
            ImGui.SameLine();
        }

        ImGui.TextUnformatted("Kula's FFXI Scythe Animations");
    }

    private void DrawExtraIds(Configuration config)
    {
        if (!ImGui.CollapsingHeader("Extra weapon IDs"))
            return;

        ImGui.TextWrapped("Auto-detection covers every Reaper weapon in the game data. Add a w#### number here only if a scythe still folds.");

        ImGui.SetNextItemWidth(120);
        ImGui.InputInt("##newWeaponId", ref newWeaponId);
        ImGui.SameLine();
        if (ImGui.Button("Add") && newWeaponId is > 0 and < 10000 && !config.ExtraWeaponIds.Contains((ushort)newWeaponId))
        {
            config.ExtraWeaponIds.Add((ushort)newWeaponId);
            config.Save();
            if (config.Enabled) plugin.RunApply();
        }

        for (var i = 0; i < config.ExtraWeaponIds.Count; i++)
        {
            var id = config.ExtraWeaponIds[i];
            ImGui.TextUnformatted($"w{id:D4}");
            ImGui.SameLine();
            if (ImGui.Button($"Remove##extra{i}"))
            {
                config.ExtraWeaponIds.RemoveAt(i);
                config.Save();
                if (config.Enabled) plugin.RunApply();
                break;
            }
        }
    }

    private static void DrawResults(ScytheService service)
    {
        if (!ImGui.CollapsingHeader("Detected scythes", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        if (service.Results.Count == 0)
        {
            ImGui.TextUnformatted("Nothing scanned yet. Press Reapply.");
            return;
        }

        if (!ImGui.BeginTable("##results", 3, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.Resizable))
            return;

        ImGui.TableSetupColumn("Weapon", ImGuiTableColumnFlags.WidthFixed, 70);
        ImGui.TableSetupColumn("Items", ImGuiTableColumnFlags.WidthFixed, 60);
        ImGui.TableSetupColumn("Status");
        ImGui.TableHeadersRow();

        foreach (var weapon in service.Results)
        {
            ImGui.TableNextRow();

            ImGui.TableNextColumn();
            ImGui.TextUnformatted($"w{weapon.WeaponId:D4}");

            ImGui.TableNextColumn();
            ImGui.TextUnformatted(weapon.ItemNames.Count.ToString());
            if (weapon.ItemNames.Count > 0 && ImGui.IsItemHovered())
                ImGui.SetTooltip(string.Join("\n", weapon.ItemNames));

            ImGui.TableNextColumn();
            ImGui.TextColored(weapon.Patched ? Good : Warn, weapon.Status);

            if (weapon.Entries.Count > 0 && ImGui.IsItemHovered())
            {
                var lines = string.Join("\n", weapon.Entries.ConvertAll(e => $"{e.Slot}: {e.Name}  (havok {e.HavokIndex})"));
                ImGui.SetTooltip("Original file:\n" + lines);
            }
        }

        ImGui.EndTable();
    }
}
