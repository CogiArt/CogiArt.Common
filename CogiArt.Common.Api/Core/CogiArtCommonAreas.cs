// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core;

/// <summary>
/// The areas that change which tables <see cref="CogiArtCommonModelBuilderExtensions.ApplyCogiArtCommonConfigurations"/> adds to the
/// app's model. The preference tables are always added; the speech tables unless the app passes <see cref="WithoutSpeech"/> (the
/// speech area is on by default, so leaving it out is an opt-out); the LLM tables only with <see cref="Llm"/>; the MCP token table only with <see cref="Mcp"/>;
/// the Auth tables (owner, sessions, recovery codes, brake, sign-in log) only with <see cref="Auth"/>; the Devices tables only with
/// <see cref="Devices"/>; the McpClient tables (connections, tools, audit, audit key) only with <see cref="McpClient"/>; the table of the
/// connected apps only with <see cref="AppLinkSource"/>; the table of the own source only with <see cref="AppLinkLinked"/>;
/// the tables of the shared sign-in only with <see cref="SignInSource"/>, <see cref="SignInLinked"/> or <see cref="SignInOnly"/> (an app
/// with sessions of its own, AppLink.SignInOnlyEnabled); the profile table only with <see cref="Profile"/>; the table of the owner's details only with <see cref="AboutMe"/>; the table of the conversation retention only with <see cref="ConversationRetention"/>;
/// the table of the owner's notices only with <see cref="OwnerNotices"/>;
/// the table of the daily count of model calls only with <see cref="LlmDailyUsage"/> (<c>Llm.CountDailyUsage</c>);
/// the table of the owner's passkeys only with <see cref="Passkeys"/>, together with <see cref="Auth"/>.
/// </summary>
[Flags]
public enum CogiArtCommonAreas
{
    None = 0,
    Llm = 1,
    WithoutSpeech = 2,
    Mcp = 4,
    Auth = 8,
    Devices = 16,
    McpClient = 32,
    AppLinkSource = 64,
    AppLinkLinked = 128,
    SignInSource = 256,
    SignInLinked = 512,
    Profile = 1024,
    SignInOnly = 2048,
    OwnerNotices = 4096,
    Passkeys = 8192,
    AboutMe = 16384,
    ConversationRetention = 32768,
    LlmDailyUsage = 65536,
}
