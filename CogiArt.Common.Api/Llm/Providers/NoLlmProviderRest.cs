// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;

namespace CogiArt.Common.Api.Llm.Providers;

/// <summary>In an app without a link nothing changes an address behind the owner's back.</summary>
public sealed class NoLlmProviderRest : ILlmProviderRest
{
    public Task<bool> IsRestingAsync(LlmProviderSetting provider, CancellationToken cancellationToken) => Task.FromResult(false);

    public Task ForgetAsync(IEnumerable<string> providerIds, CancellationToken cancellationToken) => Task.CompletedTask;
}
