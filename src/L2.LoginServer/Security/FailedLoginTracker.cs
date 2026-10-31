// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/LoginController.java (failed logins per address) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Collections.Concurrent;

namespace L2.LoginServer.Security;

/// <summary>Counts failed logins per address. A success clears the count; reaching the threshold asks for a ban and clears it.</summary>
public sealed class FailedLoginTracker
{
    private readonly ConcurrentDictionary<string, int> _failures = new(StringComparer.Ordinal);

    /// <summary>Records one failure. Returns <c>true</c> when the count reaches <paramref name="threshold"/>; the count is then cleared.</summary>
    public bool RecordFailure(string address, int threshold)
    {
        var count = _failures.AddOrUpdate(address, 1, (_, current) => current + 1);
        if (count < threshold)
        {
            return false;
        }

        _failures.TryRemove(address, out _);
        return true;
    }

    public void Reset(string address) => _failures.TryRemove(address, out _);
}
