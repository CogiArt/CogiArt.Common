// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Core.Text;

namespace CogiArt.Common.Api.AppLink.Sections;

/// <summary>Offers the app's profile as a section: the name cleaned, the picture only when it may travel.</summary>
/// <param name="reader">The app's profile</param>
public sealed class ProfileSectionSource(ISharedProfileReader reader) : IAppLinkSectionSource
{
    public string Section => AppLinkProtocol.ProfileSection;

    public async Task<byte[]?> ReadAsync(CancellationToken cancellationToken)
    {
        var profile = await reader.ReadAsync(cancellationToken);
        var picture = profile.Picture is { } content && SharedPictureRules.IsAcceptable(content) ? content : null;
        return JsonSerializer.SerializeToUtf8Bytes(
            new SharedProfile(TextSanitizer.CleanName(profile.Name, AppLinkLimits.NameLength), picture), AppLinkJson.Options);
    }
}
