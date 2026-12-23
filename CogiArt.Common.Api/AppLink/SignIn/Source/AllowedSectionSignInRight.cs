// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Source;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>The default right: the link's stored section list names <see cref="Section"/>.</summary>
/// <param name="clients">The connected apps</param>
public sealed class AllowedSectionSignInRight(IAppLinkClientRepository clients) : ISignInLinkRight
{
    public const string Section = "sign-in";
    private const char SectionSeparator = ',';

    public async Task<bool> IsGrantedAsync(Guid linkId, CancellationToken cancellationToken) =>
        (await clients.FindAsync(linkId, cancellationToken))?.AllowedSections.Split(SectionSeparator)
            .Contains(Section, StringComparer.Ordinal) ?? false;
}
