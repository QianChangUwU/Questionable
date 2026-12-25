using System.Linq;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin;
using Microsoft.Extensions.Logging;
using Questionable.Functions;
using Questionable.Model.Common;

namespace Questionable.Controller.CombatModules;

[RegisterSingleton<ICombatModule, AeAssistModule>(Duplicate = DuplicateStrategy.Append)]
internal sealed class AeAssistModule
(
    ILogger<AeAssistModule> logger,
    ChatFunctions chatFunctions,
    IDalamudPluginInterface pluginInterface,
    Configuration configuration
) : ICombatModule
{
    private const string AeAssist4InternalName = "AEAssist4";
    private const string AeAssistV3InternalName = "AEAssistV3";

    private bool _active;
    private bool _isV4;

    public bool CanHandleFight(CombatController.CombatData combatData)
    {
        if (configuration.General.CombatModule != ECombatModule.AeAssist)
            return false;

        // AEAssist 4 (open source, https://github.com/AEAssistDev/AEAssist) is the supported version; AEAssist V3
        // is only kept as a fallback for users that have not migrated yet.
        if (IsLoaded(AeAssist4InternalName))
        {
            _isV4 = true;
            return true;
        }

        if (IsLoaded(AeAssistV3InternalName))
        {
            _isV4 = false;
            return true;
        }

        logger.LogWarning("AE Assist is selected but not loaded");
        return false;
    }

    public bool Start(CombatController.CombatData combatData)
    {
        if (_active)
            return true;

        if (_isV4)
        {
            // "/ae start" makes sure the rotation is enabled (not paused/stopped); "/ae target on" enables AE's
            // auto target selection so enemies that aggro us are picked up. AEAssist 4 has no command for its
            // "proactive attack" option (out-of-combat pulling), that has to be enabled in AEAssist's own settings.
            logger.LogInformation("Starting combat with AE Assist 4");
            chatFunctions.ExecuteCommand("/ae start");
            chatFunctions.ExecuteCommand("/ae target on");
            _active = true;
            return true;
        }

        logger.LogInformation("Starting combat with AE Assist");
        chatFunctions.ExecuteCommand("/aepull on");
        chatFunctions.ExecuteCommand("/aeTargetSelector on");
        chatFunctions.ExecuteCommand("/aeTargetSelector mode6");
        chatFunctions.ExecuteCommand("/aeTargetSelector NoTargetOnly off");
        _active = true;
        return true;
    }

    public bool Stop()
    {
        if (!_active)
            return true;

        if (_isV4)
        {
            // Auto target selection is a persisted user setting in AEAssist 4, and the rotation is shared with all
            // other content, so neither is disabled again once the quest fight is over.
            logger.LogInformation("Stopping combat with AE Assist 4");
            _active = false;
            return true;
        }

        logger.LogInformation("Stopping combat with AE Assist");
        chatFunctions.ExecuteCommand("/aeTargetSelector off");
        chatFunctions.ExecuteCommand("/aepull off");
        _active = false;
        return true;
    }

    public void Update(IGameObject nextTarget)
    {
    }

    public bool CanAttack(IBattleNpc target) => true;

    private bool IsLoaded(string internalName)
        => pluginInterface.InstalledPlugins.Any(x => x.InternalName == internalName && x.IsLoaded);
}
