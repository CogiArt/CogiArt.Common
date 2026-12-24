// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.Hosting;

namespace CogiArt.Common.Api.LocalApps;

/// <summary>
/// The app as one of several on the same computer (local mode only; the server mode ignores all of it). With <see cref="Name"/> the app
/// writes a small state file, so that another app of the same account knows whether a password exists already. Off by default. Set it for
/// an installed app, not for a development start.
/// </summary>
public sealed partial class KcLocalAppOptions
{
    internal const string InvalidNameMessage = "LocalApp.Name must be 1 to 40 characters a-z, 0-9 and '-', starting with a letter.";
    internal const string InvalidAddressMessage =
        "LocalApp.Name and LocalApp.SetupLinkFile need LocalApp.Address: the app's own address on this computer, such as http://127.0.0.1:5100.";
    internal const string TwoAddressesMessage = "LocalApp.Address and AppLink.ReturnOrigin differ: both are the one address the browser opens the app at.";
    internal const string MissingOwnerMessage = "LocalApp.Name needs the Auth area or an ILocalAppOwner of the app: nothing else knows whether an owner exists.";

    /// <summary>The app's short name, also the name of its state file. Null: the app writes none.</summary>
    public string? Name { get; set; }

    /// <summary>The address the browser opens the app at; the same value as <c>AppLink.ReturnOrigin</c>.</summary>
    public string? Address { get; set; }

    /// <summary>The folder of the state files; null for the common one of this account (<see cref="LocalAppStateFolder"/>).</summary>
    public string? StateFolder { get; set; }

    /// <summary>The page <c>--setup-link --to-file</c> writes; with it <c>--setup-link</c> alone writes to a terminal only.</summary>
    public string? SetupLinkFile { get; set; }

    /// <summary>
    /// For the app that keeps the one password of all apps: the others that may be on this computer. With an entry <c>--setup-link</c>
    /// gives no link while one of them has a password or its state is not known.
    /// </summary>
    public IReadOnlyList<KcLocalKnownApp> KnownApps { get; set; } = [];

    internal string? NormalizedAddress =>
        AppLinkReturnOrigin.Normalize(Address) is { } origin && new Uri(origin).IsLoopback ? origin : null;

    internal bool IsNameValid() => Name is null || NameRule().IsMatch(Name);

    /// <param name="hosting">The server mode uses no local address</param>
    internal bool IsAddressValid(KcHostingOptions hosting) =>
        hosting.IsServer || (Name is null && SetupLinkFile is null && Address is null) || NormalizedAddress is not null;

    /// <param name="appLink">The return origin of the app</param>
    /// <param name="hosting">The server mode uses no local address</param>
    internal bool IsOneAddress(KcAppLinkOptions appLink, KcHostingOptions hosting) =>
        hosting.IsServer || NormalizedAddress is not { } address || appLink.ReturnOriginFor(hosting) is not { } origin || origin == address;

    [GeneratedRegex("^[a-z][a-z0-9-]{0,39}\\z")]
    private static partial Regex NameRule();
}
