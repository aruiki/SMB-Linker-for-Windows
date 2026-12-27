using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading.Tasks;

namespace SMBLinker.Core;

internal enum DriveHealth { Ok, Slow, Failed }

/// <summary>
/// Checks whether a mapped drive answers. A check on a sleeping or busy server can block for a long
/// time; it is then left running and picked up by the next call instead of being counted as a failure.
/// Windows ends it with an error by itself if the connection is really dead.
/// </summary>
internal sealed class DriveProbe
{
    private readonly Func<string, bool> _exists;
    private readonly int _timeoutMs;
    private readonly ConcurrentDictionary<string, Task<bool>> _running = new(StringComparer.OrdinalIgnoreCase);

    public DriveProbe(Func<string, bool>? exists = null, int timeoutMs = 5000)
    {
        _exists = exists ?? Directory.Exists;
        _timeoutMs = timeoutMs;
    }

    public async Task<DriveHealth> CheckAsync(string localName)
    {
        var probe = _running.GetOrAdd(localName, name => Task.Run(() => _exists(name + "\\")));
        if (await Task.WhenAny(probe, Task.Delay(_timeoutMs)).ConfigureAwait(false) != probe) return DriveHealth.Slow;
        Forget(localName);
        return await probe.ConfigureAwait(false) ? DriveHealth.Ok : DriveHealth.Failed;
    }

    /// <summary>Drops an unfinished check, because the drive was disconnected or mapped again.</summary>
    public void Forget(string localName) => _running.TryRemove(localName, out _);
}
