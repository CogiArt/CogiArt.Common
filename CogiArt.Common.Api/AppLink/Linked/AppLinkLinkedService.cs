// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.Llm.Sync;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// The linked side: connect with a code, preview, apply ("use these"), check, disconnect. A copy is stored in one transaction and never
/// while a model update runs. Only a sealed <c>revoked</c> of the source deletes keys; every other failure keeps the copy and shows the
/// problem.
/// </summary>
/// <param name="store">The link row and the provider rows</param>
/// <param name="client">Talks to the source</param>
/// <param name="planner">The rules of a copy</param>
/// <param name="protector">Protects token and link key</param>
/// <param name="syncGate">The gate of the model update</param>
/// <param name="gate">Lets one link operation run at a time</param>
/// <param name="options">This app's name</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives states and failure kinds, never a secret</param>
public sealed class AppLinkLinkedService(
    IAppLinkLinkedStore store,
    AppLinkSourceClient client,
    AppLinkPlanner planner,
    AppLinkSecretProtector protector,
    ILlmModelSyncGate syncGate,
    AppLinkGate gate,
    IOptions<CogiArtCommonOptions> options,
    TimeProvider time,
    ILogger<AppLinkLinkedService> logger)
{
    private const int DisconnectAttempts = 3;

    public async Task<AppLinkStatus> StatusAsync(CancellationToken cancellationToken)
    {
        var source = await store.ReadAsync(cancellationToken);
        return source is null
            ? new AppLinkStatus(AppLinkLinkState.None, null, null, null, null, AppLinkProblem.None, null)
            : new AppLinkStatus(
                source.State, source.SourceName, source.SourceAddress, source.LastCheckUtc, source.LastSuccessUtc, source.Problem,
                ReadNotes(source.Notes), PictureStateOf(source), source.Picture is null ? null : source.PictureTag);
    }

    /// <summary>The copy of the source's profile picture, or null.</summary>
    public async Task<byte[]?> PictureAsync(CancellationToken cancellationToken) =>
        (await store.ReadAsync(cancellationToken))?.Picture;

    public async Task<AppLinkOutcome> ConnectAsync(string codeText, CancellationToken cancellationToken)
    {
        var code = AppLinkCode.Parse(codeText);
        if (code is null)
        {
            return AppLinkOutcome.CodeNotValid;
        }

        using var lease = await gate.EnterAsync(cancellationToken);
        var existing = await store.OpenAsync(cancellationToken);
        if (existing is { State: AppLinkLinkState.Active } && CanOpenSecrets(existing))
        {
            return AppLinkOutcome.AlreadyConnected;
        }

        var appName = TextSanitizer.CleanName(options.Value.AppLink.AppName, AppLinkLimits.NameLength);
        var (grant, problem) = await client.ExchangeAsync(code, appName, cancellationToken);
        if (grant is null)
        {
            return problem switch
            {
                AppLinkProblem.Refused => AppLinkOutcome.CodeRefused,
                AppLinkProblem.Unreachable => AppLinkOutcome.SourceUnreachable,
                _ => AppLinkOutcome.SourceAnswerNotValid,
            };
        }

        var source = existing ?? new AppLinkSource { Id = AppLinkSource.SingleId };
        source.LinkId = grant.LinkId;
        source.SourceAddress = code.Address;
        source.SourceName = TextSanitizer.CleanName(grant.SourceName, AppLinkLimits.NameLength);
        source.ProtectedToken = protector.Protect(System.Text.Encoding.UTF8.GetBytes(grant.Token));
        source.ProtectedLinkKey = protector.Protect(grant.LinkKey);
        source.State = AppLinkLinkState.Preview;
        source.LastCheckUtc = Now();
        source.LastSuccessUtc = null;
        source.Problem = AppLinkProblem.None;
        source.ContentTag = null;
        source.Notes = null;
        ForgetPicture(source);
        if (existing is null)
        {
            store.Add(source);
        }

        await store.SaveAsync(cancellationToken);
        logger.LogInformation("Connected on link {LinkId}; waiting for the owner", source.LinkId);
        return AppLinkOutcome.Done;
    }

    /// <summary>Fetches the content and tells what applying it would do. Nothing of it is stored.</summary>
    public async Task<AppLinkPreviewResult> PreviewAsync(CancellationToken cancellationToken)
    {
        using var lease = await gate.EnterAsync(cancellationToken);
        var source = await store.OpenAsync(cancellationToken);
        if (source is null || source.State is not (AppLinkLinkState.Preview or AppLinkLinkState.Active))
        {
            return new AppLinkPreviewResult(AppLinkOutcome.NotConnected, null);
        }

        var (answer, outcome) = await AskAsync(source, contentTag: null, cancellationToken);
        if (answer?.Content is null)
        {
            return new AppLinkPreviewResult(outcome, null);
        }

        await store.SaveAsync(cancellationToken);
        var local = await store.LoadAsync(tracked: false, cancellationToken);
        var tag = AppLinkPreviewTag.Of(answer.ContentTag!, local, answer.Content);
        var plan = planner.Plan(local, answer.Content, source.State == AppLinkLinkState.Preview, confirmedByOwner: true);
        return new AppLinkPreviewResult(
            AppLinkOutcome.Done, new AppLinkPreview(tag, source.SourceName, source.SourceAddress, plan.Notes));
    }

    /// <summary>"Use these": applies what the owner saw in the preview.</summary>
    /// <param name="previewedTag">The tag of the preview; the source's content and the own entries it replaces must be unchanged</param>
    public async Task<AppLinkOutcome> ApplyAsync(string previewedTag, CancellationToken cancellationToken)
    {
        using var lease = await gate.EnterAsync(cancellationToken);
        var source = await store.OpenAsync(cancellationToken);
        if (source is null || source.State is not (AppLinkLinkState.Preview or AppLinkLinkState.Active))
        {
            return AppLinkOutcome.NotConnected;
        }

        var (answer, outcome) = await AskAsync(source, contentTag: null, cancellationToken);
        if (answer?.Content is null)
        {
            return outcome;
        }

        using var sync = syncGate.TryEnter();
        if (sync is null)
        {
            return AppLinkOutcome.Busy;
        }

        var stored = await StoreCopyAsync(source, answer, previewedTag, cancellationToken);
        if (stored == AppLinkOutcome.Done)
        {
            await CheckPictureAsync(cancellationToken);
        }

        return stored;
    }

    /// <summary>Asks the source once: applies changed content of an active link, learns a revocation, records the result.</summary>
    public async Task<AppLinkStatus> RefreshAsync(CancellationToken cancellationToken)
    {
        using (await gate.EnterAsync(cancellationToken))
        {
            var source = await store.OpenAsync(cancellationToken);
            if (source is { State: AppLinkLinkState.Preview or AppLinkLinkState.Active })
            {
                await CheckAsync(source, cancellationToken);
                await CheckPictureAsync(cancellationToken);
            }
        }

        return await StatusAsync(cancellationToken);
    }

    /// <summary>
    /// Removes the link; the providers stay and are this app's own from now on. The source is told afterwards, as well as it can be:
    /// the link is removed here whether or not it answers.
    /// </summary>
    /// <returns>Null when there is no link</returns>
    public async Task<AppLinkDisconnected?> DisconnectAsync(CancellationToken cancellationToken)
    {
        using var lease = await gate.EnterAsync(cancellationToken);
        for (var attempt = 1; ; attempt++)
        {
            var source = await store.OpenAsync(cancellationToken);
            if (source is null)
            {
                return null;
            }

            var address = source.SourceAddress;
            var atSource = source.State is AppLinkLinkState.Preview or AppLinkLinkState.Active;
            var token = atSource ? protector.Unprotect(source.ProtectedToken) : null;
            var local = await store.LoadAsync(tracked: true, cancellationToken);
            foreach (var provider in local.Providers)
            {
                provider.IsShared = false;
            }

            store.Remove(source);
            try
            {
                await store.SaveAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException) when (attempt < DisconnectAttempts)
            {
                continue;
            }

            var stillListed = atSource
                && (token is null || !await client.SignOffAsync(address, System.Text.Encoding.UTF8.GetString(token)));
            logger.LogInformation("Disconnected from the source; the providers stay (source told: {Told})", !stillListed);
            return new AppLinkDisconnected(stillListed);
        }
    }

    private async Task CheckAsync(AppLinkSource source, CancellationToken cancellationToken)
    {
        var active = source.State == AppLinkLinkState.Active;
        var (answer, _) = await AskAsync(source, active ? source.ContentTag : null, cancellationToken);
        if (answer is null)
        {
            return;
        }

        if (answer.State == AppLinkAnswerStates.Content && active)
        {
            using var sync = syncGate.TryEnter();
            if (sync is not null)
            {
                await StoreCopyAsync(source, answer, previewedTag: null, cancellationToken);
                return;
            }
        }

        await store.SaveAsync(cancellationToken);
    }

    /// <summary>
    /// Brings the picture of an active link up to date. It never records a problem: a source that cannot be asked leaves the copy.
    /// </summary>
    private async Task CheckPictureAsync(CancellationToken cancellationToken)
    {
        var source = await store.OpenAsync(cancellationToken);
        if (source is not { State: AppLinkLinkState.Active }
            || protector.Unprotect(source.ProtectedToken) is not { } token
            || protector.Unprotect(source.ProtectedLinkKey) is not { } linkKey)
        {
            return;
        }

        var fetched = await client.FetchPictureAsync(
            source.SourceAddress, System.Text.Encoding.UTF8.GetString(token), source.LinkId, linkKey,
            source.Picture is null ? null : source.PictureTag, cancellationToken);
        if (fetched.NotGranted || fetched.NotOffered)
        {
            ForgetPicture(source);
            source.PictureNeedsReconnect = fetched.NotGranted;
        }
        else if (fetched.Answer is { State: AppLinkAnswerStates.Content } answer)
        {
            ForgetPicture(source);
            if (answer.Picture is { } content && SharedPictureRules.IsAcceptable(content) && answer.ContentTag is { Length: <= AppLinkLimits.HashLength })
            {
                source.Picture = content;
                source.PictureTag = answer.ContentTag;
            }
        }
        else
        {
            return;
        }

        try
        {
            await store.SaveAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            logger.LogWarning("The source's picture could not be stored ({ExceptionType})", exception.GetType().Name);
        }
    }

    private static void ForgetPicture(AppLinkSource source)
    {
        source.Picture = null;
        source.PictureTag = null;
        source.PictureNeedsReconnect = false;
    }

    private static AppLinkPictureState PictureStateOf(AppLinkSource source) =>
        source.PictureNeedsReconnect ? AppLinkPictureState.ReconnectNeeded
        : source.Picture is null ? AppLinkPictureState.None
        : AppLinkPictureState.Present;

    private bool CanOpenSecrets(AppLinkSource source) =>
        protector.Unprotect(source.ProtectedToken) is not null && protector.Unprotect(source.ProtectedLinkKey) is not null;

    /// <summary>
    /// One fetch with its bookkeeping: a problem is recorded and stored at once, a sealed revocation wipes the shared keys. An answer is
    /// returned only for content or unchanged, with the check recorded on the tracked row but not yet stored.
    /// </summary>
    private async Task<(AppLinkSectionAnswer? Answer, AppLinkOutcome Outcome)> AskAsync(
        AppLinkSource source, string? contentTag, CancellationToken cancellationToken)
    {
        source.LastCheckUtc = Now();
        var token = protector.Unprotect(source.ProtectedToken);
        var linkKey = protector.Unprotect(source.ProtectedLinkKey);
        var result = token is null || linkKey is null
            ? new AppLinkFetchResult(null, AppLinkProblem.ReconnectNeeded)
            : await client.FetchAsync(
                source.SourceAddress, System.Text.Encoding.UTF8.GetString(token), source.LinkId, linkKey, contentTag, cancellationToken);
        if (result.Answer is null)
        {
            source.Problem = result.Problem;
            await store.SaveAsync(cancellationToken);
            logger.LogWarning("The check of the source failed ({Problem}); the copy is kept", result.Problem);
            return (null, result.Problem == AppLinkProblem.Unreachable
                ? AppLinkOutcome.SourceUnreachable
                : AppLinkOutcome.SourceAnswerNotValid);
        }

        if (result.Answer.State == AppLinkAnswerStates.Revoked)
        {
            return (null, await RevokeAsync(source, cancellationToken));
        }

        source.Problem = AppLinkProblem.None;
        if (result.Answer.State == AppLinkAnswerStates.Unchanged)
        {
            source.LastSuccessUtc = source.LastCheckUtc;
        }

        return (result.Answer, AppLinkOutcome.Done);
    }

    private async Task<AppLinkOutcome> RevokeAsync(AppLinkSource source, CancellationToken cancellationToken)
    {
        using var sync = syncGate.TryEnter();
        if (sync is null)
        {
            return AppLinkOutcome.Busy;
        }

        var local = await store.LoadAsync(tracked: true, cancellationToken);
        foreach (var provider in local.Providers.Where(provider => provider.IsShared))
        {
            provider.ProtectedApiKey = null;
            provider.IsEnabled = false;
            provider.IsShared = false;
        }

        source.State = AppLinkLinkState.Revoked;
        source.ProtectedToken = null;
        source.ProtectedLinkKey = null;
        source.ContentTag = null;
        source.Notes = null;
        ForgetPicture(source);
        source.Problem = AppLinkProblem.None;
        try
        {
            await store.SaveAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return AppLinkOutcome.Busy;
        }

        logger.LogWarning("The source revoked the link; the shared keys were deleted");
        return AppLinkOutcome.NotConnected;
    }

    /// <summary>
    /// Stores a copy in one transaction. Without a previewed tag it is a check that runs by itself. A row the owner changed meanwhile
    /// refuses the whole copy: "use these" is then outdated, a check tries again the next time.
    /// </summary>
    private async Task<AppLinkOutcome> StoreCopyAsync(
        AppLinkSource source, AppLinkSectionAnswer answer, string? previewedTag, CancellationToken cancellationToken)
    {
        var confirmedByOwner = previewedTag is not null;
        var takeDefault = source.State == AppLinkLinkState.Preview;
        try
        {
            var local = await store.LoadAsync(tracked: true, cancellationToken);
            if (confirmedByOwner
                && !string.Equals(AppLinkPreviewTag.Of(answer.ContentTag!, local, answer.Content!), previewedTag, StringComparison.Ordinal))
            {
                return AppLinkOutcome.PreviewOutdated;
            }

            var plan = planner.Plan(local, answer.Content!, takeDefault, confirmedByOwner);
            store.Add(plan.NewProviders, plan.NewModels);
            KeepAddressChanges(plan.Notes, ReadNotes(source.Notes));
            source.State = AppLinkLinkState.Active;
            source.LastSuccessUtc = source.LastCheckUtc;
            source.ContentTag = answer.ContentTag;
            source.Notes = JsonSerializer.Serialize(plan.Notes, AppLinkJson.Options);
            await store.SaveAsync(cancellationToken);
            logger.LogInformation("The source's providers were taken over");
            return AppLinkOutcome.Done;
        }
        catch (DbUpdateConcurrencyException)
        {
            logger.LogInformation("The copy was not stored: an entry changed meanwhile");
            return confirmedByOwner ? AppLinkOutcome.PreviewOutdated : AppLinkOutcome.Done;
        }
        catch (DbUpdateException exception)
        {
            logger.LogWarning("The source's providers could not be stored ({ExceptionType})", exception.GetType().Name);
            var reopened = await store.OpenAsync(cancellationToken);
            if (reopened is not null)
            {
                reopened.Problem = AppLinkProblem.ApplyFailed;
                await store.SaveAsync(cancellationToken);
            }

            return AppLinkOutcome.ApplyFailed;
        }
    }

    private static void KeepAddressChanges(AppLinkNotes notes, AppLinkNotes? earlier)
    {
        notes.AddressChanges.AddRange(earlier?.AddressChanges ?? []);
        if (notes.AddressChanges.Count > AppLinkNotes.KeptAddressChanges)
        {
            notes.AddressChanges.RemoveRange(
                AppLinkNotes.KeptAddressChanges, notes.AddressChanges.Count - AppLinkNotes.KeptAddressChanges);
        }
    }

    private static AppLinkNotes? ReadNotes(string? notes) =>
        notes is null ? null : JsonSerializer.Deserialize<AppLinkNotes>(notes, AppLinkJson.Options);

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
