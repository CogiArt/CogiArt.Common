// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.LocalApps;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core.Outbound;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.OwnerNotices;
using CogiArt.Common.Api.Preferences;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.Profile;
using CogiArt.Common.Api.Retention;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Devices;
using CogiArt.Common.Api.McpClient;

namespace CogiArt.Common.Api.Core;

/// <summary>
/// The settings an including app gives the library.
/// </summary>
/// <param name="SupportedUiLanguages">The UI languages the app ships texts for; the server refuses any other. Default: all of <see cref="UiLanguages.All"/></param>
/// <param name="Llm">The app's language-model tasks, the purpose of its stored keys and the provider switches</param>
/// <param name="Mcp">The MCP area (access tokens and one MCP route for external AI tools); off by default</param>
/// <param name="Hosting">How the app is reached: the local mode (default, unchanged) or the server mode behind a reverse proxy</param>
/// <param name="Auth">The owner sign-in kit (setup, sign-in, brake, log, authenticator, step-up); off by default</param>
/// <param name="Devices">Device pairing (a client pairs once with a one-time code and then uses a device token); off by default, needs Auth</param>
/// <param name="McpClient">The MCP client of other apps' MCP servers (connections, tool acceptance, calls, audit); off by default, needs Auth</param>
/// <param name="OutboundAddressGuard">The opt-in guard of the model and cloud speech clients against private and internal addresses; off by default</param>
/// <param name="AppLink">Settings entered in one app and pulled by linked apps: the source side and the linked side, both off by default</param>
/// <param name="Profile">The owner's name and picture; off by default</param>
/// <param name="AboutMe">The owner's own details; off by default</param>
/// <param name="ConversationRetention">How long conversations are kept, as a setting of the house; off by default</param>
/// <param name="OwnerNotices">The library's table and routes for the security notices to the owner; off by default</param>
/// <param name="LocalApp">The app beside others on the same computer: its state file and the page that leads to the setup link; off by default</param>
/// <param name="Speech">Where the speech services listen and the app's built-in name list; the app binds its own section into it</param>
public sealed class CogiArtCommonOptions
{
    public IReadOnlyList<string> SupportedUiLanguages { get; set; } = UiLanguages.All;

    public KcSpeechOptions Speech { get; set; } = new();

    public KcLlmOptions Llm { get; set; } = new();

    public KcMcpOptions Mcp { get; set; } = new();

    public KcHostingOptions Hosting { get; set; } = new();

    public KcAuthOptions Auth { get; set; } = new();

    public KcDevicesOptions Devices { get; set; } = new();

    public KcMcpClientOptions McpClient { get; set; } = new();

    public KcOutboundAddressGuardOptions OutboundAddressGuard { get; set; } = new();

    public KcAppLinkOptions AppLink { get; set; } = new();

    public KcProfileOptions Profile { get; set; } = new();

    public KcAboutMeOptions AboutMe { get; set; } = new();

    public KcConversationRetentionOptions ConversationRetention { get; set; } = new();

    public KcOwnerNoticesOptions OwnerNotices { get; set; } = new();

    public KcLocalAppOptions LocalApp { get; set; } = new();
}
