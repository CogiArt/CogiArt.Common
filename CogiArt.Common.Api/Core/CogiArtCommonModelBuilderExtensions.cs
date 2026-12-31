// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Usage;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.OwnerNotices;
using CogiArt.Common.Api.Preferences;
using CogiArt.Common.Api.Profile;
using CogiArt.Common.Api.Retention;
using CogiArt.Common.Api.Speech;
using Microsoft.EntityFrameworkCore;
using CogiArt.Common.Api.Devices;
using CogiArt.Common.Api.McpClient;

namespace CogiArt.Common.Api.Core;

/// <summary>
/// Adds the library's tables to the app's model. The app calls it in <c>OnModelCreating</c>, keeps its own migrations and adds its own
/// foreign keys (for example from <c>owner_preference.owner_id</c> to its owner table). The names assume Npgsql with snake_case naming.
/// The preference tables are always added; the speech tables unless the app passes <see cref="CogiArtCommonAreas.WithoutSpeech"/>, which
/// it does exactly when it switches the speech area off (<c>CogiArtCommonOptions.Speech.Enabled = false</c>); the LLM tables only with
/// <see cref="CogiArtCommonAreas.Llm"/>, which an app passes exactly when it switches the LLM area on (<c>CogiArtCommonOptions.Llm.Enabled</c>).
/// The table of the daily count only with <see cref="CogiArtCommonAreas.LlmDailyUsage"/>, passed exactly when
/// <c>CogiArtCommonOptions.Llm.CountDailyUsage</c> is on as well.
/// The MCP token table only with <see cref="CogiArtCommonAreas.Mcp"/>, passed exactly when <c>CogiArtCommonOptions.Mcp.Enabled</c> is on;
/// the Auth tables only with <see cref="CogiArtCommonAreas.Auth"/>, passed exactly when <c>CogiArtCommonOptions.Auth.Enabled</c> is on;
/// the Devices tables only with <see cref="CogiArtCommonAreas.Devices"/>, passed exactly when <c>CogiArtCommonOptions.Devices.Enabled</c> is on;
/// the McpClient tables only with <see cref="CogiArtCommonAreas.McpClient"/>, passed exactly when <c>CogiArtCommonOptions.McpClient.Enabled</c> is on.
/// The table of the connected apps only with <see cref="CogiArtCommonAreas.AppLinkSource"/>, passed exactly when <c>CogiArtCommonOptions.AppLink.SourceEnabled</c> is on; the table of the own source only with <see cref="CogiArtCommonAreas.AppLinkLinked"/>,
/// passed exactly when <c>CogiArtCommonOptions.AppLink.LinkedEnabled</c> is on. The table of the owner's notices only with
/// <see cref="CogiArtCommonAreas.OwnerNotices"/>, passed exactly when <c>CogiArtCommonOptions.OwnerNotices.Enabled</c> is on.
/// The table of the owner's passkeys only with <see cref="CogiArtCommonAreas.Passkeys"/>, needed when <c>CogiArtCommonOptions.Auth.PasskeyOrigin</c> is set.
/// Flags and switches must agree, because the services of an area query its tables and an app without the area needs none of them.
/// </summary>
/// <param name="modelBuilder">The app's model builder</param>
/// <param name="areas">The optional areas the app uses; default none</param>
public static class CogiArtCommonModelBuilderExtensions
{
    public static ModelBuilder ApplyCogiArtCommonConfigurations(this ModelBuilder modelBuilder, CogiArtCommonAreas areas = CogiArtCommonAreas.None)
    {
        OwnerPreferenceModelConfiguration.Apply(modelBuilder);
        if (!areas.HasFlag(CogiArtCommonAreas.WithoutSpeech))
        {
            SpeechModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(CogiArtCommonAreas.Llm))
        {
            LlmModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(CogiArtCommonAreas.LlmDailyUsage))
        {
            LlmDailyUsageModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(CogiArtCommonAreas.Mcp))
        {
            McpModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(CogiArtCommonAreas.Auth))
        {
            AuthModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(CogiArtCommonAreas.Devices))
        {
            DevicesModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(CogiArtCommonAreas.McpClient))
        {
            McpClientModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(CogiArtCommonAreas.AppLinkSource))
        {
            AppLinkSourceModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(CogiArtCommonAreas.AppLinkLinked))
        {
            AppLinkLinkedModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(CogiArtCommonAreas.SignInSource))
        {
            SignInSourceModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(CogiArtCommonAreas.SignInLinked))
        {
            SignInLinkedModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(CogiArtCommonAreas.SignInOnly))
        {
            SignInOnlyModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(CogiArtCommonAreas.Profile))
        {
            ProfileModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(CogiArtCommonAreas.AboutMe))
        {
            AboutMeModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(CogiArtCommonAreas.ConversationRetention))
        {
            ConversationRetentionModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(CogiArtCommonAreas.OwnerNotices))
        {
            OwnerNoticeModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(CogiArtCommonAreas.Passkeys))
        {
            PasskeyModelConfiguration.Apply(modelBuilder);
        }

        return modelBuilder;
    }
}
