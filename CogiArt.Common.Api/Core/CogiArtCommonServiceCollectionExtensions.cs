// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Confirm;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.LocalApps;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core.Outbound;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.LlmSpeech;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.OwnerNotices;
using CogiArt.Common.Api.Preferences;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Profile;
using CogiArt.Common.Api.Retention;
using CogiArt.Common.Api.AppLink.Sections;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using CogiArt.Common.Api.Devices;

namespace CogiArt.Common.Api.Core;

/// <summary>
/// Registers the library's services over the app's own database context. The ports (<see cref="ICurrentOwnerId"/>,
/// <see cref="IUiLanguageChangedHook"/>, <see cref="TimeProvider"/> and those of the LLM and the speech area) get defaults only when the
/// app registered none, so an app may register its own before this call. The LLM area is registered only when the app switches it on
/// with <see cref="KcLlmOptions.Enabled"/> in this call's callback (the callback runs once more on a probe instance at registration, so
/// the switch must be set there, not in a later <c>Configure</c>; the start fails when the two disagree). Only then does the speech area
/// use the LLM area's correction model (the task <c>speech-correction</c> or the default model, unmasked) and the stored provider keys
/// when the app registered no correction model or cloud source of its own; without it the speech area keeps its own defaults (no
/// correction, no cloud model) and needs neither Data Protection, nor a secret purpose, nor the LLM tables. The speech address, the
/// LLM tasks and (with the LLM area) the secret purpose are checked when the app starts. The library never configures Data
/// Protection: the app calls <c>AddDataProtection</c> (application name, key ring) and the default <see cref="ISecretProtector"/> only
/// consumes its <c>IDataProtectionProvider</c>. The speech area is on by default; an app without speech switches it off with
/// <see cref="KcSpeechOptions.Enabled"/> in the same callback (same rule as the LLM switch): then nothing of it is registered, its
/// address is not checked and the bridge to the LLM area is left out too. With <see cref="KcSpeechOptions.RequireAppCorrectionResolver"/>
/// or <see cref="KcSpeechOptions.RequireAppCloudSpeechProviderSource"/> the start fails while the active (last) registration of that
/// port is the library's own default; a factory registration counts as the app's. At host start
/// <see cref="CogiArtCommonModelCheckService{TContext}"/> compares the app's EF model with the two switches (speech tables exactly when
/// speech is on, LLM tables exactly when the LLM area is on, the MCP token table exactly when <see cref="KcMcpOptions.Enabled"/> is
/// on; the MCP area follows the same callback rule) and stops the start on a mismatch; only the model is read. With the MCP area on and
/// the library's default <see cref="ICurrentOwnerId"/> the start fails unless the app confirms one owner (<see cref="KcMcpOptions.SingleOwner"/>; the Auth area, which has exactly one owner, confirms it). The hosting mode
/// (<see cref="KcHostingOptions.Mode"/>) follows the same callback rule; see <see cref="HostingServiceCollectionExtensions"/>. So does the
/// Auth area (<see cref="KcAuthOptions.Enabled"/>, its tables exactly when on), and the Devices area (<see cref="KcDevicesOptions.Enabled"/>,
/// only together with Auth, its tables exactly when on), and the McpClient area (<see cref="KcMcpClientOptions.Enabled"/>, only together
/// with Auth, its tables exactly when on). The AppLink source (<c>AppLink.SourceEnabled</c>) needs neither Auth nor LLM, only the
/// app's <see cref="ISharedAiProviderReader"/>, and follows the same callback rule; so does the linked side (<c>AppLink.LinkedEnabled</c>),
/// which needs the LLM area.
/// </summary>
public static class CogiArtCommonServiceCollectionExtensions
{
    public static IServiceCollection AddCogiArtCommon<TContext>(this IServiceCollection services, Action<CogiArtCommonOptions>? configure = null)
        where TContext : DbContext
    {
        var probe = new CogiArtCommonOptions();
        configure?.Invoke(probe);
        var llmEnabled = probe.Llm.Enabled;
        var countDailyUsage = probe.Llm.CountDailyUsage;
        var speechEnabled = probe.Speech.Enabled;
        var speechSettingsOnly = probe.Speech.SettingsOnly;
        var mcpEnabled = probe.Mcp.Enabled;
        var authEnabled = probe.Auth.Enabled;
        var devicesEnabled = probe.Devices.Enabled;
        var mcpClientEnabled = probe.McpClient.Enabled;
        var hostingMode = probe.Hosting.Mode;
        var appLinkSourceEnabled = probe.AppLink.SourceEnabled;
        var appLinkLinkedEnabled = probe.AppLink.LinkedEnabled;
        var signInOnlyEnabled = probe.AppLink.SignInOnlyEnabled;
        var profileEnabled = probe.Profile.Enabled;
        var aboutMeEnabled = probe.AboutMe.Enabled;
        var ownerNoticesEnabled = probe.OwnerNotices.Enabled;
        var retentionEnabled = probe.ConversationRetention.Enabled;

        var options = services.AddOptions<CogiArtCommonOptions>();
        if (configure is not null)
        {
            options.Configure(configure);
        }

        options.Validate(value => !value.Speech.Enabled || value.Speech.NormalizedLocalSttUrl is not null, KcSpeechOptions.InvalidAddressMessage)
            .Validate(value => !value.Speech.Enabled || value.Speech.IsKeyTransportAllowed(), KcSpeechOptions.KeyOverPlainHttpMessage)
            .Validate(value => value.Speech.Enabled == speechEnabled, KcSpeechOptions.EnabledOutsideCallbackMessage)
            .Validate(
                value => !value.Speech.Enabled || KcSpeechOptions.AreAdditionalModelIdsValid(value.Speech.AdditionalModelIds),
                KcSpeechOptions.InvalidAdditionalModelIdMessage)
            .Validate(value => value.Speech.SettingsOnly == speechSettingsOnly, KcSpeechOptions.SettingsOnlyOutsideCallbackMessage)
            .Validate(value => value.Profile.Enabled == profileEnabled, KcProfileOptions.EnabledOutsideCallbackMessage)
            .Validate(value => value.AboutMe.Enabled == aboutMeEnabled, KcAboutMeOptions.EnabledOutsideCallbackMessage)
            .Validate(value => value.OwnerNotices.Enabled == ownerNoticesEnabled, KcOwnerNoticesOptions.EnabledOutsideCallbackMessage)
            .Validate(
                value => value.ConversationRetention.Enabled == retentionEnabled, KcConversationRetentionOptions.EnabledOutsideCallbackMessage)
            .Validate(
                value => !value.ConversationRetention.Enabled || !value.AppLink.LinkedEnabled, KcConversationRetentionOptions.LinkedMessage)
            .Validate(
                value => !value.ConversationRetention.Enabled || value.AppLink.LinkedEnabled || !IsRegistered<IKeptConversationRetention>(services),
                KcConversationRetentionOptions.FollowingMessage)
            .Validate(
                value => !value.OwnerNotices.Enabled
                    || services.Count(descriptor => !descriptor.IsKeyedService && descriptor.ServiceType == typeof(IOwnerSecurityNotices)) == 1,
                KcOwnerNoticesOptions.OwnImplementationMessage)
            .Validate(value => !value.Auth.OwnProofPerAction || value.Auth.Enabled, KcAuthOptions.OwnProofWithoutAuthMessage)
            .Validate(value => !value.Auth.SignInAtHouse || value.Auth.Enabled, KcAuthOptions.HouseWithoutAuthMessage)
            .Validate(value => !value.Auth.SignInAtHouse || value.AppLink.LinkedEnabled, KcAuthOptions.HouseWithoutLinkedMessage)
            .Validate(value => !value.Auth.SignInAtHouse || !value.Auth.OwnProofPerAction, KcAuthOptions.HouseWithOwnProofMessage)
            .Validate(value => value.Auth.PasskeyOrigin is null || value.Auth.OwnProofPerAction, KcAuthOptions.PasskeyWithoutOwnProofMessage)
            .Validate(value => value.Auth.IsPasskeyOriginValid(value.Hosting), KcAuthOptions.InvalidPasskeyOriginMessage)
            .Validate(value => value.Auth.IsPasskeyOriginOwn(value.Hosting), KcAuthOptions.PasskeyOriginNotPublicOriginMessage)
            .Validate(value => value.Llm.Enabled == llmEnabled, KcLlmOptions.EnabledOutsideCallbackMessage)
            .Validate(value => value.Llm.CountDailyUsage == countDailyUsage, KcLlmOptions.CountOutsideCallbackMessage)
            .Validate(value => KcLlmOptions.AreTasksValid(value.Llm.Tasks), KcLlmOptions.InvalidTaskMessage)
            .Validate(value => !value.Llm.Enabled || !string.IsNullOrWhiteSpace(value.Llm.SecretPurpose), KcLlmOptions.MissingSecretPurposeMessage)
            .Validate(value => value.Llm.MaxResponseBytes > 0, KcLlmOptions.InvalidMaxResponseBytesMessage)
            .Validate(
                value => !value.Speech.Enabled || !value.Speech.RequireAppCorrectionResolver || IsAppRegistration<ISpeechCorrectionModelResolver>(services),
                KcSpeechOptions.MissingAppCorrectionResolverMessage)
            .Validate(
                value => !value.Speech.Enabled || !value.Speech.RequireAppCloudSpeechProviderSource || IsAppRegistration<ICloudSpeechProviderSource>(services),
                KcSpeechOptions.MissingAppCloudSpeechProviderSourceMessage)
            .Validate(value => value.Mcp.Enabled == mcpEnabled, KcMcpOptions.EnabledOutsideCallbackMessage)
            .Validate(value => !value.Mcp.Enabled || KcMcpOptions.IsTokenPrefixValid(value.Mcp.TokenPrefix), KcMcpOptions.InvalidTokenPrefixMessage)
            .Validate(value => !value.Mcp.Enabled || KcMcpOptions.IsServerNameValid(value.Mcp.ServerName), KcMcpOptions.InvalidServerNameMessage)
            .Validate(value => !value.Mcp.Enabled || KcMcpOptions.IsServerVersionValid(value.Mcp.ServerVersion), KcMcpOptions.InvalidServerVersionMessage)
            .Validate(value => !value.Mcp.Enabled || KcMcpOptions.IsRouteValid(value.Mcp.Route), KcMcpOptions.InvalidRouteMessage)
            .Validate(value => value.Mcp.Limits is null || !value.Mcp.Limits.UsesRemovedJobWaitSeconds(), KcMcpLimits.JobWaitSecondsRemovedMessage)
            .Validate(value => !value.Mcp.Enabled || value.Mcp.AreNumbersValid(), KcMcpOptions.InvalidNumberMessage)
            .Validate(value => !value.Mcp.Enabled || value.Mcp.AreLimitsConsistent(), KcMcpOptions.InconsistentLimitsMessage)
            .Validate(
                value => !value.Mcp.Enabled || value.Mcp.SingleOwner || value.Auth.Enabled || IsAppRegistration<ICurrentOwnerId>(services),
                KcMcpOptions.SingleOwnerNotConfirmedMessage)
            .Validate(value => !value.Mcp.Enabled || value.Mcp.AreOriginsValid(), KcMcpOptions.InvalidOriginMessage)
            .Validate(value => !value.Mcp.Enabled || value.Mcp.AreScopesValid(), KcMcpOptions.InvalidScopeMessage)
            .Validate(value => !value.Mcp.Enabled || value.Mcp.AreAppPartnersValid(), KcMcpOptions.InvalidAppPartnerMessage)
            .Validate(
                value => !value.Mcp.Enabled || !value.Hosting.IsServer || value.Mcp.AppPartners is not { Count: > 0 } || value.Mcp.ServerAccess != McpServerAccess.AsRouted,
                KcMcpOptions.AppPartnersElsewhereMessage)
            .Validate(value => !value.Mcp.Enabled || value.Mcp.IsUntrustedContentNoticeValid(), KcMcpOptions.InvalidUntrustedContentNoticeMessage)
            .Validate(value => value.Hosting.Mode == hostingMode, KcHostingOptions.ModeOutsideCallbackMessage)
            .Validate(value => value.Auth.Enabled == authEnabled, KcAuthOptions.EnabledOutsideCallbackMessage)
            .Validate(value => !value.Auth.Enabled || !string.IsNullOrWhiteSpace(value.Auth.SecretPurpose), KcAuthOptions.MissingSecretPurposeMessage)
            .Validate(value => !value.Auth.Enabled || KcAuthOptions.IsIssuerValid(value.Auth.TotpIssuer), KcAuthOptions.InvalidIssuerMessage)
            .Validate(value => !value.Auth.Enabled || value.Auth.AreNamesValid(), KcAuthOptions.InvalidNameMessage)
            .Validate(value => !value.Auth.Enabled || value.Auth.IsSetupPagePathValid(), KcAuthOptions.InvalidSetupPagePathMessage)
            .Validate(value => !value.Auth.Enabled || value.Auth.AreNumbersValid(), KcAuthOptions.InvalidNumberMessage)
            .Validate(value => !value.Auth.Enabled || value.Auth.IsSetupCodeFileValid(value.Hosting), KcAuthOptions.SetupCodeFileMessage)
            .Validate(value => value.Devices.Enabled == devicesEnabled, KcDevicesOptions.EnabledOutsideCallbackMessage)
            .Validate(value => !value.Devices.Enabled || value.Auth.Enabled, KcDevicesOptions.WithoutAuthMessage)
            .Validate(value => !value.Devices.Enabled || KcDevicesOptions.IsTokenPrefixValid(value.Devices.TokenPrefix), KcDevicesOptions.InvalidTokenPrefixMessage)
            .Validate(
                value => !value.Devices.Enabled || !value.Mcp.Enabled
                    || !string.Equals(value.Devices.TokenPrefix, value.Mcp.TokenPrefix, StringComparison.Ordinal),
                KcDevicesOptions.SamePrefixAsMcpMessage)
            .Validate(value => !value.Devices.Enabled || value.Devices.AreScopesValid(), KcDevicesOptions.InvalidScopeMessage)
            .Validate(value => !value.Devices.Enabled || value.Devices.IsLinkSchemeValid(), KcDevicesOptions.InvalidLinkSchemeMessage)
            .Validate(value => !value.Devices.Enabled || value.Devices.AreOriginsValid(), KcDevicesOptions.InvalidOriginMessage)
            .Validate(value => !value.Devices.Enabled || value.Devices.AreNumbersValid(), KcDevicesOptions.InvalidNumberMessage)
            .Validate(value => value.McpClient.Enabled == mcpClientEnabled, KcMcpClientOptions.EnabledOutsideCallbackMessage)
            .Validate(value => !value.McpClient.Enabled || value.Auth.Enabled, KcMcpClientOptions.WithoutAuthMessage)
            .Validate(value => !value.McpClient.Enabled || !string.IsNullOrWhiteSpace(value.McpClient.SecretPurpose), KcMcpClientOptions.MissingSecretPurposeMessage)
            .Validate(
                value => !value.McpClient.Enabled || value.McpClient.IsPurposeDistinct(value.Llm.SecretPurpose, value.Auth.SecretPurpose),
                KcMcpClientOptions.SamePurposeMessage)
            .Validate(value => !value.McpClient.Enabled || value.McpClient.AreHostsValid(), KcMcpClientOptions.InvalidHostMessage)
            .Validate(value => !value.McpClient.Enabled || value.McpClient.AreNumbersValid(), KcMcpClientOptions.InvalidNumberMessage)
            .Validate(value => !value.McpClient.Enabled || value.McpClient.AreAppPartnersValid(), KcMcpClientOptions.InvalidAppPartnerMessage)
            .Validate(
                value => !value.McpClient.Enabled || !value.Hosting.IsServer || value.McpClient.AppPartners is not { Count: > 0 } || value.McpClient.HttpsHostsOnThisMachine,
                KcMcpClientOptions.AppPartnersElsewhereMessage)
            .Validate(value => !value.McpClient.Enabled || value.McpClient.IsUntrustedContentNoticeValid(), KcMcpClientOptions.InvalidUntrustedContentNoticeMessage)
            .Validate(value => value.AppLink.SourceEnabled == appLinkSourceEnabled, KcAppLinkOptions.EnabledOutsideCallbackMessage)
            .Validate(value => value.AppLink.LinkedEnabled == appLinkLinkedEnabled, KcAppLinkOptions.EnabledOutsideCallbackMessage)
            .Validate(value => value.AppLink.SignInOnlyEnabled == signInOnlyEnabled, KcAppLinkOptions.EnabledOutsideCallbackMessage)
            .Validate(value => !IsAppLinkOn(value) || value.AppLink.IsReturnOriginValid(value.Hosting), KcAppLinkOptions.InvalidReturnOriginMessage)
            .Validate(value => !value.AppLink.SignInOnlyEnabled || !value.AppLink.LinkedEnabled, KcAppLinkOptions.SignInOnlyWithLinkedMessage)
            .Validate(
                value => !value.AppLink.SignInOnlyEnabled || IsRegistered<ISignInAppSessions>(services),
                KcAppLinkOptions.SignInOnlyWithoutSessionsMessage)
            .Validate(
                value => !value.AppLink.SignInOnlyEnabled || IsRegistered<IAppSessionRestriction>(services),
                KcAppLinkOptions.SignInOnlyWithoutRestrictionMessage)
            .Validate(value => !IsAppLinkOn(value) || !string.IsNullOrWhiteSpace(value.AppLink.SecretPurpose), KcAppLinkOptions.MissingSecretPurposeMessage)
            .Validate(value => !IsAppLinkOn(value) || IsAppLinkPurposeDistinct(value), KcAppLinkOptions.SamePurposeMessage)
            .Validate(value => !value.AppLink.LinkedEnabled || value.Llm.Enabled, KcAppLinkOptions.LinkedWithoutLlmMessage)
            .Validate(value => !value.AppLink.LinkedEnabled || !string.IsNullOrWhiteSpace(value.AppLink.AppName), KcAppLinkOptions.MissingAppNameMessage)
            .Validate(
                value => !value.AppLink.LinkedEnabled || value.AppLink.CheckInterval >= AppLinkLimits.MinimumCheckInterval,
                KcAppLinkOptions.InvalidIntervalMessage)
            .Validate(value => !value.AppLink.SourceEnabled || IsAppLinkPrefixValid(value), KcAppLinkOptions.InvalidTokenPrefixMessage)
            .Validate(value => !value.AppLink.SourceEnabled || value.AppLink.HasSourceAddress, KcAppLinkOptions.InvalidSourceAddressMessage)
            .Validate(value => !value.AppLink.SourceEnabled || !string.IsNullOrWhiteSpace(value.AppLink.SourceName), KcAppLinkOptions.MissingSourceNameMessage)
            .Validate(
                value => !value.AppLink.SourceEnabled || IsRegistered<ISharedAiProviderReader>(services),
                KcAppLinkOptions.MissingReaderMessage)
            .Validate(
                value => !value.AppLink.SourceEnabled || IsRegistered<IAppLinkEvents>(services),
                KcAppLinkOptions.MissingEventsMessage)
            .Validate(value => !value.AppLink.SourceEnabled || !value.AppLink.LinkedEnabled, KcAppLinkOptions.BothRolesMessage)
            .Validate(value => value.LocalApp.IsNameValid(), KcLocalAppOptions.InvalidNameMessage)
            .Validate(value => value.LocalApp.IsAddressValid(value.Hosting), KcLocalAppOptions.InvalidAddressMessage)
            .Validate(value => value.LocalApp.IsOneAddress(value.AppLink, value.Hosting), KcLocalAppOptions.TwoAddressesMessage)
            .Validate(value => value.LocalApp.Name is null || IsRegistered<ILocalAppOwner>(services), KcLocalAppOptions.MissingOwnerMessage)
            .Validate(
                value => !value.AppLink.FreshProofEnabled || (value.AppLink.SourceEnabled && value.Auth.OwnProofPerAction),
                KcAppLinkOptions.FreshProofWithoutOwnProofMessage)
            .Validate(value => value.OutboundAddressGuard.AreEndpointsValid(), KcOutboundAddressGuardOptions.InvalidEndpointMessage)
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<OwnerSecurityNotifier>();
        services.TryAddScoped<ICurrentOwnerId, SingleOwnerId>();
        services.TryAddScoped<IUiLanguageChangedHook, NoUiLanguageChangedHook>();
        services.AddScoped<IOwnerPreferenceRepository, OwnerPreferenceRepository<TContext>>();
        services.AddScoped<OwnerPreferenceService>();
        services.AddScoped<KcConfirmLanguage>();
        services.AddHostedService<CogiArtCommonModelCheckService<TContext>>();
        services.AddSingleton<LocalAppStateFile>();
        services.AddHostedService<LocalAppStateStartupService>();
        services.AddCogiArtCommonHosting(hostingMode);
        if (llmEnabled)
        {
            services.AddCogiArtCommonLlm<TContext>(countDailyUsage);
        }

        if (llmEnabled && speechEnabled)
        {
            services.AddCogiArtCommonLlmSpeech();
        }

        if (speechEnabled)
        {
            services.AddCogiArtCommonSpeech<TContext>(speechSettingsOnly);
        }

        if (profileEnabled)
        {
            services.AddScoped<IOwnerProfileStore, OwnerProfileStore<TContext>>();
            services.TryAddScoped<ISharedProfileReader, OwnerProfileStore<TContext>>();
        }

        if (aboutMeEnabled)
        {
            services.AddScoped<IOwnerAboutMeStore, OwnerAboutMeStore<TContext>>();
            services.TryAddScoped<IOwnerAboutMeReader, OwnerAboutMeStore<TContext>>();
            services.AddScoped<IAboutMeAppMarks, AboutMeAppMarks<TContext>>();
        }

        services.AddCogiArtCommonConversationRetention();
        if (retentionEnabled && !appLinkLinkedEnabled)
        {
            services.AddScoped<OwnerConversationRetentionStore<TContext>>();
            services.AddScoped<IOwnerConversationRetentionStore>(
                provider => provider.GetRequiredService<OwnerConversationRetentionStore<TContext>>());
            services.AddScoped<IConversationRetentionOrigin>(
                provider => provider.GetRequiredService<OwnerConversationRetentionStore<TContext>>());
        }

        if (ownerNoticesEnabled)
        {
            services.AddScoped<IOwnerNoticeStore, OwnerNoticeStore<TContext>>();
            services.AddScoped<IOwnerSecurityNotices, OwnerNoticeStore<TContext>>();
        }

        if (mcpEnabled)
        {
            services.AddCogiArtCommonMcp<TContext>();
        }
        else
        {
            // The owner's no to another app can be written while the area is off (KcAppTokenCommandLine).
            services.TryAddScoped<IMcpTokenRepository, McpTokenRepository<TContext>>();
            services.TryAddScoped<McpAppTokenService>();
        }

        if (authEnabled)
        {
            services.AddCogiArtCommonAuth<TContext>(probe.Auth.SchemeName);
        }

        if (devicesEnabled)
        {
            services.AddCogiArtCommonDevices<TContext>();
        }

        if (mcpClientEnabled)
        {
            services.AddCogiArtCommonMcpClient<TContext>();
        }
        else
        {
            // After a restore the stored secrets go also while the area is off (KcAppConnectionCommandLine).
            services.TryAddScoped<IMcpClientRepository, McpClientRepository<TContext>>();
            services.TryAddScoped<McpClientSeparation>();
        }

        if (appLinkSourceEnabled && !appLinkLinkedEnabled)
        {
            services.AddCogiArtCommonAppLinkSource<TContext>();
        }

        if (appLinkLinkedEnabled && llmEnabled && !appLinkSourceEnabled)
        {
            services.AddCogiArtCommonAppLinkLinked<TContext>();
        }

        if (signInOnlyEnabled && !appLinkLinkedEnabled)
        {
            services.AddCogiArtCommonSignInOnly<TContext>();
        }

        return services;
    }

    private static bool IsAppLinkOn(CogiArtCommonOptions value) => value.AppLink.SourceEnabled || value.AppLink.LinkedEnabled || value.AppLink.SignInOnlyEnabled;

    private static bool IsAppLinkPurposeDistinct(CogiArtCommonOptions value) =>
        new[] { value.Llm.SecretPurpose, value.Auth.SecretPurpose, value.McpClient.SecretPurpose }
            .All(purpose => !string.Equals(purpose, value.AppLink.SecretPurpose, StringComparison.Ordinal));

    private static bool IsAppLinkPrefixValid(CogiArtCommonOptions value) =>
        KcMcpOptions.IsTokenPrefixValid(value.AppLink.TokenPrefix)
        && (!value.Mcp.Enabled || !string.Equals(value.AppLink.TokenPrefix, value.Mcp.TokenPrefix, StringComparison.Ordinal))
        && (!value.Devices.Enabled || !string.Equals(value.AppLink.TokenPrefix, value.Devices.TokenPrefix, StringComparison.Ordinal));

    private static bool IsRegistered<TService>(IServiceCollection services) =>
        services.Any(descriptor => !descriptor.IsKeyedService && descriptor.ServiceType == typeof(TService));

    private static bool IsAppRegistration<TService>(IServiceCollection services)
    {
        var active = services.LastOrDefault(descriptor => !descriptor.IsKeyedService && descriptor.ServiceType == typeof(TService));
        var implementation = active?.ImplementationType ?? active?.ImplementationInstance?.GetType();
        return active is not null && implementation?.Assembly != typeof(CogiArtCommonOptions).Assembly;
    }
}
