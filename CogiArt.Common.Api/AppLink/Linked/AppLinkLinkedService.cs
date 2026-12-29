// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using System.Text.Json;
using CogiArt.Common.Api.AppLink.SameMachine;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Sync;
using CogiArt.Common.Api.Retention;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// The linked side: connect with a code, preview, apply ("use these"), check, adopt (keep chosen copies as own entries and remove
/// the link), disconnect. A copy is stored in one transaction and never
/// while a model update runs. Only a sealed <c>revoked</c> of a source something was taken over from deletes keys; every other failure keeps the copy and shows the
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
/// <param name="shared">The shared sections held</param>
/// <param name="sharedSync">Brings them up to date</param>
/// <param name="brake">Lets questions in quick succession reach the source once</param>
/// <param name="sharedContent">The content that counts while the link is active</param>
/// <param name="profiles">Remembers what the status says about the held profile</param>
/// <param name="adopter">Copies the shared sections into the own stores</param>
/// <param name="endpointPolicy">Says which model can take over as the default</param>
/// <param name="recorder">Writes the sign-in log, in an app with the Auth area</param>
/// <param name="notifier">Tells the owner, in an app that takes notices</param>
/// <param name="retention">Takes the source's conversation retention</param>
public sealed class AppLinkLinkedService(
    IAppLinkLinkedStore store,
    AppLinkSourceClient client,
    AppLinkPlanner planner,
    AppLinkSecretProtector protector,
    ILlmModelSyncGate syncGate,
    AppLinkGate gate,
    IOptions<CogiArtCommonOptions> options,
    TimeProvider time,
    ILogger<AppLinkLinkedService> logger,
    IAppLinkSharedSectionStore shared,
    AppLinkSharedSectionSync sharedSync,
    AppLinkRefreshBrake brake,
    IAppLinkSharedContent sharedContent,
    AppLinkProfileCache profiles,
    AppLinkSharedAdopter adopter,
    LlmEndpointPolicy endpointPolicy,
    LlmProviderRest rest,
    AppLinkSameMachineFolder sameMachine,
    ConversationRetention retention,
    SignInEventRecorder? recorder = null,
    OwnerSecurityNotifier? notifier = null)
{
    private const int DisconnectAttempts = 3;

    public async Task<AppLinkStatus> StatusAsync(CancellationToken cancellationToken)
    {
        var source = await store.ReadAsync(cancellationToken);
        if (source is null)
        {
            return new AppLinkStatus(
                AppLinkLinkState.None, null, null, null, null, AppLinkProblem.None, null, Resting: await RestingAsync(cancellationToken));
        }

        var sections = source.State == AppLinkLinkState.Active ? await shared.ListAsync(cancellationToken) : [];
        var profile = await ProfileSummaryAsync(sections, cancellationToken);
        return new AppLinkStatus(
            source.State, source.SourceName, source.SourceAddress, source.LastCheckUtc, source.LastSuccessUtc, source.Problem,
            ReadNotes(source.Notes),
            sections.Where(row => row.State == AppLinkSharedSectionState.NotGranted).Select(row => row.Section).Order().ToList(),
            profile?.Name,
            profile is { HasPicture: true } ? profile.Tag : null,
            await RestingAsync(cancellationToken));
    }

    /// <summary>The owner saw where a provider points now and lets it be used.</summary>
    /// <returns>False when it does not rest at that address</returns>
    public async Task<bool> ConfirmHostAsync(string providerId, string host, CancellationToken cancellationToken)
    {
        using var lease = await gate.EnterAsync(cancellationToken);
        return await rest.ConfirmAsync(providerId, host, (await store.LoadAsync(tracked: false, cancellationToken)).Providers, cancellationToken);
    }

    private async Task<IReadOnlyList<AppLinkRestingProvider>?> RestingAsync(CancellationToken cancellationToken)
    {
        // A provider that is switched off is not named; its note stays for the day it is switched on again.
        var switchedOn = (await store.LoadAsync(tracked: false, cancellationToken)).Providers.Where(provider => provider.IsEnabled);
        var resting = await rest.ListAsync(switchedOn, cancellationToken);
        return resting.Count > 0 ? resting : null;
    }

    /// <summary>The copy of the source's profile picture, or null.</summary>
    public async Task<byte[]?> PictureAsync(CancellationToken cancellationToken) =>
        (await ReadProfileAsync(cancellationToken))?.Picture;

    /// <remarks>It does not look at any session. The library's route does so for sessions of the library's Auth area, in the transaction
    /// that stores the link; an app with sessions of its own has to close that window itself.</remarks>
    public async Task<AppLinkOutcome> ConnectAsync(string codeText, CancellationToken cancellationToken) =>
        (await ConnectAsync(codeText, replace: false, cancellationToken)).Outcome;

    /// <param name="replace">Pair again: a working link is replaced, and only once the new code was accepted</param>
    internal async Task<AppLinkConnectResult> ConnectAsync(string codeText, bool replace, CancellationToken cancellationToken) =>
        (await ConnectWhileAsync(
            codeText, replace,
            async store =>
            {
                await store();
                return true;
            },
            cancellationToken))!;

    /// <summary>As <see cref="ConnectAsync(string, bool, CancellationToken)"/>, with a condition on the write.</summary>
    /// <param name="codeText">The code of the source</param>
    /// <param name="replace">Pair again, by root</param>
    /// <param name="guard">Runs the write it is given, or refuses with false and stores nothing</param>
    /// <param name="cancellationToken">Cancels</param>
    /// <returns>Null when the guard refused; the source is told, because the code is used up and it lists this app</returns>
    internal async Task<AppLinkConnectResult?> ConnectWhileAsync(
        string codeText, bool replace, Func<Func<Task>, Task<bool>> guard, CancellationToken cancellationToken)
    {
        var code = AppLinkCodeExchange.Read(codeText, options.Value.Hosting.IsServer);
        if (code is null)
        {
            return new AppLinkConnectResult(AppLinkOutcome.CodeNotValid);
        }

        using var lease = await gate.EnterAsync(cancellationToken);
        var existing = await store.OpenAsync(cancellationToken);
        if (!replace && existing is { State: AppLinkLinkState.Active } && CanOpenSecrets(existing))
        {
            return new AppLinkConnectResult(AppLinkOutcome.AlreadyConnected);
        }

        var exchanged = await AppLinkCodeExchange.RunAsync(client, code, options.Value, pairing: replace, cancellationToken);
        if (exchanged.Grant is not { } grant)
        {
            return new AppLinkConnectResult(
                AppLinkCodeExchange.OutcomeOf(exchanged.Problem), ReturnOriginDiffers: exchanged.ReturnOriginDiffers);
        }

        var source = existing ?? new AppLinkSource { Id = AppLinkSource.SingleId };
        try
        {
            var stored = await guard(async () =>
            {
                AppLinkSourceRow.Fill(source, grant, code, protector, Now(), pairedByRoot: replace);
                await shared.ClearAsync(cancellationToken);
                if (existing is null)
                {
                    store.Add(source);
                }

                await store.SaveAsync(cancellationToken);
            });
            if (!stored)
            {
                if (!await client.SignOffAsync(code.Address, grant.Token, thisMachineOnly: replace))
                {
                    logger.LogWarning(
                        "The refused link {LinkId} was not stored, and the source did not confirm its sign-off; it may still list this app",
                        grant.LinkId);
                }

                return null;
            }
        }
        catch (DbUpdateException exception) when (AppLinkRowConflict.Is(exception))
        {
            return new AppLinkConnectResult(AppLinkOutcome.Busy);
        }

        // Again after the save: a check of the earlier link may have stored a shared section in between.
        await shared.ClearAsync(cancellationToken);
        logger.LogInformation("Connected on link {LinkId}; waiting for the owner", source.LinkId);
        return new AppLinkConnectResult(AppLinkOutcome.Done, source.LinkId);
    }

    /// <summary>Fetches the content and tells what applying it would do. Nothing of it is stored.</summary>
    public Task<AppLinkPreviewResult> PreviewAsync(CancellationToken cancellationToken) =>
        UnlessRewrittenAsync(() => PreviewUnguardedAsync(cancellationToken), new AppLinkPreviewResult(AppLinkOutcome.Busy, null));

    private async Task<AppLinkPreviewResult> PreviewUnguardedAsync(CancellationToken cancellationToken)
    {
        using var lease = await gate.EnterAsync(cancellationToken);
        var source = await store.OpenAsync(cancellationToken);
        if (source is null || source.State is not (AppLinkLinkState.Preview or AppLinkLinkState.Active))
        {
            return new AppLinkPreviewResult(AppLinkOutcome.NotConnected, null);
        }

        var (answer, outcome, onSameMachine) = await AskAsync(source, contentTag: null, cancellationToken);
        if (answer?.Content is null)
        {
            return new AppLinkPreviewResult(outcome, null);
        }

        await store.SaveAsync(cancellationToken);
        var local = await store.LoadAsync(tracked: false, cancellationToken);
        var tag = AppLinkPreviewTag.Of(answer.ContentTag!, local, answer.Content);
        var noted = ReadNotes(source.Notes);
        var plan = planner.Plan(
            local, answer.Content, confirmedByOwner: true, noted?.DefaultDeclined, noted?.OwnDefault, onSameMachine,
            noted?.SourceHasShared() ?? false);
        return new AppLinkPreviewResult(
            AppLinkOutcome.Done, new AppLinkPreview(tag, source.SourceName, source.SourceAddress, plan.Notes));
    }

    /// <summary>"Use these": applies what the owner saw in the preview.</summary>
    /// <param name="previewedTag">The tag of the preview; the source's content and the own entries it replaces must be unchanged</param>
    public Task<AppLinkOutcome> ApplyAsync(string previewedTag, CancellationToken cancellationToken) =>
        UnlessRewrittenAsync(() => ApplyUnguardedAsync(previewedTag, cancellationToken), AppLinkOutcome.Busy);

    /// <summary>
    /// The first copy of a pairing by root. Nobody saw a preview, so an own provider is not replaced: it waits for the owner's consent
    /// on the card, as with a check that runs by itself.
    /// </summary>
    internal Task<AppLinkOutcome> ApplyWithoutConsentAsync(CancellationToken cancellationToken) =>
        UnlessRewrittenAsync(() => ApplyUnguardedAsync(previewedTag: null, cancellationToken), AppLinkOutcome.Busy);

    private async Task<AppLinkOutcome> ApplyUnguardedAsync(string? previewedTag, CancellationToken cancellationToken)
    {
        using var lease = await gate.EnterAsync(cancellationToken);
        var source = await store.OpenAsync(cancellationToken);
        if (source is null || source.State is not (AppLinkLinkState.Preview or AppLinkLinkState.Active))
        {
            return AppLinkOutcome.NotConnected;
        }

        var (answer, outcome, onSameMachine) = await AskAsync(source, contentTag: null, cancellationToken);
        if (answer?.Content is null)
        {
            return outcome;
        }

        using var sync = syncGate.TryEnter();
        if (sync is null)
        {
            return AppLinkOutcome.Busy;
        }

        var stored = await StoreCopyAsync(source, answer, onSameMachine, previewedTag, cancellationToken);
        if (stored == AppLinkOutcome.Done)
        {
            await CheckSharedAsync(cancellationToken);
        }

        return stored;
    }

    /// <summary>
    /// The owner's answer to the open question about the default model: the source's replaces the local one, or the local one stays
    /// and this offered model is not asked about again.
    /// </summary>
    /// <returns><see cref="AppLinkOutcome.PreviewOutdated"/> when this question is no longer open</returns>
    public Task<AppLinkOutcome> AnswerDefaultAsync(
        string modelId, string provider, string host, bool adopt, CancellationToken cancellationToken) =>
        UnlessRewrittenAsync(() => AnswerDefaultUnguardedAsync(modelId, provider, host, adopt, cancellationToken), AppLinkOutcome.Busy);

    private async Task<AppLinkOutcome> AnswerDefaultUnguardedAsync(
        string modelId, string provider, string host, bool adopt, CancellationToken cancellationToken)
    {
        using var lease = await gate.EnterAsync(cancellationToken);
        var source = await store.OpenAsync(cancellationToken);
        if (source is not { State: AppLinkLinkState.Active })
        {
            return AppLinkOutcome.NotConnected;
        }

        var notes = ReadNotes(source.Notes);
        if (notes?.DefaultQuestion is not { } question || question.ModelId != modelId || question.Provider != provider || question.Host != host)
        {
            return AppLinkOutcome.PreviewOutdated;
        }

        using var sync = syncGate.TryEnter();
        if (sync is null)
        {
            return AppLinkOutcome.Busy;
        }

        var local = await store.LoadAsync(tracked: true, cancellationToken);
        var model = adopt ? local.Models.FirstOrDefault(known => known.ModelId == modelId && known.IsEnabled) : null;
        if (adopt && model is null)
        {
            return AppLinkOutcome.PreviewOutdated;
        }

        notes.DefaultQuestion = null;
        notes.DefaultDeclined = adopt ? null : modelId;
        notes.DefaultNow = model?.ModelName;
        source.Notes = JsonSerializer.Serialize(notes, AppLinkJson.Options);
        await (model is null
            ? store.SaveAsync(cancellationToken)
            : store.SaveWithDefaultAsync(model, cancellationToken));
        return AppLinkOutcome.Done;
    }

    /// <summary>Asks the source once: applies changed content of an active link, learns a revocation, records the result.</summary>
    public async Task<AppLinkStatus> RefreshAsync(CancellationToken cancellationToken)
    {
        using (await gate.EnterAsync(cancellationToken))
        {
            var source = await store.OpenAsync(cancellationToken);
            if (source is { State: AppLinkLinkState.Preview or AppLinkLinkState.Active } && brake.TryPass())
            {
                // Rewritten meanwhile: nothing of this check is stored, the next one reads the new link.
                await UnlessRewrittenAsync(async () =>
                {
                    if (await CheckAsync(source, cancellationToken))
                    {
                        await CheckSharedAsync(cancellationToken);
                    }

                    return true;
                }, false);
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

            var local = await store.LoadAsync(tracked: true, cancellationToken);
            foreach (var provider in local.Providers)
            {
                provider.IsShared = false;
            }

            try
            {
                var tellSource = await RemoveLinkAsync(source, cancellationToken);
                var stillListed = await tellSource();
                logger.LogInformation("Disconnected from the source; the providers stay (source told: {Told})", !stillListed);
                return new AppLinkDisconnected(stillListed);
            }
            catch (DbUpdateConcurrencyException) when (attempt < DisconnectAttempts)
            {
            }
        }
    }

    /// <summary>
    /// "Adopt", for an app that takes over the source's place: the chosen copies become own entries, every other copy is deleted, the
    /// shared sections are copied into the own stores, and the link is removed and signed off. Only for an app without usable
    /// providers of its own.
    /// </summary>
    /// <param name="chosen">The copies to keep, each with the address the owner was shown</param>
    /// <returns><see cref="AppLinkOutcome.PreviewOutdated"/> when a chosen copy or its address is no longer as shown;
    /// <see cref="AppLinkOutcome.NothingChosen"/> when there are copies and none is chosen</returns>
    public async Task<AppLinkAdoption> AdoptAsync(IReadOnlyList<AppLinkAdoptedProvider> chosen, CancellationToken cancellationToken)
    {
        using var lease = await gate.EnterAsync(cancellationToken);
        if (await store.OpenAsync(cancellationToken) is not { State: AppLinkLinkState.Active })
        {
            return new AppLinkAdoption(AppLinkOutcome.NotConnected);
        }

        using var sync = syncGate.TryEnter();
        if (sync is null)
        {
            return new AppLinkAdoption(AppLinkOutcome.Busy);
        }

        var shown = await store.LoadAsync(tracked: false, cancellationToken);
        if (shown.Providers.Any(provider => !provider.IsShared
            && (!string.IsNullOrEmpty(provider.ProtectedApiKey) || provider is { IsEnabled: true, RequiresApiKey: false })))
        {
            return new AppLinkAdoption(AppLinkOutcome.OwnProviders);
        }

        if (!chosen.All(choice => shown.Providers.Any(provider => provider.IsShared && IsChoice(provider, choice))))
        {
            return new AppLinkAdoption(AppLinkOutcome.PreviewOutdated);
        }

        if (chosen.Count == 0 && shown.Providers.Any(provider => provider.IsShared))
        {
            return new AppLinkAdoption(AppLinkOutcome.NothingChosen);
        }

        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        await adopter.CopyAsync(cancellationToken);

        var source = await store.OpenAsync(cancellationToken);
        if (source is null)
        {
            return new AppLinkAdoption(AppLinkOutcome.NotConnected);
        }

        var local = await store.LoadAsync(tracked: true, cancellationToken);
        var dropped = local.Providers
            .Where(provider => provider.IsShared && !chosen.Any(choice => IsChoice(provider, choice)))
            .ToList();
        var kept = local.Providers.Except(dropped).ToList();
        foreach (var provider in kept)
        {
            provider.IsShared = false;
        }

        var droppedModels = local.Models.Where(model => dropped.Any(provider => Owns(provider, model))).ToList();
        if (droppedModels.Any(model => model.IsDefault)
            && local.Models.Except(droppedModels).FirstOrDefault(model =>
                kept.Any(provider => Owns(provider, model) && endpointPolicy.IsUsable(model, provider))) is { } successor)
        {
            successor.IsDefault = true;
        }

        store.Remove(dropped, droppedModels);

        Func<Task<bool>> tellSource;
        try
        {
            tellSource = await RemoveLinkAsync(source, cancellationToken);
            await rest.ForgetAsync(chosen.Select(choice => choice.ProviderId), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new AppLinkAdoption(AppLinkOutcome.Busy);
        }

        // The source is told only after the commit: no network call while the transaction is open.
        var stillListed = await tellSource();
        logger.LogInformation("Took over {Count} copies as own entries and removed the link (source told: {Told})", chosen.Count, !stillListed);
        return new AppLinkAdoption(AppLinkOutcome.Done, stillListed);
    }

    // Another process may write the link row between the read and the save; then nothing of this one is written.
    private static async Task<T> UnlessRewrittenAsync<T>(Func<Task<T>> action, T rewritten)
    {
        try
        {
            return await action();
        }
        catch (DbUpdateConcurrencyException)
        {
            return rewritten;
        }
    }

    private static bool Owns(LlmProviderSetting provider, LlmModelSetting model) =>
        string.Equals(provider.ProviderId, model.ProviderId, StringComparison.OrdinalIgnoreCase);

    private static bool IsChoice(LlmProviderSetting provider, AppLinkAdoptedProvider choice) =>
        string.Equals(provider.ProviderId, choice.ProviderId, StringComparison.OrdinalIgnoreCase)
        && string.Equals(provider.BaseUrl, choice.Address, StringComparison.Ordinal);

    /// <summary>Saves the tracked rows without the link and the shared copies.</summary>
    /// <returns>Tells the source; true when it could not be told and still lists this app</returns>
    private async Task<Func<Task<bool>>> RemoveLinkAsync(AppLinkSource source, CancellationToken cancellationToken)
    {
        var address = source.SourceAddress;
        var atSource = source.State is AppLinkLinkState.Preview or AppLinkLinkState.Active;
        var token = atSource ? protector.Unprotect(source.ProtectedToken) : null;
        var thisMachineOnly = source.ThisMachineOnly;
        store.Remove(source);
        await store.SaveWithoutSharedAsync(cancellationToken);
        return async () => atSource && (token is null || !await client.SignOffAsync(address, System.Text.Encoding.UTF8.GetString(token), thisMachineOnly));
    }

    /// <returns>False when the source could not be reached, so that nothing more is asked of it now</returns>
    private async Task<bool> CheckAsync(AppLinkSource source, CancellationToken cancellationToken)
    {
        var active = source.State == AppLinkLinkState.Active;
        var (answer, outcome, onSameMachine) = await AskAsync(source, active ? source.ContentTag : null, cancellationToken);
        if (answer is null)
        {
            return outcome != AppLinkOutcome.SourceUnreachable;
        }

        if (answer.State == AppLinkAnswerStates.Content && active)
        {
            using var sync = syncGate.TryEnter();
            if (sync is not null)
            {
                await StoreCopyAsync(source, answer, onSameMachine, previewedTag: null, cancellationToken);
                return true;
            }
        }

        await store.SaveAsync(cancellationToken);
        return true;
    }

    private async Task CheckSharedAsync(CancellationToken cancellationToken)
    {
        if (await store.OpenAsync(cancellationToken) is { State: AppLinkLinkState.Active } source)
        {
            await sharedSync.RunAsync(source, cancellationToken);
            await retention.RefreshAsync(cancellationToken);
        }
    }

    private async Task<SharedProfile?> ReadProfileAsync(CancellationToken cancellationToken) =>
        ProfileSectionConsumer.Read(await sharedContent.ReadAsync(AppLinkProtocol.ProfileSection, cancellationToken));

    private async Task<AppLinkProfileSummary?> ProfileSummaryAsync(
        IReadOnlyList<AppLinkSharedSection> sections, CancellationToken cancellationToken)
    {
        var tag = sections.FirstOrDefault(row =>
            row is { Section: AppLinkProtocol.ProfileSection, State: AppLinkSharedSectionState.Held })?.Tag;
        if (tag is null || profiles.Find(tag) is { } known)
        {
            return profiles.Find(tag);
        }

        if (await ReadProfileAsync(cancellationToken) is not { } profile)
        {
            return null;
        }

        var summary = new AppLinkProfileSummary(tag, profile.Name is { Length: > 0 } name ? name : null, profile.Picture is not null);
        profiles.Remember(summary);
        return summary;
    }

    private bool CanOpenSecrets(AppLinkSource source) =>
        protector.Unprotect(source.ProtectedToken) is not null && protector.Unprotect(source.ProtectedLinkKey) is not null;

    /// <summary>
    /// One fetch with its bookkeeping: a problem is recorded and stored at once, a sealed revocation wipes the shared keys. An answer is
    /// returned only for content or unchanged, with the check recorded on the tracked row but not yet stored.
    /// </summary>
    private async Task<(AppLinkSectionAnswer? Answer, AppLinkOutcome Outcome, bool SameMachine)> AskAsync(
        AppLinkSource source, string? contentTag, CancellationToken cancellationToken)
    {
        source.LastCheckUtc = Now();
        var token = protector.Unprotect(source.ProtectedToken);
        var linkKey = protector.Unprotect(source.ProtectedLinkKey);
        var result = token is null || linkKey is null
            ? new AppLinkFetchResult(null, AppLinkProblem.ReconnectNeeded)
            : await FetchAsync(source, System.Text.Encoding.UTF8.GetString(token), linkKey, contentTag, cancellationToken);
        if (result.Answer is null)
        {
            source.Problem = result.Problem;
            await store.SaveAsync(cancellationToken);
            logger.LogWarning("The check of the source failed ({Problem}); the copy is kept", result.Problem);
            return (null, result.Problem == AppLinkProblem.Unreachable
                ? AppLinkOutcome.SourceUnreachable
                : AppLinkOutcome.SourceAnswerNotValid, false);
        }

        if (result.Answer.State == AppLinkAnswerStates.Revoked)
        {
            return (null, await RevokeAsync(source, cancellationToken), false);
        }

        source.Problem = AppLinkProblem.None;
        if (result.Answer.State == AppLinkAnswerStates.Unchanged)
        {
            source.LastSuccessUtc = source.LastCheckUtc;
        }

        return (result.Answer, AppLinkOutcome.Done, result.SameMachine);
    }

    private async Task<AppLinkFetchResult> FetchAsync(
        AppLinkSource source, string token, byte[] linkKey, string? contentTag, CancellationToken cancellationToken)
    {
        using var challenge = AppLinkSameMachineRule.MayAsk(options.Value.Hosting.IsServer, source.SourceAddress)
            ? sameMachine.Create(options.Value.AppLink.AppName, source.LinkId)
            : null;
        var result = await client.FetchAsync(
            source.SourceAddress, token, source.LinkId, linkKey, contentTag, challenge?.Id, source.ThisMachineOnly, cancellationToken);
        var proven = challenge?.Accepts(source.LinkId, result.Answer?.SameMachineProof) ?? false;
        if (challenge is not null && !proven && result.Answer?.State == AppLinkAnswerStates.Content)
        {
            logger.LogInformation("The source gave no valid same-computer proof; its model services of this computer are not taken over");
        }

        return result with { SameMachine = proven };
    }

    private async Task<AppLinkOutcome> RevokeAsync(AppLinkSource source, CancellationToken cancellationToken)
    {
        using var sync = syncGate.TryEnter();
        if (sync is null)
        {
            return AppLinkOutcome.Busy;
        }

        var local = await store.LoadAsync(tracked: true, cancellationToken);
        // Read anew after the rows: another process may have taken a provider over since this check began.
        var tookOver = ReadNotes((await store.ReadAsync(cancellationToken))?.Notes)?.SourceHasShared() ?? false;
        var kept = new AppLinkNotes();
        foreach (var provider in local.Providers.Where(provider => provider.IsShared))
        {
            provider.IsShared = false;
            if (tookOver)
            {
                provider.ProtectedApiKey = null;
                provider.IsEnabled = false;
            }
            else if (provider.IsEnabled)
            {
                kept.KeptUntilShared.Add(provider.ProviderName);
            }
        }

        source.State = AppLinkLinkState.Revoked;
        source.ProtectedToken = null;
        source.ProtectedLinkKey = null;
        source.ContentTag = null;
        source.Notes = kept.KeptUntilShared.Count > 0 ? JsonSerializer.Serialize(kept, AppLinkJson.Options) : null;
        source.Problem = AppLinkProblem.None;
        try
        {
            await store.SaveWithoutSharedAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return AppLinkOutcome.Busy;
        }

        logger.LogWarning(
            "The source revoked the link; {Outcome}",
            tookOver ? "the shared keys were deleted" : "nothing was taken over from it, the earlier copies stay as own providers");
        return AppLinkOutcome.NotConnected;
    }

    /// <summary>
    /// Stores a copy in one transaction. Without a previewed tag the owner agreed to nothing: a check that runs by itself, or a pairing. A row the owner changed meanwhile
    /// refuses the whole copy: "use these" is then outdated, a check tries again the next time.
    /// </summary>
    private async Task<AppLinkOutcome> StoreCopyAsync(
        AppLinkSource source, AppLinkSectionAnswer answer, bool onSameMachine, string? previewedTag,
        CancellationToken cancellationToken)
    {
        var confirmedByOwner = previewedTag is not null;
        // On a link root attested, a new address was entered at the house with a proof there: it counts, and the notes still say it.
        var attested = source.SameServerLinkId == source.LinkId;
        onSameMachine |= attested;
        try
        {
            var local = await store.LoadAsync(tracked: true, cancellationToken);
            if (confirmedByOwner
                && !string.Equals(AppLinkPreviewTag.Of(answer.ContentTag!, local, answer.Content!), previewedTag, StringComparison.Ordinal))
            {
                return AppLinkOutcome.PreviewOutdated;
            }

            var noted = ReadNotes(source.Notes);
            // A preset nobody has used yet counts as new: its address was never seen by the owner.
            var before = local.Providers
                .Where(provider => provider.IsShared || !string.IsNullOrEmpty(provider.ProtectedApiKey) || provider is { IsEnabled: true, RequiresApiKey: false })
                .ToDictionary(provider => provider.ProviderId, provider => provider.BaseUrl, StringComparer.OrdinalIgnoreCase);
            var plan = planner.Plan(
                local, answer.Content!, confirmedByOwner, noted?.DefaultDeclined, noted?.OwnDefault, onSameMachine,
                noted?.SourceHasShared() ?? false);
            store.Add(plan.NewProviders, plan.NewModels);
            var movedProviders = plan.Notes.AddressChanges.Select(change => change.ProviderName).ToList();
            KeepAddressChanges(plan.Notes, ReadNotes(source.Notes));
            source.State = AppLinkLinkState.Active;
            source.LastSuccessUtc = source.LastCheckUtc;
            // Without the tag the next check gets the content again, so a refused address of this computer is taken up once proven.
            var refusedHere = !onSameMachine
                && answer.Content!.Providers.Any(provider => AppLinkHostRule.IsThisMachine(provider.BaseUrl));
            source.ContentTag = refusedHere ? null : answer.ContentTag;
            source.Notes = JsonSerializer.Serialize(plan.Notes, AppLinkJson.Options);
            // One transaction: a moved address is never stored without the note that the provider rests.
            await using var transaction = await store.BeginTransactionAsync(cancellationToken);
            await (plan.NewDefault is { } newDefault
                ? store.SaveWithDefaultAsync(newDefault, cancellationToken)
                : store.SaveAsync(cancellationToken));
            // Earlier copies that merely stay are not taken over: one that rests goes on resting.
            var shared = plan.Notes.KeptUntilShared.Count > 0
                ? []
                : local.Providers.Concat(plan.NewProviders).Where(provider => provider.IsShared);
            await (confirmedByOwner || attested
                ? rest.ForgetAsync(shared.Select(provider => provider.ProviderId), cancellationToken)
                : rest.RecordAsync(before, shared, cancellationToken));
            await transaction.CommitAsync(cancellationToken);
            await TellMovedAddressesAsync(movedProviders);
            logger.LogInformation("The source's providers were taken over");
            return AppLinkOutcome.Done;
        }
        catch (DbUpdateConcurrencyException)
        {
            logger.LogInformation("The copy was not stored: an entry changed meanwhile");
            return AppLinkOutcome.PreviewOutdated;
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

    // Written without a request: the change comes from the house, not from a device.
    private async Task TellMovedAddressesAsync(IReadOnlyList<string> providers)
    {
        if (recorder is not null)
        {
            foreach (var _ in providers)
            {
                await recorder.RecordAsync(
                    SignInEventKind.AiAddressChanged, SignInEventOutcome.Succeeded, null,
                    new SignInDevice(default, default, null), null);
            }
        }

        if (notifier is not null)
        {
            await notifier.TellEachAsync(OwnerSecurityNoticeKind.AiAddressChanged, providers);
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
