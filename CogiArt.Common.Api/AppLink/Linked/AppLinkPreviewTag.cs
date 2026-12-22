// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json;
using CogiArt.Common.Api.AppLink.Wire;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// The tag of a preview: the source's content and the state here of the own entries it would replace, so "use these" is refused once
/// either changed. An own provider counts by its row version, which holds nothing of its key.
/// </summary>
internal static class AppLinkPreviewTag
{
    internal static string Of(string contentTag, AppLinkLocalSettings local, AppLinkAiContent content)
    {
        var incoming = content.Providers.Select(provider => provider.ProviderId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var own = local.Providers
            .Where(provider => !provider.IsShared && incoming.Contains(provider.ProviderId))
            .OrderBy(provider => provider.ProviderId, StringComparer.Ordinal)
            .Select(provider => new
            {
                provider.Id,
                provider.RowVersion,
                Models = local.Models
                    .Where(model => string.Equals(model.ProviderId, provider.ProviderId, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(model => model.ModelId, StringComparer.Ordinal)
                    .Select(model => new { model.ModelId, model.ModelName, model.ApiModelId, model.IsEnabled }),
            });
        return Base64Url.EncodeToString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { contentTag, own })));
    }
}
