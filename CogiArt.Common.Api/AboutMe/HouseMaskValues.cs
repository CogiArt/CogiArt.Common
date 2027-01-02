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
/// are values, and until then for a few seconds. A value the house gave once goes on counting until the app restarts, because texts from
/// before a change still hold it; when the house takes the right away or the link ends, all are forgotten. Only an app that noted the right
/// (<see cref="HouseMaskMark"/>) is held up by a house it never read.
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
            return _held?.Result;
        }
    }

    private async Task<IReadOnlyList<LlmMaskValue>?> ReadFromHouseAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        if (services.GetService<IAppLinkLinkedStore>() is not { } links
            || await links.ReadAsync(cancellationToken) is not { State: AppLinkLinkState.Active } source)
        {
            _held = null;
            return [];
        }

        var held = _held is { } last && last.Link == source.LinkId ? last : null;
        if (held is not null && time.GetUtcNow() - held.Read < (held.Values is null ? AboutMeMemory.FirstFailureLifetime : AboutMeMemory.Lifetime))
        {
            return held.Result;
        }

        // The values of the last answer count anyway, so a house just found away is not waited for once more.
        if (held?.Values is not null && services.GetService<AboutMeMemory>()?.IsAway(source.LinkId) == true)
        {
            return held.Result;
        }

        var mark = new HouseMaskMark(services.GetRequiredService<IAppLinkSharedSectionStore>(), source.LinkId);
        var answer = await AskAsync(services, source, cancellationToken);
        var values = answer is { Allowed: true } ? [.. (held?.Values ?? []).Union(answer.Values)] : answer?.Values ?? held?.Values;
        _held = new Held(source.LinkId, values, values is null && await mark.IsSetAsync(cancellationToken), time.GetUtcNow());
        if (answer is not null)
        {
            await mark.SetAsync(answer.Allowed, cancellationToken);
        }

        return _held.Result;
    }

    private async Task<Answer?> AskAsync(IServiceProvider services, AppLinkSource source, CancellationToken cancellationToken)
    {
        var protector = services.GetRequiredService<AppLinkSecretProtector>();
        if (protector.Unprotect(source.ProtectedToken) is not { } token || protector.Unprotect(source.ProtectedLinkKey) is not { } linkKey)
        {
            return null;
        }

        var client = services.GetRequiredService<AppLinkSourceClient>();
        Task<AppLinkSectionFetchResult> Fetch(string section) =>
            FetchAsync(client, source, Encoding.UTF8.GetString(token), linkKey, section, cancellationToken);
        try
        {
            var fetched = await Fetch(AboutMeMaskSection.Name);
            if (fetched.Answer is { } answer)
            {
                return answer.State == AppLinkAnswerStates.Content ? new Answer(true, AboutMeMaskSection.Parse(answer.Content)) : Answer.NotAllowed;
            }

            // A wrong address or a proxy does not know the section either; only a sealed answer to an older one tells an old house.
            return fetched.NotKnown && (await Fetch(AboutMeKinds.Section(AboutMeKind.CallName))).Answer is not null ? Answer.NotAllowed : null;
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
        return await client.FetchAnySectionAsync(
            source.SourceAddress, token, source.LinkId, linkKey, section, contentTag: null, source.ThisMachineOnly, limit.Token);
    }

    private sealed class Answer(bool allowed, IReadOnlyList<LlmMaskValue> values)
    {
        internal static readonly Answer NotAllowed = new(false, []);

        internal bool Allowed { get; } = allowed;

        internal IReadOnlyList<LlmMaskValue> Values { get; } = values;
    }

    private sealed class Held(Guid link, IReadOnlyList<LlmMaskValue>? values, bool isMissed, DateTimeOffset read)
    {
        internal Guid Link { get; } = link;

        internal IReadOnlyList<LlmMaskValue>? Values { get; } = values;

        internal DateTimeOffset Read { get; } = read;

        internal IReadOnlyList<LlmMaskValue>? Result => Values ?? (isMissed ? null : []);
    }
}
