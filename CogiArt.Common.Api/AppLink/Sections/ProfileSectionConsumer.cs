// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Text;
using System.Text.Json;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Wire;

namespace CogiArt.Common.Api.AppLink.Sections;

/// <summary>Takes the source's profile: a name within its limit and, if any, a picture that passes the rules.</summary>
public sealed class ProfileSectionConsumer : IAppLinkSectionConsumer
{
    public string Section => AppLinkProtocol.ProfileSection;

    public bool Accepts(byte[] content) => Read(content) is not null;

    /// <returns>Null when the content is not an acceptable profile</returns>
    public static SharedProfile? Read(byte[]? content)
    {
        if (content is null)
        {
            return null;
        }

        try
        {
            var profile = JsonSerializer.Deserialize<SharedProfile>(content, AppLinkJson.Options);
            return profile is { Name.Length: <= AppLinkLimits.NameLength }
                && (profile.Picture is null || SharedPictureRules.IsAcceptable(profile.Picture))
                    ? profile with { Name = TextSanitizer.CleanName(profile.Name, AppLinkLimits.NameLength) }
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
