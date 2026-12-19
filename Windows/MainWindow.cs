using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace KulasFFXIScytheAnimations.Windows;

/// <summary>
/// The one window of the plugin. It uses the same look as Kula's Re-Chords: themes that follow
/// the game, three sizes, and large buttons that work with a tap or a click.
/// </summary>
public sealed class MainWindow : Window, IDisposable
{
    private const string Title = "Kula's FFXI Scythe Animations";

    private enum Tab { Scythe, Weapons, Settings }

    private readonly Plugin plugin;
    private Tab tab = Tab.Scythe;
    private int newWeaponId;

    private Palette pal = Theme.Get("Dark");
    private (int Colors, int Vars) pushed;

    private Configuration C => plugin.Configuration;
    private ScytheService Service => plugin.Scythes;

    public MainWindow(Plugin plugin)
        : base($"{Title}###KulasScytheMain")
    {
        this.plugin = plugin;
        Size = new Vector2(760, 520);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(520, 360), MaximumSize = new Vector2(4000, 4000) };
    }

    public void Dispose() { }

    public override void PreDraw()
    {
        pal = Theme.Get(C.Theme);
        pushed = Theme.Push(pal, C.Size);
    }

    public override void PostDraw() => Theme.Pop(pushed);

    // ---------- sizes and small helpers ----------

    private static float U => ImGui.GetFontSize();
    private static float BH => U * 2.3f;
    private static float Gap => ImGui.GetStyle().ItemSpacing.X;

    private bool Btn(string label, Vector2 size, FontAwesomeIcon icon = FontAwesomeIcon.None)
    {
        if (icon == FontAwesomeIcon.None) return ImGui.Button(label, size);

        // Button with an icon: draw an empty button, then the icon and the words on top of it.
        var pos = ImGui.GetCursorScreenPos();
        var clicked = ImGui.Button("##" + label, size);
        var color = ImGui.GetColorU32(ImGuiCol.Text);
        var draw = ImGui.GetWindowDrawList();
        var gap = U * 0.45f;
        var glyph = icon.ToIconString();

        ImGui.PushFont(UiBuilder.IconFont);
        var iconSize = ImGui.CalcTextSize(glyph);
        ImGui.PopFont();

        var text = label.Split("##")[0];
        if (text.Length > 0) text = Fit(text, size.X - iconSize.X - gap - (U * 0.6f));
        var textSize = text.Length > 0 ? ImGui.CalcTextSize(text) : Vector2.Zero;
        var total = iconSize.X + (text.Length > 0 ? gap + textSize.X : 0);
        var x = pos.X + ((size.X - total) / 2);

        ImGui.PushFont(UiBuilder.IconFont);
        draw.AddText(new Vector2(x, pos.Y + ((size.Y - iconSize.Y) / 2)), color, glyph);
        ImGui.PopFont();
        if (text.Length > 0) draw.AddText(new Vector2(x + iconSize.X + gap, pos.Y + ((size.Y - textSize.Y) / 2)), color, text);
        return clicked;
    }

    private bool Btn(string label, FontAwesomeIcon icon = FontAwesomeIcon.None)
        => Btn(label, new Vector2(AutoWidth(label, icon != FontAwesomeIcon.None), BH), icon);

    private static float AutoWidth(string label, bool hasIcon)
        => ImGui.CalcTextSize(label.Split("##")[0]).X + (U * (hasIcon ? 3.1f : 1.6f));

    private bool Chip(string label, bool on, float width, float height, FontAwesomeIcon icon = FontAwesomeIcon.None)
    {
        if (on)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, pal.Accent);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, pal.Accent);
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, pal.Accent);
            ImGui.PushStyleColor(ImGuiCol.Text, pal.OnAccent);
        }

        var clicked = Btn(label, new Vector2(width, height), icon);
        if (on) ImGui.PopStyleColor(4);
        return clicked;
    }

    /// <summary>A row of choice buttons that wraps onto more lines when it runs out of width.</summary>
    private void ChipRow(string id, IReadOnlyList<string> labels, int selected, Action<int> onPick)
    {
        var right = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X;
        for (var i = 0; i < labels.Count; i++)
        {
            var w = ImGui.CalcTextSize(labels[i]).X + (U * 1.6f);
            if (i > 0 && ImGui.GetItemRectMax().X + Gap + w <= right) ImGui.SameLine();
            if (Chip($"{labels[i]}##{id}{i}", i == selected, w, BH)) onPick(i);
        }
    }

    private static string Fit(string text, float maxWidth)
    {
        if (maxWidth <= 0 || ImGui.CalcTextSize(text).X <= maxWidth) return text;
        var lo = 0;
        var hi = text.Length;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (ImGui.CalcTextSize(text[..mid] + "...").X <= maxWidth) lo = mid;
            else hi = mid - 1;
        }

        return text[..lo] + "...";
    }

    private void Heading(string text) => ImGui.TextColored(pal.AccentText, text);

    // ---------- main draw ----------

    public override void Draw()
    {
        ImGui.SetWindowFontScale(Theme.FontScale(C.Size));

        var footer = ImGui.GetFrameHeight() + (ImGui.GetStyle().ItemSpacing.Y * 2) + 2;
        ImGui.BeginChild("body", new Vector2(0, -footer), false, ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoScrollbar);
        DrawTabs();
        ImGui.EndChild();
        DrawFooter();
    }

    private void DrawTabs()
    {
        var names = new[] { "Scythe", "Weapons", "Settings" };
        var icons = new[] { FontAwesomeIcon.Magic, FontAwesomeIcon.ListUl, FontAwesomeIcon.Cog };
        var w = (ImGui.GetContentRegionAvail().X - (Gap * (names.Length - 1))) / names.Length;
        for (var i = 0; i < names.Length; i++)
        {
            if (i > 0) ImGui.SameLine();
            if (Chip(names[i] + "##tab", (int)tab == i, w, BH, icons[i])) tab = (Tab)i;
        }

        ImGui.Separator();
        ImGui.BeginChild("tab", new Vector2(0, 0), false, ImGuiWindowFlags.NoMove);
        switch (tab)
        {
            case Tab.Scythe: DrawScythe(); break;
            case Tab.Weapons: DrawWeapons(); break;
            case Tab.Settings: DrawSettings(); break;
        }

        ImGui.EndChild();
    }

    private void DrawFooter()
    {
        ImGui.Separator();
        ImGui.AlignTextToFramePadding();
        var problem = C.Enabled && !Service.IsApplied;
        if (problem) ImGui.PushStyleColor(ImGuiCol.Text, pal.Danger);
        ImGui.TextUnformatted(Fit(Service.LastMessage, ImGui.GetContentRegionAvail().X));
        if (problem) ImGui.PopStyleColor();
    }

    // ---------- Scythe ----------

    private void DrawScythe()
    {
        if (!Service.IsPenumbraAvailable())
        {
            ImGui.PushStyleColor(ImGuiCol.Text, pal.Danger);
            ImGui.TextWrapped("Penumbra is not loaded. This plugin needs Penumbra to change the scythe.");
            ImGui.PopStyleColor();
        }

        Heading("Scythe while sheathed");
        ChipRow("mode", new[] { "Open, like FFXI", "Folded, like the game" }, C.Enabled ? 0 : 1, i =>
        {
            var enable = i == 0;
            if (enable == C.Enabled) return;
            C.Enabled = enable;
            C.Save();
            if (enable) plugin.RunApply();
            else plugin.RunRemove();
        });
        ImGui.TextDisabled("Your character is redrawn when you switch. If the scythe does not change, change zones.");

        Heading("Drawing the scythe");
        var patchDraw = C.PatchDrawAnimation;
        if (ImGui.Checkbox("Keep the blade open while drawing too", ref patchDraw))
        {
            C.PatchDrawAnimation = patchDraw;
            C.Save();
            if (C.Enabled) plugin.RunApply();
        }

        ImGui.TextDisabled("Off: the blade snaps shut for a moment and unfolds again when you draw.");

        Heading("After a game patch");
        ImGui.BeginDisabled(!C.Enabled);
        if (Btn("Reapply", FontAwesomeIcon.Sync)) plugin.RunApply();
        ImGui.EndDisabled();
        ImGui.TextDisabled(C.Enabled
            ? "Rebuilds the patched scythe files and sends them to Penumbra again. Use it if a scythe starts folding again."
            : "Choose \"Open, like FFXI\" above first.");
    }

    // ---------- Weapons ----------

    private void DrawWeapons()
    {
        Heading("Detected scythes");
        if (Service.Results.Count == 0)
        {
            ImGui.TextDisabled("Nothing scanned yet. Choose \"Open, like FFXI\" on the Scythe tab.");
            return;
        }

        ImGui.TextDisabled("Every Reaper weapon model in the game data. Hover a row for its items and animation entries.");

        var idWidth = U * 4.5f;
        var itemsWidth = U * 5.5f;
        foreach (var weapon in Service.Results)
        {
            var start = ImGui.GetCursorPosX();
            ImGui.BeginGroup();
            ImGui.TextUnformatted($"w{weapon.WeaponId:D4}");
            ImGui.SameLine(start + idWidth);
            ImGui.TextDisabled(weapon.ItemNames.Count == 1 ? "1 item" : $"{weapon.ItemNames.Count} items");
            ImGui.SameLine(start + idWidth + itemsWidth);
            if (!weapon.Patched) ImGui.PushStyleColor(ImGuiCol.Text, pal.Danger);
            ImGui.TextUnformatted(Fit(weapon.Status, ImGui.GetContentRegionAvail().X));
            if (!weapon.Patched) ImGui.PopStyleColor();
            ImGui.EndGroup();

            if (!ImGui.IsItemHovered()) continue;
            var lines = new List<string>();
            if (weapon.ItemNames.Count > 0) lines.Add(string.Join("\n", weapon.ItemNames));
            if (weapon.Entries.Count > 0)
                lines.Add("Original file:\n" + string.Join("\n", weapon.Entries.ConvertAll(e => $"{e.Slot}: {e.Name}  (havok {e.HavokIndex})")));
            if (lines.Count > 0) ImGui.SetTooltip(string.Join("\n\n", lines));
        }
    }

    // ---------- Settings ----------

    private void DrawSettings()
    {
        Heading("Theme");
        var themes = new List<string> { "Match the game" };
        themes.AddRange(Theme.Names);
        var themeIndex = C.Theme == "Match" ? 0 : Array.IndexOf(Theme.Names, C.Theme) + 1;
        ChipRow("theme", themes, themeIndex, i =>
        {
            C.Theme = i == 0 ? "Match" : Theme.Names[i - 1];
            C.Save();
        });
        if (C.Theme == "Match")
        {
            var n = Theme.GameThemeNumber();
            ImGui.TextDisabled(n.HasValue
                ? $"The game reports theme number {n.Value}, shown here as {Theme.Resolve("Match")}. If that is the wrong theme, pick one above."
                : "The game's theme setting could not be read, so Dark is used.");
        }

        Heading("Button and text size");
        ChipRow("size", new[] { "Compact", "Normal", "Large" }, C.Size, i =>
        {
            C.Size = i;
            C.Save();
        });
        ImGui.TextDisabled("Large suits a thumb on the Steam Deck. Compact suits a mouse.");

        Heading("Extra weapon IDs");
        ImGui.TextWrapped("Every Reaper scythe is found automatically. Add a w#### number here only if a scythe still folds. Penumbra's On-Screen tab shows the number.");
        ImGui.SetNextItemWidth(U * 9);
        ImGui.InputInt("##newWeaponId", ref newWeaponId);
        ImGui.SameLine();
        if (Btn("Add", FontAwesomeIcon.Plus) && newWeaponId is > 0 and < 10000 && !C.ExtraWeaponIds.Contains((ushort)newWeaponId))
        {
            C.ExtraWeaponIds.Add((ushort)newWeaponId);
            C.Save();
            if (C.Enabled) plugin.RunApply();
        }

        for (var i = 0; i < C.ExtraWeaponIds.Count; i++)
        {
            if (Btn($"Remove##extra{i}", FontAwesomeIcon.Trash))
            {
                C.ExtraWeaponIds.RemoveAt(i);
                C.Save();
                if (C.Enabled) plugin.RunApply();
                break;
            }

            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted($"w{C.ExtraWeaponIds[i]:D4}");
        }

        Heading("About");
        ImGui.TextWrapped("Kula's FFXI Scythe Animations is installed, updated and switched on or off in the Dalamud plugin installer. Type /kulascythe in chat to open this window, or /kulascythe on and /kulascythe off to switch without it.");
        ImGui.TextDisabled("Changes are applied through Penumbra as a temporary mod. No game files are altered.");
    }
}
