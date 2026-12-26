using System;
using System.Threading;
using System.Threading.Tasks;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Traders;
using SPTarkov.Server.Core.Servers;

namespace FurinaTrader.Server;

/// <summary>
/// Testing mode: after SPT has loaded existing profiles (SaveCallbacks) and
/// before the server starts serving, force-unlock the four mod traders.
/// New profiles are covered by TraderRegistrar setting
/// TraderBase.UnlockedByDefault to the testing_mode value.
/// </summary>
[Injectable(InjectionType.Singleton, OnLoadOrder.PostLoad + 1)]
public sealed class TestingModeProfileUnlocker : IOnLoad
{
    /// <summary>Set by ModEntry once the traders and config have loaded.</summary>
    public static bool IsActive { get; set; }

    private readonly ISptLogger<TestingModeProfileUnlocker> _logger;
    private readonly SaveServer _saveServer;
    private readonly ProfileHelper _profileHelper;
    private readonly TraderHelper _traderHelper;

    public TestingModeProfileUnlocker(
        ISptLogger<TestingModeProfileUnlocker> logger,
        SaveServer saveServer,
        ProfileHelper profileHelper,
        TraderHelper traderHelper)
    {
        _logger = logger;
        _saveServer = saveServer;
        _profileHelper = profileHelper;
        _traderHelper = traderHelper;
    }

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (!IsActive)
        {
            return Task.CompletedTask;
        }

        var unlockedProfiles = 0;
        try
        {
            foreach (var sessionId in _saveServer.GetProfiles().Keys)
            {
                try
                {
                    var pmc = _profileHelper.GetPmcProfile(sessionId);
                    if (pmc?.TradersInfo is null)
                    {
                        _logger.Warning(
                            $"[Furina-Trader] testing_mode: PMC traders data missing for profile {sessionId}; skipped.",
                            null);
                        continue;
                    }

                    foreach (var definition in TraderDefinitions.All)
                    {
                        if (!pmc.TradersInfo.ContainsKey(definition.Id))
                        {
                            _traderHelper.ResetTrader(sessionId, definition.Id);
                        }

                        _traderHelper.SetTraderUnlockedState(definition.Id, true, sessionId);
                    }

                    unlockedProfiles++;
                }
                catch (Exception ex)
                {
                    _logger.Warning(
                        $"[Furina-Trader] testing_mode: failed to force-unlock traders for profile {sessionId}: {ex.Message}",
                        ex);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(
                $"[Furina-Trader] testing_mode: failed to enumerate loaded profiles: {ex.Message}",
                ex);
            return Task.CompletedTask;
        }

        _logger.Info(
            $"[Furina-Trader] testing_mode: force-unlocked the four mod traders for {unlockedProfiles} loaded profile(s).",
            null);

        return Task.CompletedTask;
    }
}
