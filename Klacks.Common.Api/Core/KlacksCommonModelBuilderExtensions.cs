// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Auth;
using Klacks.Common.Api.Llm;
using Klacks.Common.Api.Mcp;
using Klacks.Common.Api.Preferences;
using Klacks.Common.Api.Speech;
using Microsoft.EntityFrameworkCore;
using Klacks.Common.Api.Devices;
using Klacks.Common.Api.McpClient;

namespace Klacks.Common.Api.Core;

/// <summary>
/// Adds the library's tables to the app's model. The app calls it in <c>OnModelCreating</c>, keeps its own migrations and adds its own
/// foreign keys (for example from <c>owner_preference.owner_id</c> to its owner table). The names assume Npgsql with snake_case naming.
/// The preference tables are always added; the speech tables unless the app passes <see cref="KlacksCommonAreas.WithoutSpeech"/>, which
/// it does exactly when it switches the speech area off (<c>KlacksCommonOptions.Speech.Enabled = false</c>); the LLM tables only with
/// <see cref="KlacksCommonAreas.Llm"/>, which an app passes exactly when it switches the LLM area on (<c>KlacksCommonOptions.Llm.Enabled</c>).
/// The MCP token table only with <see cref="KlacksCommonAreas.Mcp"/>, passed exactly when <c>KlacksCommonOptions.Mcp.Enabled</c> is on;
/// the Auth tables only with <see cref="KlacksCommonAreas.Auth"/>, passed exactly when <c>KlacksCommonOptions.Auth.Enabled</c> is on;
/// the Devices tables only with <see cref="KlacksCommonAreas.Devices"/>, passed exactly when <c>KlacksCommonOptions.Devices.Enabled</c> is on;
/// the McpClient tables only with <see cref="KlacksCommonAreas.McpClient"/>, passed exactly when <c>KlacksCommonOptions.McpClient.Enabled</c> is on.
/// Flags and switches must agree, because the services of an area query its tables and an app without the area needs none of them.
/// </summary>
/// <param name="modelBuilder">The app's model builder</param>
/// <param name="areas">The optional areas the app uses; default none</param>
public static class KlacksCommonModelBuilderExtensions
{
    public static ModelBuilder ApplyKlacksCommonConfigurations(this ModelBuilder modelBuilder, KlacksCommonAreas areas = KlacksCommonAreas.None)
    {
        OwnerPreferenceModelConfiguration.Apply(modelBuilder);
        if (!areas.HasFlag(KlacksCommonAreas.WithoutSpeech))
        {
            SpeechModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(KlacksCommonAreas.Llm))
        {
            LlmModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(KlacksCommonAreas.Mcp))
        {
            McpModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(KlacksCommonAreas.Auth))
        {
            AuthModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(KlacksCommonAreas.Devices))
        {
            DevicesModelConfiguration.Apply(modelBuilder);
        }

        if (areas.HasFlag(KlacksCommonAreas.McpClient))
        {
            McpClientModelConfiguration.Apply(modelBuilder);
        }

        return modelBuilder;
    }
}
