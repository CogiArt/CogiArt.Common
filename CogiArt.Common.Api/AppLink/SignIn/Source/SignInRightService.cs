// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>
/// Gives or takes away the sign-in right of one connected app: only the <see cref="AllowedSectionSignInRight.Section"/> entry of its
/// list changes. Taking it away also ends every yes of the link.
/// </summary>
/// <param name="rights">The section list</param>
/// <param name="approvals">The yeses</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives link ids</param>
public sealed class SignInRightService(
    ISignInRightRepository rights, ISignInApprovalRepository approvals, TimeProvider time, ILogger<SignInRightService> logger)
{
    private const char SectionSeparator = ',';
    private const int MaxTries = 5;

    /// <returns>Null for an unknown or revoked link</returns>
    public async Task<SignInRightAnswer?> FindAsync(Guid linkId, CancellationToken cancellationToken) =>
        await rights.FindSectionsAsync(linkId, cancellationToken) is { } sections
            ? new SignInRightAnswer(Entries(sections).Contains(AllowedSectionSignInRight.Section, StringComparer.Ordinal))
            : null;

    /// <returns>False for an unknown or revoked link</returns>
    public async Task<bool> SetAsync(Guid linkId, bool allowed, CancellationToken cancellationToken)
    {
        for (var tried = 0; tried < MaxTries; tried++)
        {
            if (await rights.FindSectionsAsync(linkId, cancellationToken) is not { } sections)
            {
                return false;
            }

            var others = Entries(sections).Where(entry => !string.Equals(entry, AllowedSectionSignInRight.Section, StringComparison.Ordinal));
            var next = string.Join(SectionSeparator, allowed ? others.Append(AllowedSectionSignInRight.Section) : others);
            if (await rights.TryReplaceSectionsAsync(linkId, sections, next, cancellationToken))
            {
                if (!allowed)
                {
                    await approvals.EndAllAsync(linkId, time.GetUtcNow().UtcDateTime);
                }

                logger.LogInformation("The sign-in right of link {LinkId} was set to {Allowed}", linkId, allowed);
                return true;
            }
        }

        throw new InvalidOperationException("The section list of the link kept changing.");
    }

    private static string[] Entries(string sections) =>
        sections.Split(SectionSeparator, StringSplitOptions.RemoveEmptyEntries);
}
