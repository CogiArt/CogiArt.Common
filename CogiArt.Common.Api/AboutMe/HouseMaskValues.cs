// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Llm.Masking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// Asks the house for the values to replace and keeps them in memory only. An answer counts for sixty seconds, a failure too once there
/// are values, and until then for a few seconds; while the house does not answer, the last values it gave go on counting. A house too old to know the section gives none.
/// </summary>
/// <param name="scopes">A scope of its own for each question, because this reader lives as long as the app</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives failure kinds, never content</param>
internal sealed class HouseMaskValues(IServiceScopeFactory scopes, TimeProvider time, ILogger<HouseMaskValues> logger) : IHouseMaskValues
{
    private static readonly TimeSpan AskTimeout = TimeSpan.FromSeconds(3);

    private volatile Held? _held;

    public async ValueTask<IReadOnlyList<LlmMaskValue>?> ReadAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await ReadFromHouseAsync(cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The values of the house for replacing could not be read ({ExceptionType})", exception.GetType().Name);
            return _held?.Values;
        }
    }

    private async Task<IReadOnlyList<LlmMaskValue>?> ReadFromHouseAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        if (services.GetService<IAppLinkLinkedStore>() is not { } links
            || await links.ReadAsync(cancellationToken) is not { State: AppLinkLinkState.Active } source)
        {
            return [];
        }

        var held = _held is { } last && last.Link == source.LinkId ? last : null;
        if (held is not null && time.GetUtcNow() - held.Read < (held.Values is null ? AboutMeMemory.FirstFailureLifetime : AboutMeMemory.Lifetime))
        {
            return held.Values;
        }

        var protector = services.GetRequiredService<AppLinkSecretProtector>();
        if (protector.Unprotect(source.ProtectedToken) is not { } token || protector.Unprotect(source.ProtectedLinkKey) is not { } linkKey)
        {
            return [];
        }

        var client = services.GetRequiredService<AppLinkSourceClient>();
        var values = await AskAsync(section => FetchAsync(client, source, Encoding.UTF8.GetString(token), linkKey, section, cancellationToken), cancellationToken);
        _held = new Held(source.LinkId, values ?? held?.Values, time.GetUtcNow());
        return _held.Values;
    }

    private async Task<IReadOnlyList<LlmMaskValue>?> AskAsync(Func<string, Task<AppLinkSectionFetchResult>> fetch, CancellationToken cancellationToken)
    {
        try
        {
            var fetched = await fetch(AboutMeMaskSection.Name);
            if (fetched.Answer is { } answer)
            {
                return answer.State == AppLinkAnswerStates.Content ? AboutMeMaskSection.Parse(answer.Content) : [];
            }

            // A wrong address or a proxy does not know the section either; only a sealed answer to an older one tells an old house.
            return fetched.NotKnown && (await fetch(AboutMeKinds.Section(AboutMeKind.CallName))).Answer is not null ? [] : null;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The house gave no values for replacing ({ExceptionType})", exception.GetType().Name);
            return null;
        }
    }

    private static async Task<AppLinkSectionFetchResult> FetchAsync(
        AppLinkSourceClient client, AppLinkSource source, string token, byte[] linkKey, string section, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(AskTimeout);
        return await client.FetchSectionAsync(
            source.SourceAddress, token, source.LinkId, linkKey, section, contentTag: null, source.ThisMachineOnly, limit.Token);
    }

    private sealed class Held(Guid link, IReadOnlyList<LlmMaskValue>? values, DateTimeOffset read)
    {
        internal Guid Link { get; } = link;

        internal IReadOnlyList<LlmMaskValue>? Values { get; } = values;

        internal DateTimeOffset Read { get; } = read;
    }
}
