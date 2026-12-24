// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>The section store over the content a <see cref="FakeSharedContent"/> hands out.</summary>
/// <param name="content">The content both work on</param>
internal sealed class FakeSharedSectionStore(FakeSharedContent content) : IAppLinkSharedSectionStore
{
    public Task<IReadOnlyList<AppLinkSharedSection>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AppLinkSharedSection>>(
            [.. content.Sections.Keys.Select(name => new AppLinkSharedSection { Section = name })]);

    public Task SaveAsync(AppLinkSharedSection section, CancellationToken cancellationToken)
    {
        content.Sections[section.Section] = section.Content!;
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string section, CancellationToken cancellationToken)
    {
        content.Sections.Remove(section);
        return Task.CompletedTask;
    }

    public Task<byte[]?> ReadLocalAsync(string section, CancellationToken cancellationToken) =>
        Task.FromResult(content.Sections.GetValueOrDefault(section));

    public Task ChangeLocalAsync(string section, Func<byte[]?, byte[]?> change, CancellationToken cancellationToken)
    {
        if (change(content.Sections.GetValueOrDefault(section)) is { } changed)
        {
            content.Sections[section] = changed;
        }

        return Task.CompletedTask;
    }

    public Task ClearAsync(CancellationToken cancellationToken)
    {
        content.Sections.Clear();
        return Task.CompletedTask;
    }
}
