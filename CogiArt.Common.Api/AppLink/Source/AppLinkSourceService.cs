// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.AppLink.SameMachine;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using System.Buffers.Text;
using System.Data.Common;
using System.Text.Json;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.Core.Tokens;
using CogiArt.Common.Api.Retention;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>
/// The source side of a link: creates the one-time code, exchanges it for a token and a link key, answers section fetches sealed under
/// that key and revokes links. Nothing here ever writes the app's providers.
/// </summary>
/// <param name="repository">The connected apps</param>
/// <param name="reader">The app's providers</param>
/// <param name="upstream">Whether this app is itself linked</param>
/// <param name="protector">Protects the code secret and the link key at rest</param>
/// <param name="gate">Creates one code at a time, so one is waiting at most</param>
/// <param name="options">Address, name, token prefix and the plain-http switch</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives link ids and states, never a secret</param>
/// <param name="librarySections">The shared settings of the library's own areas</param>
/// <param name="sameMachine">Where a linked app on this computer leaves its proof</param>
/// <param name="profile">The app's profile; null when it shares none</param>
/// <param name="signInRight">Which link may use the sign-in; null when this app does not offer it</param>
/// <param name="aboutMe">The owner's details; null when this app keeps none</param>
/// <param name="appMarks">Which app each connection was made for; null when this app keeps no details</param>
/// <param name="retention">The conversation retention; null when this app does not keep it</param>
public sealed class AppLinkSourceService(
    IAppLinkClientRepository repository,
    ISharedAiProviderReader reader,
    IAppLinkUpstreamState upstream,
    AppLinkSecretProtector protector,
    AppLinkGate gate,
    IOptions<CogiArtCommonOptions> options,
    TimeProvider time,
    ILogger<AppLinkSourceService> logger,
    IEnumerable<IAppLinkSectionSource> librarySections,
    AppLinkSameMachineFolder sameMachine,
    ISharedProfileReader? profile = null,
    ISignInLinkRight? signInRight = null,
    IOwnerAboutMeReader? aboutMe = null,
    IAboutMeAppMarks? appMarks = null,
    IOwnerConversationRetentionStore? retention = null)
{
    // Not part of the offered list: a code never grants them by name, the right of the profile does.
    private readonly IReadOnlyList<IAppLinkSectionSource> aboutSections = aboutMe is null
        ? []
        : AboutMeKinds.All.Select(kind => (IAppLinkSectionSource)new AboutMeSectionSource(kind, aboutMe)).ToList();

    // Not part of the offered list either: every link gets it with the providers.
    private readonly IReadOnlyList<IAppLinkSectionSource> baseSections = retention is null
        ? []
        : [new ConversationRetentionSectionSource(retention)];

    private readonly IReadOnlyList<IAppLinkSectionSource> sections =
        [.. profile is null ? [] : new IAppLinkSectionSource[] { new ProfileSectionSource(profile) }, .. librarySections];

    /// <summary>
    /// Creates the one waiting code. It does not look at any session: the library's route does so for sessions of the library's Auth
    /// area, in the transaction that stores the code. An app with sessions of its own must close this window itself: a sign-out or a
    /// change of the sign-in that commits while the code is being created does not stop it, so the app has to check its session again
    /// in the transaction that stores the code (in its own <see cref="IAppLinkClientRepository"/>, which must let a code offered by
    /// root through: it has no session), and it has to delete the waiting codes when it ends its sessions.
    /// </summary>
    /// <param name="chosen">The rights the owner chose; null takes what a link gets without a choice</param>
    /// <param name="cancellationToken">Cancels</param>
    /// <param name="signIn">The sign-in right goes with the code; only with the own proof on</param>
    public async Task<(AppLinkCodeOutcome Outcome, AppLinkCodeCreated? Created)> CreateCodeAsync(
        IReadOnlyList<string?>? chosen, CancellationToken cancellationToken, bool signIn = false, string? appKind = null) =>
        (await CreateCodeWhileAsync(
            chosen, signIn,
            async store =>
            {
                await store();
                return true;
            },
            cancellationToken, appKind))!.Value;

    /// <summary>As <see cref="CreateCodeAsync"/>, with a condition on the write.</summary>
    /// <param name="chosen">The rights the owner chose; null takes what a link gets without a choice</param>
    /// <param name="signIn">The sign-in right goes with the code; only with the own proof on</param>
    /// <param name="guard">Runs the write it is given, or refuses with false and stores nothing</param>
    /// <param name="cancellationToken">Cancels</param>
    /// <returns>Null when the guard refused</returns>
    internal async Task<(AppLinkCodeOutcome Outcome, AppLinkCodeCreated? Created)?> CreateCodeWhileAsync(
        IReadOnlyList<string?>? chosen, bool signIn, Func<Func<Task>, Task<bool>> guard, CancellationToken cancellationToken,
        string? appKind = null)
    {
        var granted = AppLinkSections.Grant(chosen, sections.Select(source => source.Section));
        if (granted is null)
        {
            return (AppLinkCodeOutcome.UnknownSection, null);
        }

        if (await reader.IsLockedAsync(cancellationToken))
        {
            return (AppLinkCodeOutcome.SettingsLocked, null);
        }

        if (await upstream.IsLinkedAsync(cancellationToken))
        {
            return (AppLinkCodeOutcome.IsLinked, null);
        }

        var ownProof = options.Value.Auth.OwnProofPerAction;
        if (signIn && ownProof)
        {
            granted = AppLinkSections.WithSignIn(granted);
        }

        var now = Now();
        await PurgeAsync(now, cancellationToken);
        var code = AppLinkCode.Create(options.Value.AppLink.SourceAddress);
        var client = WaitingClient(code, now, granted);
        using (await gate.EnterAsync(cancellationToken))
        {
            if (!await guard(() => repository.ReplaceWaitingAsync(client, cancellationToken)))
            {
                return null;
            }
        }

        await MarkAsync(client.Id, appKind, cancellationToken);
        logger.LogInformation("A link code was created for link {LinkId}", client.Id);
        return (AppLinkCodeOutcome.Created, new AppLinkCodeCreated
        {
            Id = client.Id, Code = code.Format(), ExpiresUtc = client.CodeExpiresUtc!.Value,
            Rights = ownProof ? AppLinkSections.Entries(granted) : null,
            AboutMeApp = appMarks is null ? null : options.Value.AboutMe.AppNameOf(appKind),
        });
    }

    /// <summary>
    /// The code of a pairing root does on this machine: bound to one app name and to the origin the browser comes back to, with every
    /// section and the sign-in. No route calls it.
    /// </summary>
    /// <returns>The outcome and, when created, the code</returns>
    public async Task<(AppLinkPairingOfferOutcome Outcome, AppLinkCodeCreated? Created)> OfferPairingAsync(
        string appName, string returnOrigin, CancellationToken cancellationToken)
    {
        var name = TextSanitizer.CleanName(appName, AppLinkLimits.NameLength);
        if (name.Length == 0)
        {
            return (AppLinkPairingOfferOutcome.InvalidName, null);
        }

        var origin = AppLinkReturnOrigin.Normalize(returnOrigin, options.Value.Hosting.IsServer);
        var listener = AppLinkReturnOrigin.Listener(origin);
        if (origin is null || listener == AppLinkReturnOrigin.Listener(OriginOf(options.Value.AppLink.SourceAddress))
            || listener == AppLinkReturnOrigin.Listener(options.Value.Hosting.NormalizedPublicOrigin))
        {
            return (AppLinkPairingOfferOutcome.InvalidReturnOrigin, null);
        }

        if (await reader.IsLockedAsync(cancellationToken) || await upstream.IsLinkedAsync(cancellationToken))
        {
            return (AppLinkPairingOfferOutcome.Unavailable, null);
        }

        var now = Now();
        await PurgeAsync(now, cancellationToken);
        var code = AppLinkCode.Create(options.Value.AppLink.SourceAddress);
        var offered = sections.Select(source => source.Section).ToList();
        var client = WaitingClient(
            code, now, AppLinkSections.WithSignIn(AppLinkSections.Grant([AppLinkProtocol.AiProvidersSection, .. offered], offered)!));
        client.PairingAppName = name;
        client.ReturnOrigin = origin;
        client.PairedByRoot = true;
        using (await gate.EnterAsync(cancellationToken))
        {
            var others = await repository.ListAsync(cancellationToken);
            if (others.Any(other => other.State == AppLinkClientState.Active && AppLinkReturnOrigin.Listener(other.ReturnOrigin) == listener
                    && !string.Equals(other.PairingAppName, name, StringComparison.OrdinalIgnoreCase)))
            {
                return (AppLinkPairingOfferOutcome.ReturnOriginTaken, null);
            }

            await repository.ReplaceWaitingAsync(client, cancellationToken);
        }

        // From the command of this machine's administrator, before the code exists anywhere else.
        await MarkAsync(client.Id, options.Value.AboutMe.AppKindOfPairing(name), cancellationToken);
        logger.LogInformation("A pairing was offered for link {LinkId}", client.Id);
        return (AppLinkPairingOfferOutcome.Created, new AppLinkCodeCreated
        {
            Id = client.Id, Code = code.Format(), ExpiresUtc = client.CodeExpiresUtc!.Value,
            AboutMeApp = appMarks is null ? null : options.Value.AboutMe.AppNameOf(options.Value.AboutMe.AppKindOfPairing(name)),
        });
    }

    private static string? OriginOf(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) ? uri.GetLeftPart(UriPartial.Authority) : null;

    private AppLinkClient WaitingClient(AppLinkCode code, DateTime now, string granted) => new()
    {
        Id = Guid.NewGuid(),
        State = AppLinkClientState.Waiting,
        CodeHash = AppLinkCrypto.CodeHash(code.Secret),
        ProtectedCodeSecret = protector.Protect(code.Secret),
        CodeExpiresUtc = now + AppLinkLimits.CodeLifetime,
        AllowedSections = granted,
        CreatedUtc = now,
    };

    /// <returns>Null for every refusal (unknown, used or expired code, wrong proof, bad key), so a caller learns nothing</returns>
    public async Task<AppLinkExchangeOutcome?> ExchangeAsync(
        AppLinkExchangeRequest request, bool fromThisServer, CancellationToken cancellationToken)
    {
        var appName = TextSanitizer.CleanName(request.AppName, AppLinkLimits.NameLength);
        if (appName.Length == 0 || !Base64Url.IsValid(request.PublicKey) || !Base64Url.IsValid(request.Proof))
        {
            return null;
        }

        var now = Now();
        var client = await repository.FindWaitingAsync(request.CodeHash, now, cancellationToken);
        var secret = protector.Unprotect(client?.ProtectedCodeSecret);
        if (client is null || secret is null || (client.PairedByRoot && (!fromThisServer
                || !string.Equals(client.PairingAppName, appName, StringComparison.OrdinalIgnoreCase))))
        {
            return null;
        }

        var clientKey = Base64Url.DecodeFromChars(request.PublicKey);
        if (!AppLinkCrypto.VerifyExchangeProof(
                secret, request.CodeHash, request.AppName, clientKey, Base64Url.DecodeFromChars(request.Proof)))
        {
            return null;
        }

        // Only after the proof: whoever holds the code may learn that the origin differs.
        if (client.PairedByRoot && !string.Equals(
                AppLinkReturnOrigin.Normalize(request.ReturnOrigin), client.ReturnOrigin, StringComparison.Ordinal))
        {
            return new AppLinkExchangeOutcome(null, client.Id, appName);
        }

        using var keyPair = AppLinkCrypto.CreateKeyPair();
        var sourceKey = AppLinkCrypto.ExportPublicKey(keyPair);
        var linkKey = AppLinkCrypto.DeriveLinkKey(keyPair, clientKey, secret, clientKey, sourceKey);
        if (linkKey is null)
        {
            return null;
        }

        var token = KcTokenGenerator.Generate(options.Value.AppLink.TokenPrefix);
        if (!await repository.ActivateAsync(client.Id, appName, token.Hash, protector.Protect(linkKey), now, cancellationToken))
        {
            return null;
        }

        if (client.PairedByRoot)
        {
            await RevokeEarlierPairingsAsync(client, now, cancellationToken);
        }

        var answer = new AppLinkExchangeAnswer { LinkId = client.Id, Token = token.PlainKey, SourceName = options.Value.AppLink.SourceName };
        var sealedAnswer = AppLinkCrypto.Seal(
            AppLinkCrypto.ExchangeAnswerKey(linkKey), JsonSerializer.SerializeToUtf8Bytes(answer, AppLinkJson.Options),
            AppLinkCrypto.ExchangeAnswerData(request.CodeHash, clientKey, sourceKey));
        logger.LogInformation("An app connected on link {LinkId}", client.Id);
        return new AppLinkExchangeOutcome(
            new AppLinkExchangeResponse
            {
                PublicKey = Base64Url.EncodeToString(sourceKey),
                Nonce = Base64Url.EncodeToString(sealedAnswer.Nonce),
                Cipher = Base64Url.EncodeToString(sealedAnswer.Cipher),
                Tag = Base64Url.EncodeToString(sealedAnswer.Tag),
            },
            client.Id, appName);
    }

    // Pair again: the app holds one link, so no second token of an earlier one stays alive.
    private async Task RevokeEarlierPairingsAsync(AppLinkClient paired, DateTime now, CancellationToken cancellationToken)
    {
        foreach (var earlier in await repository.ListAsync(cancellationToken))
        {
            // A link the web page made knows the app by its label only.
            if (earlier.Id != paired.Id && earlier.State == AppLinkClientState.Active
                && string.Equals(earlier.PairingAppName ?? earlier.Label, paired.PairingAppName, StringComparison.OrdinalIgnoreCase))
            {
                await repository.RevokeAsync(earlier.Id, now, cancellationToken);
                await UnmarkAsync(earlier.Id, cancellationToken);
            }
        }
    }

    /// <summary>The sealed answer of the AI providers section for an authenticated link, active or revoked.</summary>
    /// <param name="linkId">The link of the presented token</param>
    /// <param name="requestNumber">The fresh number of this request</param>
    /// <param name="contentTag">The tag of the content the linked app holds, if any</param>
    /// <returns>No answer when the link is gone or its key cannot be opened</returns>
    public Task<AppLinkSealedResponse?> FetchAiProvidersAsync(
        Guid linkId, byte[] requestNumber, string? contentTag, string? sameMachineId, CancellationToken cancellationToken) =>
        AnswerAsync(
            linkId, AppLinkProtocol.AiProvidersSection, requestNumber,
            linkKey => ContentAnswerAsync(linkId, linkKey, contentTag, sameMachineId, cancellationToken),
            new AppLinkSectionAnswer { State = AppLinkAnswerStates.Revoked },
            allowed => AppLinkSections.Allows(allowed, AppLinkProtocol.AiProvidersSection)
                ? null
                : new AppLinkSectionAnswer { State = AppLinkAnswerStates.NotGranted },
            cancellationToken);

    /// <summary>
    /// The sealed answer of a section of shared settings, under the same rules as the providers. That this app does not offer the
    /// section, or that the link has no right to it, is sealed too, so that nothing between the two apps can claim it.
    /// </summary>
    /// <param name="linkId">The link of the presented token</param>
    /// <param name="section">The section</param>
    /// <param name="requestNumber">The fresh number of this request</param>
    /// <param name="contentTag">The tag of the content the linked app holds, if any</param>
    /// <param name="cancellationToken">Cancels</param>
    /// <returns>No answer when the link is gone or its key cannot be opened</returns>
    public async Task<AppLinkSealedResponse?> FetchSharedAsync(
        Guid linkId, string section, byte[] requestNumber, string? contentTag, CancellationToken cancellationToken)
    {
        if (section == AboutMeMaskSection.Name && aboutMe is not null)
        {
            return await FetchMaskingAsync(linkId, aboutMe, requestNumber, contentTag, cancellationToken);
        }

        var offered = sections.Concat(aboutSections).Concat(baseSections).FirstOrDefault(source => source.Section == section);
        var withheld = offered is AboutMeSectionSource detail
            && !options.Value.AboutMe.Receives(await AppKindOfAsync(linkId, cancellationToken), detail.Kind);
        return await AnswerAsync(
            linkId, section, requestNumber,
            linkKey => SharedAnswerAsync(offered!, linkKey, contentTag, cancellationToken),
            new AppLinkSharedAnswer { State = AppLinkAnswerStates.Revoked },
            allowed => offered is null
                ? new AppLinkSharedAnswer { State = AppLinkAnswerStates.NotOffered }
                : !withheld && AppLinkSections.Allows(allowed, AppLinkSections.RightOf(section))
                    ? null
                    : new AppLinkSharedAnswer { State = AppLinkAnswerStates.NotGranted },
            cancellationToken);
    }

    /// <summary>The values for replacing, of the kinds the owner confirmed at this link; neither a code nor a pairing ever brings that right.</summary>
    private async Task<AppLinkSealedResponse?> FetchMaskingAsync(
        Guid linkId, IOwnerAboutMeReader details, byte[] requestNumber, string? contentTag, CancellationToken cancellationToken)
    {
        var listed = options.Value.AboutMe.MaskKindsOf(await AppKindOfAsync(linkId, cancellationToken));
        IReadOnlyList<AboutMeKind> confirmed = [];
        return await AnswerAsync(
            linkId, AboutMeMaskSection.Name, requestNumber,
            linkKey => SharedAnswerAsync(new AboutMeMaskSection(confirmed, details), linkKey, contentTag, cancellationToken),
            new AppLinkSharedAnswer { State = AppLinkAnswerStates.Revoked },
            allowed =>
            {
                confirmed = AppLinkSections.MaskingOf(allowed, listed);
                return confirmed.Count > 0 ? null : new AppLinkSharedAnswer { State = AppLinkAnswerStates.NotGranted };
            },
            cancellationToken);
    }

    private async Task<string?> AppKindOfAsync(Guid linkId, CancellationToken cancellationToken) =>
        appMarks is null ? null : await appMarks.ReadAsync(linkId, cancellationToken);

    private Task UnmarkAsync(Guid linkId, CancellationToken cancellationToken) =>
        appMarks?.RemoveAsync(linkId, cancellationToken) ?? Task.CompletedTask;

    private async Task MarkAsync(Guid linkId, string? appKind, CancellationToken cancellationToken)
    {
        if (appMarks is not null && appKind is not null)
        {
            await appMarks.AddAsync(linkId, appKind, cancellationToken);
        }
    }

    /// <summary>
    /// The sealed list of the other apps the owner can open with the same sign-in: name, role for the icon and origin, nothing else.
    /// Only a link that would be in the list itself gets it: living, with the sign-in right and an origin a browser can come back to. A
    /// pairing root did always stored one; it counts by the same rule.
    /// </summary>
    /// <param name="linkId">The link of the presented token; it is not in the list</param>
    /// <param name="requestNumber">The fresh number of this request</param>
    /// <param name="cancellationToken">Cancels</param>
    /// <returns>No answer when the link is gone or its key cannot be opened</returns>
    public async Task<AppLinkSealedResponse?> FetchAppsAsync(Guid linkId, byte[] requestNumber, CancellationToken cancellationToken)
    {
        var granted = await repository.FindAsync(linkId, cancellationToken) is { } asking && await EntryOfAsync(asking, cancellationToken) is not null;
        return await AnswerAsync(
            linkId, AppLinkProtocol.AppsSection, requestNumber,
            async _ => new AppLinkSharedAnswer
            {
                State = AppLinkAnswerStates.Content,
                Content = JsonSerializer.SerializeToUtf8Bytes(await OtherAppsAsync(linkId, cancellationToken), AppLinkJson.Options),
            },
            new AppLinkSharedAnswer { State = AppLinkAnswerStates.Revoked },
            _ => signInRight is null
                ? new AppLinkSharedAnswer { State = AppLinkAnswerStates.NotOffered }
                : granted ? null : new AppLinkSharedAnswer { State = AppLinkAnswerStates.NotGranted },
            cancellationToken);
    }

    /// <summary>The same list for the source's own pages: every living link with the sign-in right and a clean origin.</summary>
    /// <param name="cancellationToken">Cancels</param>
    /// <returns>An empty list when this app does not offer the sign-in</returns>
    public Task<SignInAppList> ListAppsAsync(CancellationToken cancellationToken) =>
        signInRight is null ? Task.FromResult(SignInAppList.Empty) : OtherAppsAsync(linkId: null, cancellationToken);

    private async Task<SignInAppList> OtherAppsAsync(Guid? linkId, CancellationToken cancellationToken)
    {
        var apps = new List<SignInAppEntry>();
        foreach (var client in await repository.ListAsync(cancellationToken))
        {
            if (client.Id != linkId && await EntryOfAsync(client, cancellationToken) is { } app)
            {
                apps.Add(app);
            }
        }

        return new SignInAppList(apps.OrderBy(app => app.Name, StringComparer.Ordinal).Take(SignInAppRules.MaxApps).ToList());
    }

    /// <returns>The link as it is listed; null when it is not living, may not use the sign-in or has no clean origin</returns>
    private async Task<SignInAppEntry?> EntryOfAsync(AppLinkClient client, CancellationToken cancellationToken)
    {
        if (client.State != AppLinkClientState.Active || signInRight is null)
        {
            return null;
        }

        var loopbackHttp = !options.Value.Hosting.IsServer && SignInAppRules.AllowsLoopbackHttp(options.Value.AppLink.SourceAddress);
        var name = client.PairingAppName ?? client.Label;
        var role = options.Value.AppLink.AppRoles.TryGetValue(name, out var known) ? known : null;
        return SignInAppRules.Clean(name, role, client.ReturnOrigin, loopbackHttp) is { } app
            && await signInRight.IsGrantedAsync(client.Id, cancellationToken) ? app : null;
    }

    private async Task<AppLinkSealedResponse?> AnswerAsync<TAnswer>(
        Guid linkId, string section, byte[] requestNumber, Func<byte[], Task<TAnswer>> content, TAnswer revoked,
        Func<string, TAnswer?> refusal, CancellationToken cancellationToken)
        where TAnswer : class
    {
        var client = await repository.FindAsync(linkId, cancellationToken);
        var linkKey = protector.Unprotect(client?.ProtectedLinkKey);
        if (client is null || client.State == AppLinkClientState.Waiting)
        {
            return null;
        }

        if (linkKey is null)
        {
            WarnUndeliverable(client.Id);
            return null;
        }

        var answer = client.State == AppLinkClientState.Revoked
            ? revoked
            : refusal(client.AllowedSections) ?? await content(linkKey);
        await repository.TouchAsync(client.Id, Now(), cancellationToken);
        var sealedAnswer = AppLinkCrypto.Seal(
            AppLinkCrypto.SectionKey(linkKey, requestNumber), JsonSerializer.SerializeToUtf8Bytes(answer, AppLinkJson.Options),
            AppLinkCrypto.SectionData(client.Id, section, requestNumber));
        return AppLinkSealedResponse.From(sealedAnswer);
    }

    public async Task<AppLinkClientList> ListAsync(CancellationToken cancellationToken)
    {
        await PurgeAsync(Now(), cancellationToken);
        var clients = await repository.ListAsync(cancellationToken);
        var marks = appMarks is null ? null : await appMarks.ReadAllAsync(cancellationToken);
        return new AppLinkClientList(
            await reader.IsLockedAsync(cancellationToken),
            await upstream.IsLinkedAsync(cancellationToken),
            clients.Select(client => WithMasking(client, options.Value.AboutMe.MaskKindsOf(marks?.GetValueOrDefault(client.Id)), new AppLinkClientSummary(
                client.Id, client.Label, client.State, client.CreatedUtc, client.CodeExpiresUtc, client.LastUsedUtc, client.RevokedUtc, IsDeliverable(client),
                AppLinkSections.SharedOf(client.AllowedSections),
                options.Value.Auth.OwnProofPerAction && AppLinkSections.Allows(client.AllowedSections, AllowedSectionSignInRight.Section),
                AboutMeApp: options.Value.AboutMe.AppNameOf(marks?.GetValueOrDefault(client.Id)))))
                .ToList(),
            AppLinkSections.SharedAmong(sections.Select(source => source.Section)),
            OwnProof: options.Value.Auth.OwnProofPerAction);
    }

    /// <summary>Adds the shared settings to an existing link or takes them away; the linked app notices at its next fetch.</summary>
    /// <returns>Adding is refused like a new code while the settings are locked or this app is linked itself; taking away never is</returns>
    public async Task<AppLinkShareOutcome> SetSharedSettingsAsync(Guid id, bool share, CancellationToken cancellationToken)
    {
        if (share && await reader.IsLockedAsync(cancellationToken))
        {
            return AppLinkShareOutcome.SettingsLocked;
        }

        if (share && await upstream.IsLinkedAsync(cancellationToken))
        {
            return AppLinkShareOutcome.IsLinked;
        }

        var offered = sections.Select(source => source.Section).ToList();
        return await ChangeSectionsAsync(id, allowed => AppLinkSections.WithShared(allowed, offered, share), cancellationToken);
    }

    /// <summary>Lets an app get the details it is listed for, only to replace them; the linked app notices at its next fetch.</summary>
    /// <param name="id">The link</param>
    /// <param name="shown">The kinds the owner saw; refused unless they are the current ones, so nothing unseen is ever allowed</param>
    /// <param name="cancellationToken">Cancels</param>
    /// <returns>Not found for an app that is listed for none</returns>
    public async Task<AppLinkShareOutcome> AllowMaskingAsync(Guid id, IReadOnlyList<string?> shown, CancellationToken cancellationToken)
    {
        var kinds = options.Value.AboutMe.MaskKindsOf(await AppKindOfAsync(id, cancellationToken));
        return kinds.Count == 0 ? AppLinkShareOutcome.NotFound
            : !kinds.Select(AboutMeKinds.Key).ToHashSet(StringComparer.Ordinal).SetEquals(shown.OfType<string>()) ? AppLinkShareOutcome.KindsChanged
            : await ChangeSectionsAsync(id, allowed => AppLinkSections.WithMasking(allowed, kinds), cancellationToken);
    }

    /// <summary>Takes that away again; never refused for a link in use.</summary>
    public Task<AppLinkShareOutcome> StopMaskingAsync(Guid id, CancellationToken cancellationToken) =>
        ChangeSectionsAsync(id, allowed => AppLinkSections.WithMasking(allowed, []), cancellationToken);

    private static AppLinkClientSummary WithMasking(AppLinkClient client, IReadOnlyList<AboutMeKind> listed, AppLinkClientSummary summary)
    {
        if (listed.Count == 0)
        {
            return summary;
        }

        var confirmed = AppLinkSections.MaskingOf(client.AllowedSections, listed);
        return summary with
        {
            MaskKinds = listed.Select(AboutMeKinds.Key).ToList(),
            Masks = confirmed.Count > 0,
            UnconfirmedMaskKinds = confirmed.Count > 0 && confirmed.Count < listed.Count ? listed.Except(confirmed).Select(AboutMeKinds.Key).ToList() : null,
        };
    }

    private async Task<AppLinkShareOutcome> ChangeSectionsAsync(Guid id, Func<string, string> change, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= AppLinkLimits.SharedSettingsAttempts; attempt++)
        {
            var client = await repository.FindAsync(id, cancellationToken);
            if (client is null || client.State == AppLinkClientState.Revoked)
            {
                return AppLinkShareOutcome.NotFound;
            }

            var next = change(client.AllowedSections);
            if (await repository.ReplaceSectionsAsync(id, client.AllowedSections, next, cancellationToken))
            {
                logger.LogInformation("The rights of link {LinkId} were changed", id);
                return AppLinkShareOutcome.Done;
            }
        }

        return AppLinkShareOutcome.NotFound;
    }

    /// <summary>True while the app behind this entry is connected; false for a code nobody used yet and for one that was revoked.</summary>
    public async Task<bool> IsConnectedAsync(Guid id, CancellationToken cancellationToken) =>
        (await repository.FindAsync(id, cancellationToken))?.State == AppLinkClientState.Active;

    public async Task<bool> RevokeAsync(Guid id, CancellationToken cancellationToken)
    {
        var revoked = await repository.RevokeAsync(id, Now(), cancellationToken);
        if (revoked)
        {
            await UnmarkAsync(id, cancellationToken);
            logger.LogInformation("Link {LinkId} was disconnected", id);
            if (await repository.FindAsync(id, cancellationToken) is { } client && !IsDeliverable(client))
            {
                WarnUndeliverable(id);
            }
        }

        return revoked;
    }

    /// <summary>
    /// Takes one pairing offer back, by a command of root, when the app did not say that it is paired: an unused code goes, a link made
    /// with it ends. A link of the web page is left alone.
    /// </summary>
    /// <returns>False when there is no such offer any more</returns>
    public async Task<bool> WithdrawPairingAsync(Guid id, CancellationToken cancellationToken) =>
        await repository.FindAsync(id, cancellationToken) is { PairedByRoot: true } && await RevokeAsync(id, cancellationToken);

    /// <summary>Disconnects every app, by a command of root: for example after the house was restored from a backup.</summary>
    /// <returns>How many links were ended</returns>
    public async Task<int> RevokeAllAsync(CancellationToken cancellationToken)
    {
        // Without reading the rows: the command also runs on restored data of a version from before the pairing.
        var ended = await repository.RevokeAllAsync(Now(), cancellationToken);
        if (appMarks is not null)
        {
            try
            {
                await appMarks.RemoveAllAsync(cancellationToken);
            }
            catch (DbException)
            {
                // Restored data of a version without the marks has no table and no marks.
                logger.LogInformation("There are no marks of connections to remove");
            }
        }

        logger.LogInformation("{Count} links were disconnected", ended);
        return ended;
    }

    private bool IsDeliverable(AppLinkClient client) =>
        client.State == AppLinkClientState.Waiting || protector.Unprotect(client.ProtectedLinkKey) is not null;

    private void WarnUndeliverable(Guid linkId) =>
        logger.LogWarning(
            "The app of link {LinkId} cannot be told of a revocation: the link key cannot be opened. Change the provider keys it received",
            linkId);

    private async Task<AppLinkSectionAnswer> ContentAnswerAsync(
        Guid linkId, byte[] linkKey, string? heldTag, string? sameMachineId, CancellationToken cancellationToken)
    {
        var proof = sameMachineId is not null && sameMachine.Read(sameMachineId, linkId) is { } secret
            ? AppLinkSameMachineProof.Of(secret, linkId, sameMachineId)
            : null;
        // A link root paired answers only programs of this server, so services of this machine are reachable for it.
        var paired = (await repository.FindAsync(linkId, cancellationToken))?.PairedByRoot == true;
        var content = AppLinkTravelRule.Select(
            await reader.ReadAsync(cancellationToken), options.Value.Llm.AllowKeyOverPlainHttp,
            includeThisMachine: paired || proof is not null);
        var tag = Base64Url.EncodeToString(
            AppLinkCrypto.ContentTag(linkKey, JsonSerializer.SerializeToUtf8Bytes(content, AppLinkJson.Options)));
        return string.Equals(tag, heldTag, StringComparison.Ordinal)
            ? new AppLinkSectionAnswer { State = AppLinkAnswerStates.Unchanged, ContentTag = tag }
            : new AppLinkSectionAnswer
            {
                State = AppLinkAnswerStates.Content, ContentTag = tag, Content = content, SameMachineProof = proof,
            };
    }

    private static async Task<AppLinkSharedAnswer> SharedAnswerAsync(
        IAppLinkSectionSource source, byte[] linkKey, string? heldTag, CancellationToken cancellationToken)
    {
        var content = await source.ReadAsync(cancellationToken);
        if (content is null)
        {
            return new AppLinkSharedAnswer { State = AppLinkAnswerStates.Content };
        }

        var tag = Base64Url.EncodeToString(AppLinkCrypto.ContentTag(linkKey, content));
        return string.Equals(tag, heldTag, StringComparison.Ordinal)
            ? new AppLinkSharedAnswer { State = AppLinkAnswerStates.Unchanged, ContentTag = tag }
            : new AppLinkSharedAnswer { State = AppLinkAnswerStates.Content, ContentTag = tag, Content = content };
    }

    private Task PurgeAsync(DateTime now, CancellationToken cancellationToken) =>
        repository.PurgeAsync(now, now - AppLinkLimits.RevokedRetention, cancellationToken);

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
