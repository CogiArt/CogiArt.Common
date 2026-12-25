// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.Core.Endpoints;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Api.Speech.Settings;

namespace CogiArt.Common.Api.Speech;

/// <summary>
/// The speech settings an app gives the library (it binds its own configuration section into them): where the local speech service
/// (Klacks.Stt) listens, its optional key, the one internal host of a container network, the optional local cleanup service and the
/// app's built-in name list. The owner never enters an address. <see cref="LocalSttUrl"/> must have the shape of
/// <see cref="ServiceAddressRule"/> (http or https, no user info, query or fragment); otherwise the app does not start. The library
/// makes no rule about the host (a private, LAN or loopback address is the app's decision), with one exception: a key
/// (<see cref="ApiKey"/>, <see cref="InstallKey"/>) over plain http to another machine stops the start unless the app sets
/// <see cref="AllowKeyOverPlainHttp"/> (<see cref="IsKeyTransportAllowed"/>). The key is sent as a bearer token with every call
/// to the speech service, and only to the configured address; it is never logged and never shown. The cleanup address is used when it
/// has the same shape; an empty or malformed one means that there is no cleanup service and never stops the start.
/// </summary>
public sealed partial class KcSpeechOptions
{
    public const string DefaultLocalSttUrl = "http://127.0.0.1:5095/";

    public const string InvalidAddressMessage =
        "Speech LocalSttUrl must be an absolute http or https address without user info, query or fragment.";

    public const string DefaultCleanupModel = "openwhispr-text-edit-2b";

    public const string KeyOverPlainHttpMessage =
        "Speech ApiKey or InstallKey would travel over plain http to another machine (LocalSttUrl): use https, the local machine, or set " +
        "Speech.AllowKeyOverPlainHttp = true for a trusted network without TLS.";

    /// <summary>
    /// True to allow <see cref="ApiKey"/> and <see cref="InstallKey"/> over plain http to another machine (a container network or a
    /// LAN without TLS, the app's decision); false (default) stops the start in that case. Same naming as <c>Llm.AllowKeyOverPlainHttp</c>.
    /// </summary>
    public bool AllowKeyOverPlainHttp { get; set; }

    public const string AreaNotEnabledMessage =
        "The speech area is switched off: CogiArtCommonOptions.Speech.Enabled is false, so its endpoints cannot be mapped.";

    public const string EnabledOutsideCallbackMessage =
        "CogiArtCommonOptions.Speech.Enabled must be set in the AddCogiArtCommon callback: the speech area is registered from it.";

    /// <summary>
    /// True (the default) when the app uses the speech area: its services, its endpoints (<c>MapCogiArtCommonSpeech</c>) and its tables.
    /// False for an app without speech (only colour scheme and language, or a headless app with the LLM area): nothing of the area is
    /// registered, <c>MapCogiArtCommonSpeech</c> refuses with <see cref="AreaNotEnabledMessage"/> and the app passes
    /// <c>CogiArtCommonAreas.WithoutSpeech</c> to <c>ApplyCogiArtCommonConfigurations</c>. Set it in the <c>AddCogiArtCommon</c> callback.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// True for an app that only holds the speech settings and the glossary (for linked apps): no recognition and no read-aloud route
    /// is mapped and no speech model is installed. Set it in the <c>AddCogiArtCommon</c> callback.
    /// </summary>
    public bool SettingsOnly { get; set; }

    public const string SettingsOnlyOutsideCallbackMessage =
        "CogiArtCommonOptions.Speech.SettingsOnly must be set in the AddCogiArtCommon callback.";

    public const string MissingAppCorrectionResolverMessage =
        "Speech RequireAppCorrectionResolver is set, but no ISpeechCorrectionModelResolver of the app is registered: the library's default would decide the correction model.";

    public const string MissingAppCloudSpeechProviderSourceMessage =
        "Speech RequireAppCloudSpeechProviderSource is set, but no ICloudSpeechProviderSource of the app is registered: the library's default would decide the cloud providers.";

    /// <summary>
    /// True when the app must bring its own <c>ISpeechCorrectionModelResolver</c> (fail-closed): the start fails with
    /// <see cref="MissingAppCorrectionResolverMessage"/> while the library's default is the active one (registration order or a missing
    /// registration). Default false. Without the speech area it has no effect.
    /// </summary>
    public bool RequireAppCorrectionResolver { get; set; }

    /// <summary>
    /// True when the app must bring its own <c>ICloudSpeechProviderSource</c> (fail-closed): the start fails with
    /// <see cref="MissingAppCloudSpeechProviderSourceMessage"/> while the library's default is the active one. Default false. Without the
    /// speech area it has no effect.
    /// </summary>
    public bool RequireAppCloudSpeechProviderSource { get; set; }

    public string LocalSttUrl { get; set; } = DefaultLocalSttUrl;

    /// <summary>
    /// False when the app runs without a local speech service (Klacks.Stt): no local recognition model is offered or accepted, the
    /// first usable cloud model applies in place of a local or missing choice, the local service is never asked (so no status says it
    /// does not answer), and there is no voice. True by default (the local service is there, as before).
    /// </summary>
    public bool LocalSttAvailable { get; set; } = true;

    public const string InvalidAdditionalModelIdMessage =
        "Speech AdditionalModelIds must hold local model ids of the speech service (lower-case letters, digits, dot, dash or underscore, at most 100 characters, no cloud model).";

    /// <summary>
    /// False (the default): the library never asks the speech service to download a model by itself; it lists and reports what is
    /// missing, and the owner starts the installation (<c>POST api/speech/models/install</c>). True: the missing models are installed
    /// by themselves at start and after changes. A server deployed on the automatic installation sets it.
    /// </summary>
    public bool AutoInstallModels { get; set; }

    /// <summary>
    /// True (the default) when the library installs the voice model (<c>SpeechModelIds.Voice</c>) on the local speech service, so the
    /// voice output works; an app without voice output sets false, and its voice then reads as not installed while the service does not
    /// list it. The chosen recognition model is always installed (while the local engine applies).
    /// </summary>
    public bool InstallVoiceModel { get; set; } = true;

    /// <summary>
    /// More models of the local speech service the library installs after the recognition model and the voice, in this order (for
    /// example a second recognition model the app offers). Empty by default. Each id must match <see cref="AreAdditionalModelIdsValid"/>;
    /// otherwise the app does not start. The library only installs: it never uninstalls a model and never changes a default of the service.
    /// </summary>
    public IReadOnlyList<string> AdditionalModelIds { get; set; } = [];

    /// <summary>True when every id has the shape of a local model id of the speech service and none is a cloud model.</summary>
    /// <param name="ids">The ids to check</param>
    public static bool AreAdditionalModelIdsValid(IReadOnlyList<string>? ids) =>
        ids is not null && ids.All(id => id is not null && ModelIdPattern().IsMatch(id) && !SpeechModelIds.IsCloud(id));

    /// <summary>
    /// How a recognised text is post-processed after the name list. <see cref="SpeechPostProcessingMode.Separate"/> (the default, an app
    /// that sets nothing keeps it): the local cleanup service, then the AI correction of <c>ISpeechCorrectionModelResolver</c>.
    /// <see cref="SpeechPostProcessingMode.Merged"/>: one call of the model of <c>ISpeechPostProcessModelResolver</c> (with the LLM area:
    /// the model chosen for the task <c>speech-postprocess</c>, never the default model) smooths and corrects together, started by the
    /// owner's AI correction switch; the local cleanup and the correction model are not asked, and without a model the text stays as
    /// recognised (name list applied).
    /// </summary>
    public SpeechPostProcessingMode PostProcessing { get; set; } = SpeechPostProcessingMode.Separate;

    /// <summary>The address of the local cleanup service; empty when there is none (the default).</summary>
    public string? CleanupUrl { get; set; }

    /// <summary>The model name sent to the cleanup service.</summary>
    public string CleanupModel { get; set; } = DefaultCleanupModel;

    /// <summary>The key of the speech service; empty when the service needs none (the owner's own computer).</summary>
    public string? ApiKey { get; set; }

    /// <summary>
    /// The one host of a container network that counts as this server for the default of spoken replies (for example the speech
    /// service of the same company server): a single DNS label in lower case, not punycode, only together with <see cref="ApiKey"/>.
    /// </summary>
    public string? InternalServiceHost { get; set; }

    /// <summary>The app's own names with their mishearings, used together with the owner's entries (an entry of the owner wins); empty by default.</summary>
    public IReadOnlyList<SpeechGlossaryRule> BuiltInGlossary { get; set; } = [];

    public bool HasApiKey => !string.IsNullOrWhiteSpace(ApiKey);

    /// <summary>
    /// The admin key of the speech service, used only for installing models (<c>POST v1/models/{id}</c>); every other call keeps
    /// <see cref="ApiKey"/>. It comes from the server's configuration only (configuration file or environment), is never stored in the
    /// database, never sent to the browser and never logged. Without it the installation is posted without any key (a Klacks.Stt
    /// without keys, e.g. on a single PC or in the Windows bundle, installs it); a 401/403 then reports <c>NeedsAdminKey</c> while a
    /// needed model is missing. It never falls back to <see cref="ApiKey"/> for an installation.
    /// </summary>
    public string? InstallKey { get; set; }

    public bool HasInstallKey => !string.IsNullOrWhiteSpace(InstallKey);

    public const int DefaultInstallRecheckMinutes = 10;

    public const int MinInstallRecheckSeconds = 60;

    /// <summary>
    /// While the installation stands at <c>NeedsAdminKey</c> or <c>Refused</c>, how often the library asks the speech service for its
    /// list of models, so a model an admin installed by hand is noticed without a restart or a settings change (default
    /// <see cref="DefaultInstallRecheckMinutes"/> minutes, at least <see cref="MinInstallRecheckSeconds"/> seconds). That check only lists:
    /// it never posts an installation; only a settings change or a list that no longer matches runs a full pass again.
    /// </summary>
    public TimeSpan InstallRecheckInterval { get; set; } = TimeSpan.FromMinutes(DefaultInstallRecheckMinutes);

    /// <summary><see cref="InstallRecheckInterval"/>, raised to <see cref="MinInstallRecheckSeconds"/> seconds.</summary>
    public TimeSpan EffectiveInstallRecheckInterval =>
        InstallRecheckInterval < TimeSpan.FromSeconds(MinInstallRecheckSeconds) ? TimeSpan.FromSeconds(MinInstallRecheckSeconds) : InstallRecheckInterval;

    /// <summary>
    /// True unless a key (<see cref="ApiKey"/> or <see cref="InstallKey"/>) would go over plain http to another machine without
    /// <see cref="AllowKeyOverPlainHttp"/>: https, this machine (loopback, <c>localhost</c>) and no key at all are always fine, and so
    /// is the declared <see cref="InternalServiceHost"/> while an <see cref="ApiKey"/> is set (the app named that one container host as
    /// part of this server).
    /// </summary>
    public bool IsKeyTransportAllowed() =>
        (!HasApiKey && !HasInstallKey)
        || AllowKeyOverPlainHttp
        || !Uri.TryCreate(NormalizedLocalSttUrl, UriKind.Absolute, out var address)
        || address.Scheme != Uri.UriSchemeHttp
        || LocalMachineHostRule.IsThisMachine(address.DnsSafeHost)
        || IsInternalServiceHost(address.DnsSafeHost);

    /// <summary>The speech address in its normalised form (trailing slash); null when it has not the shape of a service address.</summary>
    public string? NormalizedLocalSttUrl => ServiceAddressRule.Normalize(LocalSttUrl);

    /// <summary>The cleanup address in its normalised form (trailing slash); null when none is configured or it is malformed.</summary>
    public string? NormalizedCleanupUrl => ServiceAddressRule.Normalize(CleanupUrl);

    /// <summary>True when the host is the configured internal service host and a key is set.</summary>
    /// <param name="host">The host of a speech address</param>
    public bool IsInternalServiceHost(string host) =>
        HasApiKey
        && !string.IsNullOrWhiteSpace(InternalServiceHost)
        && InternalHostPattern().IsMatch(InternalServiceHost)
        && string.Equals(host, InternalServiceHost, StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"^(?!xn--)[a-z][a-z0-9-]{0,62}\z", RegexOptions.CultureInvariant)]
    private static partial Regex InternalHostPattern();

    [GeneratedRegex(@"^[a-z0-9][a-z0-9._-]{0,99}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ModelIdPattern();
}
