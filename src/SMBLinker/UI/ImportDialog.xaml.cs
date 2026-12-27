using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SMBLinker.Core;
using SMBLinker.Native;

namespace SMBLinker.UI;

public sealed class ImportRow
{
    public required ExistingDrive Drive { get; init; }
    public bool? Selected { get; set; } = true;
    public string Title => $@"{Drive.Share} ({Drive.DriveLetter}:)";
}

/// <summary>Drives that share a server and user name, so the password is only asked for once.</summary>
public sealed partial class ImportGroup : INotifyPropertyChanged
{
    private string _password = "";

    public required string Server { get; init; }
    public required List<ImportRow> Drives { get; init; }
    public string UserName { get; set; } = "";
    public string Password
    {
        get => _password;
        set
        {
            if (_password == value) return;
            _password = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowWarning)));
        }
    }

    /// <summary>The user name the drives are connected with now, if it is not the Windows account.</summary>
    public string OtherUser { get; init; } = "";
    public string Warning => Strings.F("imp.otherUser", OtherUser);

    /// <summary>Without a password these drives connect as the Windows account, which the server may reject.</summary>
    public Visibility ShowWarning => OtherUser.Length > 0 && Password.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>Lets the user pick already mapped network drives to manage with SMB Linker.</summary>
public sealed partial class ImportDialog : ContentDialog
{
    private readonly List<ImportGroup> _groups;

    /// <summary>The profiles to add. Passwords are already saved in Credential Manager.</summary>
    public List<MountProfile> Result { get; } = new();

    public ImportDialog(IReadOnlyCollection<ExistingDrive> drives)
    {
        InitializeComponent();
        _groups = drives
            .GroupBy(d => (server: d.Server.ToUpperInvariant(), user: d.UserName.ToUpperInvariant()))
            .Select(g => new ImportGroup
            {
                Server = g.First().Server,
                UserName = g.First().UserName,
                OtherUser = ExistingDrives.IsWindowsAccount(g.First().UserName) ? "" : g.First().UserName,
                Drives = g.Select(d => new ImportRow { Drive = d }).ToList(),
            })
            .ToList();
        GroupList.ItemsSource = _groups;

        bool any = _groups.Count > 0;
        IntroText.Text = Strings.T(any ? "imp.intro" : "imp.none");
        PasswordHint.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        IsPrimaryButtonEnabled = any;
    }

    private void Import_Click(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (!_groups.Any(g => g.Drives.Any(d => d.Selected == true)))
        {
            Fail(args, Strings.T("imp.errNone"));
            return;
        }

        var profiles = new List<MountProfile>();
        try
        {
            foreach (var g in _groups)
            {
                // Without a password, connect the way Windows does: with the Windows account or a
                // login Windows itself has saved for this server.
                var user = g.Password.Length > 0 ? g.UserName.Trim() : "";
                if (g.Password.Length > 0 && user.Length == 0 && g.Drives.Any(d => d.Selected == true))
                    throw new InvalidOperationException(Strings.F("imp.errUser", g.Server));

                foreach (var row in g.Drives.Where(d => d.Selected == true))
                {
                    var p = new MountProfile
                    {
                        Server = row.Drive.Server,
                        Share = row.Drive.Share,
                        DriveLetter = row.Drive.DriveLetter,
                        UserName = user,
                    };
                    // Keep a custom name or icon the drive already has in Explorer.
                    (p.Label, p.Icon) = ExplorerCustomizer.Read(p);
                    profiles.Add(p);
                    if (user.Length > 0) CredMan.Save(CredMan.TargetFor(p.Id), p.QualifiedUserName ?? "", g.Password);
                }
            }
        }
        catch (Exception ex)
        {
            foreach (var p in profiles) CredMan.Delete(CredMan.TargetFor(p.Id));
            if (ex is not InvalidOperationException) Log.Error("Import failed", ex);
            Fail(args, ex.Message);
            return;
        }

        foreach (var g in _groups) g.Password = "";
        Result.AddRange(profiles);
    }

    private void Fail(ContentDialogButtonClickEventArgs args, string message)
    {
        args.Cancel = true;
        ErrorBar.Message = message;
        ErrorBar.IsOpen = true;
    }
}