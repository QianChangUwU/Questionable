// Authored with LLM assistance, changes must be reviewed and owned by a human.
// Initial version reviewed and owned by @QianChangUwU
using Dalamud.Plugin.Ipc;

namespace Questionable.External;

[RegisterSingleton]
internal sealed class DailyRoutinesIpc : IDisposable
{
    private const string PluginName = "DailyRoutines";

    private readonly IFramework _framework;
    private readonly ILogger<DailyRoutinesIpc> _logger;
    private readonly IChatGui _chatGui;
    private readonly QuestController _questController;
    private readonly Configuration _configuration;

    private readonly ICallGateSubscriber<string, bool?> _isModuleEnabled;
    private readonly ICallGateSubscriber<string, bool, bool> _loadModule;
    private readonly ICallGateSubscriber<string, bool, bool, bool> _unloadModule;

    /// <summary>Modules that must be turned OFF during automation (they conflict with QST).</summary>
    private static readonly string[] ModulesToDisable =
    [
        "AutoTalkSkip",
        "AutoCutsceneSkip",
        "OptimizedInteraction"
    ];

    private static readonly string[] ModulesToEnable =
    [
        "AutoSnipeQuest",
        "AutoCancelNPCEmote",
        "IgnoreTransparencyWait",
        "IgnoreTurnAndLookAtWait"
    ];

    private static readonly Dictionary<string, string> ModuleDisplayNames = new()
    {
        { "AutoTalkSkip", "自动跳过对话" },
        { "AutoCutsceneSkip", "自动跳过过场动画" },
        { "OptimizedInteraction", "游戏原生交互优化" },
        { "AutoSnipeQuest", "自动完成观察任务" },
        { "AutoCancelNPCEmote", "自动取消NPC情感动作播放" },
        { "IgnoreTransparencyWait", "自动取消NPC淡入淡出等待" },
        { "IgnoreTurnAndLookAtWait", "自动取消NPC转身及视线调整等待" }
    };

    private static string GetModuleDisplayName(string module) =>
        ModuleDisplayNames.TryGetValue(module, out string? name) ? name : module;

    // Saved with the plugin config so a reload or crash while questing still restores the modules.
    private Configuration.DailyRoutinesConfiguration State => _configuration.DailyRoutines;

    private void NotifyUser(string message)
    {
        if (!_configuration.Notifications.DailyRoutinesModuleNotifications)
            return;

        _chatGui.Print(message, CommandHandler.MessageTag, CommandHandler.TagColor);
    }

    public DailyRoutinesIpc(
        IDalamudPluginInterface pluginInterface,
        IFramework framework,
        ILogger<DailyRoutinesIpc> logger,
        IChatGui chatGui,
        QuestController questController,
        Configuration configuration)
    {
        _framework = framework;
        _logger = logger;
        _chatGui = chatGui;
        _questController = questController;
        _configuration = configuration;

        _isModuleEnabled = pluginInterface.GetIpcSubscriber<string, bool?>($"{PluginName}.IsModuleEnabled");
        _loadModule = pluginInterface.GetIpcSubscriber<string, bool, bool>($"{PluginName}.LoadModule");
        _unloadModule = pluginInterface.GetIpcSubscriber<string, bool, bool, bool>($"{PluginName}.UnloadModule");

        _framework.Update += OnUpdate;
    }

    public void Dispose()
    {
        _framework.Update -= OnUpdate;
        RestoreModules();
    }

    private void OnUpdate(IFramework framework)
    {
        if (!Ipc.IsPluginLoaded(PluginName))
            return;

        if (!EzThrottler.Throttle("DailyRoutinesIpc.Check", 1000))
            return;

        bool hasActiveQuest = _questController.IsRunning ||
                              _questController.AutomationType != QuestController.EAutomationType.Manual;

        if (hasActiveQuest)
        {
            HandleConflictModulesDisable();
            HandleHelperModulesEnable();
        }
        else
        {
            RestoreModules();
        }
    }

    private void HandleConflictModulesDisable()
    {
        foreach (string module in ModulesToDisable)
        {
            if (State.DisabledByUs.Contains(module))
                continue;

            if (IsModuleEnabled(module) != true)
                continue;

            if (!UnloadModule(module))
                continue;

            AddState(State.DisabledByUs, module);
            NotifyUser(
                _LF("DailyRoutines {0} has been temporarily disabled to avoid conflicts with Questionable.",
                    GetModuleDisplayName(module)));
            _logger.LogInformation("Disabled DailyRoutines {Module} module due to Questionable automation", module);
        }
    }

    private void HandleHelperModulesEnable()
    {
        foreach (string module in ModulesToEnable)
        {
            if (State.EnabledByUs.Contains(module))
                continue;

            if (IsModuleEnabled(module) != false)
                continue;

            if (!LoadModule(module))
                continue;

            AddState(State.EnabledByUs, module);
            NotifyUser(
                _LF("DailyRoutines {0} has been temporarily enabled for Questionable.", GetModuleDisplayName(module)));
            _logger.LogInformation("Enabled DailyRoutines {Module} module for Questionable automation", module);
        }
    }

    private void RestoreModules()
    {
        if (!Ipc.IsPluginLoaded(PluginName))
            return;

        foreach (string module in State.DisabledByUs.ToList())
        {
            // Already enabled again (by the user or a previous partial restore).
            if (IsModuleEnabled(module) == true || LoadModule(module))
            {
                RemoveState(State.DisabledByUs, module);
                NotifyUser(_LF("DailyRoutines {0} has been re-enabled.", GetModuleDisplayName(module)));
                _logger.LogInformation("Re-enabled DailyRoutines {Module} module", module);
            }
        }

        foreach (string module in State.EnabledByUs.ToList())
        {
            // Already disabled again.
            if (IsModuleEnabled(module) == false || UnloadModule(module))
            {
                RemoveState(State.EnabledByUs, module);
                NotifyUser(_LF("DailyRoutines {0} has been disabled.", GetModuleDisplayName(module)));
                _logger.LogInformation("Disabled DailyRoutines {Module} module (restoring original state)", module);
            }
        }
    }

    private void AddState(HashSet<string> modules, string module)
    {
        modules.Add(module);
        _configuration.Save();
    }

    private void RemoveState(HashSet<string> modules, string module)
    {
        modules.Remove(module);
        _configuration.Save();
    }

    private bool? IsModuleEnabled(string module)
    {
        try
        {
            if (!_isModuleEnabled.HasFunction)
                return null;
            return _isModuleEnabled.InvokeFunc(module);
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "Failed to check DailyRoutines {Module} status", module);
            return null;
        }
    }

    private bool UnloadModule(string module)
    {
        try
        {
            if (!_unloadModule.HasFunction)
                return false;
            return _unloadModule.InvokeFunc(module, false, false);
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "Failed to disable DailyRoutines {Module}", module);
            return false;
        }
    }

    private bool LoadModule(string module)
    {
        try
        {
            if (!_loadModule.HasFunction)
                return false;
            return _loadModule.InvokeFunc(module, false);
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "Failed to enable DailyRoutines {Module}", module);
            return false;
        }
    }
}
