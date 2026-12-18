// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Auth;
using Klacks.Common.Api.Core.Outbound;
using Klacks.Common.Api.Hosting;
using Klacks.Common.Api.Llm;
using Klacks.Common.Api.Mcp;
using Klacks.Common.Api.Preferences;
using Klacks.Common.Api.Speech;
using Klacks.Common.Api.Devices;
using Klacks.Common.Api.McpClient;

namespace Klacks.Common.Api.Core;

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
/// <param name="Speech">Where the speech services listen and the app's built-in name list; the app binds its own section into it</param>
public sealed class KlacksCommonOptions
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
}
