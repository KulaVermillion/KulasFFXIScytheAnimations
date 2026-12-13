using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using Penumbra.Api.Enums;
using Penumbra.Api.IpcSubscribers;

namespace KulasFFXIScytheAnimations;

/// <summary>
/// Finds Reaper weapon animation files, patches them, and hands the patched copies
/// to Penumbra as a temporary mod that applies to every collection.
/// </summary>
public sealed class ScytheService : IDisposable
{
    public const string TemporaryModTag = "KulasFFXIScytheAnimations";
    private const int TemporaryModPriority = 0;

    /// <summary>ClassJob row for Reaper.</summary>
    private const uint ReaperClassJobId = 39;

    /// <summary>Always included: the w#### the Death Scythe uses.</summary>
    private static readonly ushort[] KnownWeaponIds = { 2801 };

    private const string OpenIdle = "cbbw_id0";     // drawn idle, blade open
    private const string SheathedIdle = "cbnw_id0"; // sheathed idle, blade folded
    private const string Sheathe = "cbbw_deact";    // fold on sheathe
    private const string Draw = "cbbw_activ";       // unfold on draw

    private readonly Configuration config;
    private readonly IDataManager data;
    private readonly IPluginLog log;
    private readonly DirectoryInfo outputDir;

    private readonly AddTemporaryModAll addTempMod;
    private readonly RemoveTemporaryModAll removeTempMod;
    private readonly ApiVersion apiVersion;
    private readonly RedrawObject redrawObject;

    public sealed class WeaponResult
    {
        public ushort WeaponId { get; init; }
        public string GamePath { get; init; } = string.Empty;
        public List<string> ItemNames { get; } = new();
        public string Status { get; set; } = "Not checked";
        public bool Patched { get; set; }
        public List<PapPatcher.PapEntry> Entries { get; set; } = new();
        public List<string> Remapped { get; set; } = new();
    }

    public List<WeaponResult> Results { get; private set; } = new();
    public string LastMessage { get; private set; } = "Not applied yet.";
    public bool IsApplied { get; private set; }

    /// <summary>Icon ID of the Death Scythe (or the first scythe found), for the settings window.</summary>
    public uint HeaderIconId { get; private set; }

    public ScytheService(Configuration config)
    {
        this.config = config;
        data = Plugin.DataManager;
        log = Plugin.Log;

        var pi = Plugin.PluginInterface;
        addTempMod = new AddTemporaryModAll(pi);
        removeTempMod = new RemoveTemporaryModAll(pi);
        apiVersion = new ApiVersion(pi);
        redrawObject = new RedrawObject(pi);

        outputDir = new DirectoryInfo(Path.Combine(pi.ConfigDirectory.FullName, "patched"));
    }

    public bool IsPenumbraAvailable()
    {
        try
        {
            apiVersion.Invoke();
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Scan, patch and push to Penumbra. Call on the framework thread.</summary>
    public void Apply()
    {
        Results = Discover();
        outputDir.Create();

        var redirects = new Dictionary<string, string>();
        var targets = new List<string> { SheathedIdle, Sheathe };
        if (config.PatchDrawAnimation)
            targets.Add(Draw);

        foreach (var weapon in Results)
        {
            try
            {
                if (!data.FileExists(weapon.GamePath))
                {
                    weapon.Status = "No weapon.pap for this model";
                    continue;
                }

                var original = data.GetFile(weapon.GamePath)?.Data;
                if (original is null)
                {
                    weapon.Status = "Could not read file";
                    continue;
                }

                weapon.Entries = PapPatcher.ReadEntries(original);
                var patched = PapPatcher.RemapToSource(original, OpenIdle, targets, out var remapped);
                weapon.Remapped = remapped;

                var outPath = Path.Combine(outputDir.FullName, $"w{weapon.WeaponId:D4}_weapon.pap");
                File.WriteAllBytes(outPath, patched);
                redirects[weapon.GamePath] = outPath;

                weapon.Patched = true;
                weapon.Status = "Patched: " + string.Join(", ", remapped);
            }
            catch (Exception ex)
            {
                weapon.Patched = false;
                weapon.Status = "Skipped: " + ex.Message;
                log.Warning(ex, $"Could not patch {weapon.GamePath}");
            }
        }

        if (!IsPenumbraAvailable())
        {
            IsApplied = false;
            LastMessage = "Penumbra is not loaded. Patched files were built but not applied.";
            return;
        }

        removeTempMod.Invoke(TemporaryModTag, TemporaryModPriority);

        if (redirects.Count == 0)
        {
            IsApplied = false;
            LastMessage = "No scythe animation files could be patched. See the table below.";
            return;
        }

        var ec = addTempMod.Invoke(TemporaryModTag, redirects, string.Empty, TemporaryModPriority);
        IsApplied = ec == PenumbraApiEc.Success;
        LastMessage = IsApplied
            ? $"Applied to {redirects.Count} weapon file(s). Change zones or relog if the scythe still folds."
            : $"Penumbra refused the temporary mod: {ec}.";
        log.Information(LastMessage);
        if (IsApplied)
            RedrawLocalPlayer();
    }

    /// <summary>Remove the temporary mod from Penumbra. Call on the framework thread.</summary>
    public void Remove()
    {
        if (!IsPenumbraAvailable())
        {
            IsApplied = false;
            LastMessage = "Penumbra is not loaded; nothing to remove.";
            return;
        }

        var ec = removeTempMod.Invoke(TemporaryModTag, TemporaryModPriority);
        IsApplied = false;
        LastMessage = ec is PenumbraApiEc.Success or PenumbraApiEc.NothingChanged
            ? "Removed. Change zones or relog to see the original fold again."
            : $"Penumbra returned {ec} while removing.";
        log.Information(LastMessage);
        RedrawLocalPlayer();
    }

    /// <summary>
    /// Ask Penumbra to redraw the local player (object index 0) so the weapon is reloaded
    /// through the current redirects without waiting for a zone change.
    /// </summary>
    private void RedrawLocalPlayer()
    {
        try
        {
            redrawObject.Invoke(0, RedrawType.Redraw);
        }
        catch (Exception ex)
        {
            log.Warning(ex, "Could not ask Penumbra to redraw the player.");
        }
    }

    /// <summary>Collect every w#### used by a Reaper weapon, plus known and user-added IDs.</summary>
    private List<WeaponResult> Discover()
    {
        var byId = new SortedDictionary<ushort, WeaponResult>();

        WeaponResult Get(ushort id)
        {
            if (!byId.TryGetValue(id, out var r))
            {
                r = new WeaponResult
                {
                    WeaponId = id,
                    GamePath = $"chara/weapon/w{id:D4}/animation/a0001/wp_common/resident/weapon.pap",
                };
                byId[id] = r;
            }
            return r;
        }

        HeaderIconId = 0;
        uint firstIcon = 0;

        var items = data.GetExcelSheet<Item>();
        foreach (var item in items)
        {
            if (item.ClassJobUse.RowId != ReaperClassJobId || item.ModelMain == 0)
                continue;

            // For weapons, the low 16 bits of ModelMain are the w#### primary ID.
            var weaponId = (ushort)(item.ModelMain & 0xFFFF);
            if (weaponId == 0)
                continue;

            var name = item.Name.ExtractText();
            Get(weaponId).ItemNames.Add(name);

            if (firstIcon == 0)
                firstIcon = item.Icon;
            if (HeaderIconId == 0 && name == "Death Scythe")
                HeaderIconId = item.Icon;
        }

        if (HeaderIconId == 0)
            HeaderIconId = firstIcon;

        foreach (var id in KnownWeaponIds.Concat(config.ExtraWeaponIds))
            Get(id);

        return byId.Values.ToList();
    }

    public void Dispose()
    {
        try
        {
            if (IsPenumbraAvailable())
                removeTempMod.Invoke(TemporaryModTag, TemporaryModPriority);
        }
        catch (Exception ex)
        {
            log.Warning(ex, "Failed to remove temporary mod on unload.");
        }
    }
}
