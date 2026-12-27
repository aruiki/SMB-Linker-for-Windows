using System;
using System.Collections.Generic;
using System.Linq;
using SMBLinker.Native;

namespace SMBLinker.Core;

/// <summary>A network drive Windows already has that SMB Linker does not manage yet.</summary>
public sealed record ExistingDrive(string DriveLetter, string Server, string Share, string UserName);

/// <summary>Finds network drives that are already mapped, so they can be imported. Read-only.</summary>
internal static class ExistingDrives
{
    public static List<ExistingDrive> Find(IEnumerable<MountProfile> managed)
    {
        var skip = managed.Select(p => p.LocalName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var found = new List<ExistingDrive>();

        // Connected drives first; remembered ones add drives that are currently unavailable.
        foreach (var c in WNet.EnumConnected().Concat(WNet.EnumRemembered()))
        {
            if (c.LocalName is not { Length: 2 } local || !char.IsAsciiLetter(local[0]) || local[1] != ':') continue;
            if (Split(c.RemoteName) is not { } target) continue;
            if (!skip.Add(local)) continue;
            found.Add(new ExistingDrive(local[..1].ToUpperInvariant(), target.server, target.share, WNet.GetUser(local) ?? ""));
        }
        return found.OrderBy(d => d.DriveLetter, StringComparer.Ordinal).ToList();
    }

    /// <summary>True if the user name reported for a drive is the signed-in Windows account.</summary>
    internal static bool IsWindowsAccount(string userName) =>
        userName.Equals($@"{Environment.UserDomainName}\{Environment.UserName}", StringComparison.OrdinalIgnoreCase);

    /// <summary>Splits \\server\share, or returns null if the path is not an SMB share.</summary>
    internal static (string server, string share)? Split(string remote)
    {
        if (!remote.StartsWith(@"\\", StringComparison.Ordinal)) return null;
        var parts = remote[2..].TrimEnd('\\').Split('\\', 2);
        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0) return null;

        // Remote Desktop, WSL and WebDAV drives also look like UNC paths but do not use port 445.
        var server = parts[0];
        if (server.Equals("tsclient", StringComparison.OrdinalIgnoreCase)
            || server.Equals("wsl$", StringComparison.OrdinalIgnoreCase)
            || server.Equals("wsl.localhost", StringComparison.OrdinalIgnoreCase)
            || server.Contains('@')
            || parts[1].StartsWith("DavWWWRoot", StringComparison.OrdinalIgnoreCase)) return null;
        return (server, parts[1]);
    }
}