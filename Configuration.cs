using System;
using System.Collections.Generic;
using Dalamud.Configuration;

namespace KulasFFXIScytheAnimations;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    /// <summary>Master switch. When off, the temporary Penumbra mod is removed.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Also remap the draw animation (cbbw_activ). Without this the blade may snap
    /// shut for a moment and unfold again when you draw.
    /// </summary>
    public bool PatchDrawAnimation { get; set; } = true;

    /// <summary>Extra w#### weapon IDs to patch, in case auto-detection misses a scythe.</summary>
    public List<ushort> ExtraWeaponIds { get; set; } = new();

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
