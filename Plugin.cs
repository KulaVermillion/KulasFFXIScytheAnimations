using System;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using KulasFFXIScytheAnimations.Windows;
using Penumbra.Api.IpcSubscribers;

namespace KulasFFXIScytheAnimations;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/kulascythe";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IGameConfig GameConfig { get; private set; } = null!;

    public Configuration Configuration { get; }
    public ScytheService Scythes { get; }

    private readonly WindowSystem windowSystem = new("KulasFFXIScytheAnimations");
    private readonly MainWindow mainWindow;
    private readonly IDisposable penumbraInitialized;

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        Scythes = new ScytheService(Configuration);

        mainWindow = new MainWindow(this);
        windowSystem.AddWindow(mainWindow);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open Kula's FFXI Scythe Animations. Add 'on', 'off' or 'reapply' to skip the window.",
        });

        PluginInterface.UiBuilder.Draw += windowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleMainUi;

        // If Penumbra (re)loads after us, push the temporary mod again.
        penumbraInitialized = Initialized.Subscriber(PluginInterface, OnPenumbraInitialized);

        if (Configuration.Enabled)
            RunApply();
    }

    public void ToggleMainUi() => mainWindow.Toggle();

    public void RunApply() => Framework.RunOnFrameworkThread(() =>
    {
        try { Scythes.Apply(); }
        catch (Exception ex) { Log.Error(ex, "Apply failed."); }
    });

    public void RunRemove() => Framework.RunOnFrameworkThread(() =>
    {
        try { Scythes.Remove(); }
        catch (Exception ex) { Log.Error(ex, "Remove failed."); }
    });

    private void OnPenumbraInitialized()
    {
        if (Configuration.Enabled)
            RunApply();
    }

    private void OnCommand(string command, string args)
    {
        switch (args.Trim().ToLowerInvariant())
        {
            case "on":
                Configuration.Enabled = true;
                Configuration.Save();
                RunApply();
                break;
            case "off":
                Configuration.Enabled = false;
                Configuration.Save();
                RunRemove();
                break;
            case "reapply":
                // Reapply never turns the feature on by itself.
                if (Configuration.Enabled)
                    RunApply();
                break;
            default:
                ToggleMainUi();
                break;
        }
    }

    public void Dispose()
    {
        penumbraInitialized.Dispose();

        PluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleMainUi;

        windowSystem.RemoveAllWindows();
        mainWindow.Dispose();
        CommandManager.RemoveHandler(CommandName);

        Scythes.Dispose();
    }
}
