#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/FloodProtectorAction.java (canPerformAction: the interval, the count of the
// refused requests, the log once per interval, and the punishment) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Security;

/// <summary>
/// One flood protector of one client. It allows one request per <see cref="FloodProtectorSettings.ProtectionInterval"/> server ticks, counts the
/// requests it refuses within that interval, and applies the configured punishment when the count reaches the configured limit.
/// </summary>
/// <remarks>
/// The reference synchronises the whole method; the port uses the same lock, because the game master check and the punishment callbacks read state the
/// client writes on other threads. A character that is a game master is allowed every request, as in the reference.
/// </remarks>
public sealed class FloodProtectorAction(
    IFloodProtectedClient client,
    FloodProtectorSettings settings,
    Func<int> gameTicks,
    ILogger logger)
{
    private readonly object _gate = new();
    private int _nextTick = gameTicks();
    private int _requests;
    private bool _punishmentInProgress;
    private bool _logged;

    /// <summary>The settings of this protector.</summary>
    public FloodProtectorSettings Settings => settings;

    /// <summary>
    /// Asks whether the request is allowed. A refused request is counted, and the punishment runs when the count reaches its limit.
    /// </summary>
    public bool CanPerformAction()
    {
        if (client.IsGameMaster)
        {
            return true;
        }

        lock (_gate)
        {
            var currentTick = gameTicks();
            if (currentTick < _nextTick || _punishmentInProgress)
            {
                if (settings.LogFlooding && !_logged)
                {
                    var millisUntilNext = (settings.ProtectionInterval - (_nextTick - currentTick)) * 100;
                    logger.LogWarning(
                        "{Protector}: {Client} called the command ~{Millis} ms after the previous one.",
                        settings.Type,
                        client.DescribeClient(),
                        millisUntilNext);
                    _logged = true;
                }

                _requests++;
                if (!_punishmentInProgress && settings.PunishmentLimit > 0 && _requests >= settings.PunishmentLimit)
                {
                    Punish();
                }

                return false;
            }

            if (settings.LogFlooding && _requests > 0)
            {
                logger.LogWarning(
                    "{Protector}: {Client} issued {Count} extra requests within ~{Millis} ms.",
                    settings.Type,
                    client.DescribeClient(),
                    _requests,
                    settings.ProtectionInterval * 100);
            }

            _nextTick = currentTick + settings.ProtectionInterval;
            _logged = false;
            _requests = 0;
            return true;
        }
    }

    private void Punish()
    {
        _punishmentInProgress = true;
        try
        {
            switch (settings.Punishment)
            {
                case FloodPunishment.Kick:
                    logger.LogWarning("{Protector}: {Client} was kicked for flooding.", settings.Type, client.DescribeClient());
                    client.Kick();
                    break;
                case FloodPunishment.Ban:
                    logger.LogWarning(
                        "{Protector}: {Client} was banned for flooding for {Minutes} minutes.",
                        settings.Type,
                        client.DescribeClient(),
                        settings.PunishmentTime.TotalMinutes);
                    client.BanAccount(settings.PunishmentTime);
                    break;
                case FloodPunishment.Jail:
                    logger.LogWarning(
                        "{Protector}: {Client} reached the jail punishment, which the port does not have; the client is kicked instead.",
                        settings.Type,
                        client.DescribeClient());
                    client.Kick();
                    break;
                case FloodPunishment.None:
                    logger.LogWarning("{Protector}: {Client} keeps flooding; the punishment is none.", settings.Type, client.DescribeClient());
                    break;
                default:
                    logger.LogWarning("{Protector}: unknown punishment {Punishment}.", settings.Type, settings.Punishment);
                    break;
            }
        }
        finally
        {
            _punishmentInProgress = false;
        }
    }
}
