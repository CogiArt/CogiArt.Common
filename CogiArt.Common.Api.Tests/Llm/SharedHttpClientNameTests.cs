// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// Documents what happens when an app already registered a named client under one of the library's names: the registrations of one
/// name are merged in order, so the library's settings, made later in <c>AddCogiArtCommon</c>, win over the app's earlier ones. An app
/// that keeps its own clients gives them other names.
/// </summary>
[TestFixture]
public class SharedHttpClientNameTests
{
    [Test]
    public void An_app_client_with_a_library_name_registered_before_AddCogiArtCommon_gets_the_library_settings()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddHttpClient(LlmHttpClientNames.Llm, client => client.Timeout = TimeSpan.FromSeconds(1));
        services.AddCogiArtCommon<TestDbContext>(options =>
        {
            options.Llm.Enabled = true;
            options.Llm.SecretPurpose = "CogiArt.Common.Tests.Secrets.v1";
        });
        using var provider = services.BuildServiceProvider();

        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(LlmHttpClientNames.Llm);

        client.Timeout.ShouldBe(TimeSpan.FromMinutes(LlmHttpClientLimits.LlmTimeoutMinutes));
    }
}
