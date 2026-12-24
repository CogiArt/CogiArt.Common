// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// The rules of a copy, used alike for the preview (on rows that are thrown away) and the apply (on tracked rows). Providers match by
/// their id without regard to letter case and keep their stored spelling and row id; models match by model id and keep their row id,
/// so task choices survive. No row is deleted: what the source no longer shares is switched off and loses its key, but only once a provider
/// of it was taken over over this connection; until then the earlier copies and the default stay as they are. Every address is
/// checked again here; a key stored here is only replaced by a usable entry of the source. A provider this app uses as its own is
/// only taken over when the owner confirms; a check that runs by itself names it and leaves it. What could not be created here
/// by hand is not taken over either. An address of this computer is taken over only from a source proven to run on it. The default model follows the source, except that a default the owner
/// chose (its own provider holds a key, or is switched on and needs none) stays until the owner agrees (in the preview, or to the question of
/// a copy nobody previewed), also when it cannot be used at the moment or lost its key since it was noted. A local default is never replaced by one that
/// is not local without the owner's word.
/// </summary>
/// <param name="protector">The app's protector of provider keys</param>
/// <param name="endpointPolicy">The app's own endpoint rule</param>
/// <param name="time">Dates an address change</param>
public sealed class AppLinkPlanner(ISecretProtector protector, LlmEndpointPolicy endpointPolicy, TimeProvider time)
{
    /// <param name="local">The app's rows; changed in place</param>
    /// <param name="content">The source's content</param>
    /// <param name="confirmedByOwner">True only for the preview and "use these"</param>
    /// <param name="sameMachine">True when the source proved that it runs on this computer</param>
    /// <param name="sourceHasShared">True when a provider of the source was taken over over this connection before</param>
    /// <param name="declinedDefault">The offered default the owner declined, carried over from the last copy</param>
    public AppLinkPlan Plan(
        AppLinkLocalSettings local, AppLinkAiContent content, bool confirmedByOwner, string? declinedDefault = null,
        string? ownDefaultBefore = null, bool sameMachine = false, bool sourceHasShared = false)
    {
        var chosenDefault = confirmedByOwner ? null : ChosenDefault(local, ownDefaultBefore);
        var ownDefault = chosenDefault?.ModelName ?? OwnDefaultName(local, ownDefaultBefore);
        var plan = new AppLinkPlan();
        plan.Notes.OwnDefault = ownDefault;
        plan.Notes.DefaultDeclined = declinedDefault;
        plan.Notes.OnlyAtSource.AddRange(content.OnlyAtSource.Select(name => Name(name)));
        var incomingIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var incoming in content.Providers)
        {
            if (incomingIds.Add(incoming.ProviderId))
            {
                PlanProvider(plan, local, incoming, confirmedByOwner, sameMachine, chosenDefault);
            }
        }

        var follows = sourceHasShared
            || plan.Notes.Providers.Any(entry => entry.Kind is AppLinkEntryKind.Shared or AppLinkEntryKind.Replaces);
        plan.Notes.TookOverProvider = follows;
        foreach (var provider in local.Providers)
        {
            if (provider.IsShared && !follows)
            {
                if (provider.IsEnabled)
                {
                    plan.Notes.KeptUntilShared.Add(Name(provider.ProviderName));
                }
            }
            else if (incomingIds.Contains(provider.ProviderId))
            {
                if (provider.IsShared && IsRefused(plan, provider))
                {
                    SwitchOff(provider);
                }
            }
            else if (provider.IsShared)
            {
                SwitchOff(provider);
                SwitchOffModels(plan, local, provider, []);
                plan.Notes.Providers.Add(Entry(provider, AppLinkEntryKind.Removed));
            }
            else if (!string.IsNullOrEmpty(provider.ProtectedApiKey) || (provider.IsEnabled && !provider.RequiresApiKey))
            {
                plan.Notes.Providers.Add(Entry(provider, AppLinkEntryKind.OnlyHere));
            }
        }

        if (plan.Notes.KeptUntilShared.Count == 0)
        {
            TakeDefault(plan, local, content.DefaultModelId, alwaysAsk: chosenDefault is not null);
        }

        return plan;
    }

    private void PlanProvider(
        AppLinkPlan plan, AppLinkLocalSettings local, SharedAiProvider incoming, bool confirmedByOwner, bool sameMachine,
        LlmModelSetting? chosenDefault)
    {
        var existing = local.Providers.FirstOrDefault(provider =>
            string.Equals(provider.ProviderId, incoming.ProviderId, StringComparison.OrdinalIgnoreCase));
        var name = TextSanitizer.CleanName(incoming.ProviderName, LlmProviderRules.NameMaxLength);
        if (!Fits(incoming, name))
        {
            plan.Notes.Providers.Add(new AppLinkEntry(
                Name(incoming.ProviderId), name, AppLinkEntryKind.NotAccepted, null));
            return;
        }

        var hasKey = incoming.RequiresApiKey && !string.IsNullOrWhiteSpace(incoming.ApiKey);
        if (incoming.RequiresApiKey && !hasKey)
        {
            plan.Notes.Providers.Add(new AppLinkEntry(incoming.ProviderId, name, AppLinkEntryKind.NotAccepted, null));
            return;
        }

        var meansElsewhere = AppLinkHostRule.IsLocalToItsMachine(incoming.BaseUrl)
            && !(sameMachine && AppLinkHostRule.IsThisMachine(incoming.BaseUrl));
        var address = meansElsewhere
            ? null
            : endpointPolicy.NormalizeBaseUrl(incoming.BaseUrl, incoming.RequiresApiKey, hasKey);
        if (address is { Length: > LlmFieldLimits.UrlLength })
        {
            plan.Notes.Providers.Add(new AppLinkEntry(incoming.ProviderId, name, AppLinkEntryKind.NotAccepted, null));
            return;
        }

        if (address is null)
        {
            plan.Notes.Providers.Add(new AppLinkEntry(
                existing?.ProviderId ?? incoming.ProviderId, name, AppLinkEntryKind.AddressRefused, null));
            return;
        }

        // The source's key must not bring a default back to life while the owner is still asked about it.
        var isOwn = existing is { IsShared: false } && (IsOwn(existing) || (chosenDefault is not null && IsOf(chosenDefault, existing)));
        if (isOwn && !confirmedByOwner)
        {
            plan.Notes.Providers.Add(new AppLinkEntry(existing!.ProviderId, name, AppLinkEntryKind.AwaitsConfirmation, address));
            return;
        }

        var kind = isOwn ? AppLinkEntryKind.Replaces : AppLinkEntryKind.Shared;
        var provider = existing;
        if (provider is null)
        {
            provider = new LlmProviderSetting { Id = Guid.NewGuid(), ProviderId = incoming.ProviderId };
            plan.NewProviders.Add(provider);
        }
        else if (provider.BaseUrl is not null && !string.Equals(provider.BaseUrl, address, StringComparison.Ordinal))
        {
            plan.Notes.AddressChanges.Add(new AppLinkAddressChange(name, provider.BaseUrl, address, time.GetUtcNow().UtcDateTime));
        }

        provider.ProviderName = name;
        provider.BaseUrl = address;
        provider.ApiVersion = string.IsNullOrEmpty(incoming.ApiVersion) ? null : incoming.ApiVersion;
        provider.RequiresApiKey = incoming.RequiresApiKey;
        provider.IsEnabled = true;
        provider.Priority = Math.Clamp(incoming.Priority, LlmProviderRules.MinPriority, LlmProviderRules.MaxPriority);
        provider.IsShared = true;
        TakeKey(provider, hasKey ? incoming.ApiKey!.Trim() : null);
        plan.Notes.Providers.Add(new AppLinkEntry(provider.ProviderId, name, kind, address));
        PlanModels(plan, local, provider, incoming.Models);
    }

    private void PlanModels(
        AppLinkPlan plan, AppLinkLocalSettings local, LlmProviderSetting provider, IReadOnlyList<SharedAiModel> incoming)
    {
        var shared = new HashSet<string>(StringComparer.Ordinal);
        foreach (var model in incoming)
        {
            var modelName = Name(model.ModelName);
            if (!Fits(model, modelName) || !shared.Add(model.ModelId))
            {
                plan.Notes.SkippedModels.Add(Name(model.ModelId));
                continue;
            }

            var existing = local.Models.FirstOrDefault(known => known.ModelId == model.ModelId)
                ?? plan.NewModels.FirstOrDefault(known => known.ModelId == model.ModelId);
            if (existing is not null && !IsOf(existing, provider))
            {
                plan.Notes.SkippedModels.Add(model.ModelId);
                continue;
            }

            if (existing is null)
            {
                existing = new LlmModelSetting { Id = Guid.NewGuid(), ModelId = model.ModelId, ProviderId = provider.ProviderId };
                plan.NewModels.Add(existing);
            }
            else if (existing.IsEnabled && !model.IsEnabled)
            {
                plan.Notes.SwitchedOffModels.Add(existing.ModelId);
            }

            existing.ModelName = modelName;
            existing.ApiModelId = model.ApiModelId;
            existing.IsEnabled = model.IsEnabled;
            existing.AddedBySync = false;
        }

        SwitchOffModels(plan, local, provider, shared);
    }

    private void TakeKey(LlmProviderSetting provider, string? apiKey)
    {
        if (apiKey is null)
        {
            provider.ProtectedApiKey = null;
        }
        else if (!Holds(provider.ProtectedApiKey, apiKey))
        {
            provider.ProtectedApiKey = protector.Protect(apiKey);
        }
    }

    private bool Holds(string? protectedKey, string apiKey)
    {
        if (string.IsNullOrEmpty(protectedKey))
        {
            return false;
        }

        try
        {
            return string.Equals(protector.Unprotect(protectedKey), apiKey, StringComparison.Ordinal);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    /// <summary>
    /// The default model the owner recognisably chose: one at an own provider, switched on or not, or one noted as such before, so that
    /// a question stays open when the provider loses its key, also over a copy that offers no usable default. Else a default at a provider
    /// that lacks its key is no choice. Read before the plan changes the providers and models.
    /// </summary>
    private static LlmModelSetting? ChosenDefault(AppLinkLocalSettings local, string? noted)
    {
        var current = local.Models.FirstOrDefault(known => known.IsDefault);
        return current is not null
            && local.Providers.Any(known => IsOf(current, known) && !known.IsShared && (IsOwn(known) || current.ModelName == noted))
                ? current
                : null;
    }

    /// <summary>
    /// The name of the own default model when it runs locally, or still the one noted before while that model is the default and
    /// switched off. Read before the plan changes the providers and models.
    /// </summary>
    private static string? OwnDefaultName(AppLinkLocalSettings local, string? noted)
    {
        var current = local.Models.FirstOrDefault(known => known.IsDefault);
        if (current is not { IsEnabled: true })
        {
            return current is not null && current.ModelName == noted ? noted : null;
        }

        var provider = local.Providers.FirstOrDefault(known => IsOf(current, known));
        return provider is not null && AppLinkLocalModelRule.IsLocal(provider.BaseUrl) ? current.ModelName : null;
    }

    /// <summary>The switched-on provider of the switched-on default model; read after the plan.</summary>
    private static LlmProviderSetting? ProviderOfDefault(AppLinkLocalSettings local) =>
        local.Models.FirstOrDefault(known => known.IsDefault) is { IsEnabled: true } current
            ? local.Providers.FirstOrDefault(known => known.IsEnabled && IsOf(current, known))
            : null;

    private static bool IsOwn(LlmProviderSetting provider) =>
        !provider.IsShared && (!string.IsNullOrEmpty(provider.ProtectedApiKey) || provider is { IsEnabled: true, RequiresApiKey: false });

    private static bool IsOwnInUse(LlmProviderSetting provider) =>
        provider.IsEnabled && IsOwn(provider) && (!provider.RequiresApiKey || !string.IsNullOrEmpty(provider.ProtectedApiKey));

    private static void TakeDefault(AppLinkPlan plan, AppLinkLocalSettings local, string? defaultModelId, bool alwaysAsk)
    {
        if (defaultModelId is null)
        {
            return;
        }

        var model = local.Models.Concat(plan.NewModels).FirstOrDefault(known => known.ModelId == defaultModelId);
        var provider = model is null
            ? null
            : local.Providers.Concat(plan.NewProviders).FirstOrDefault(known => IsOf(model, known));
        if (model is not { IsEnabled: true } || provider is not { IsShared: true, IsEnabled: true })
        {
            plan.Notes.DefaultNotUsable = Name(defaultModelId);
            return;
        }

        plan.Notes.DefaultInCloud = !AppLinkLocalModelRule.IsLocal(provider.BaseUrl);
        if (model.IsDefault)
        {
            plan.Notes.DefaultNow = model.ModelName;
            return;
        }

        if (string.Equals(plan.Notes.DefaultDeclined, defaultModelId, StringComparison.Ordinal))
        {
            return;
        }

        if (plan.Notes.OwnDefault is { } own && (plan.Notes.DefaultInCloud || alwaysAsk))
        {
            var canBeKept = ProviderOfDefault(local) is { } current
                && (IsOwnInUse(current) || AppLinkLocalModelRule.IsLocal(current.BaseUrl));
            plan.Notes.DefaultQuestion = new AppLinkDefaultQuestion(
                model.ModelId, model.ModelName, own, !canBeKept, provider.ProviderName, KcDisplayHost.Of(provider.BaseUrl));
            return;
        }

        plan.NewDefault = model;
        plan.Notes.DefaultNow = model.ModelName;
    }

    private static bool IsRefused(AppLinkPlan plan, LlmProviderSetting provider) =>
        plan.Notes.Providers.Any(entry => entry.Kind == AppLinkEntryKind.AddressRefused && entry.ProviderId == provider.ProviderId);

    private static void SwitchOff(LlmProviderSetting provider)
    {
        provider.IsEnabled = false;
        provider.ProtectedApiKey = null;
    }

    private static void SwitchOffModels(
        AppLinkPlan plan, AppLinkLocalSettings local, LlmProviderSetting provider, HashSet<string> kept)
    {
        foreach (var model in local.Models.Where(model => model.IsEnabled && IsOf(model, provider) && !kept.Contains(model.ModelId)))
        {
            model.IsEnabled = false;
            plan.Notes.SwitchedOffModels.Add(model.ModelId);
        }
    }

    private static bool IsOf(LlmModelSetting model, LlmProviderSetting provider) =>
        string.Equals(model.ProviderId, provider.ProviderId, StringComparison.OrdinalIgnoreCase);

    private static AppLinkEntry Entry(LlmProviderSetting provider, AppLinkEntryKind kind) =>
        new(provider.ProviderId, provider.ProviderName, kind, provider.BaseUrl);

    private static string Name(string? name) => TextSanitizer.CleanName(name, LlmFieldLimits.NameLength);

    private static bool Fits(SharedAiProvider provider, string name) =>
        Regex.IsMatch(provider.ProviderId, LlmProviderRules.IdPattern)
        && name.Length > 0
        && (provider.ApiKey?.Length ?? 0) <= LlmFieldLimits.SecretInputLength
        && (provider.BaseUrl?.Length ?? 0) <= LlmFieldLimits.UrlLength
        && (string.IsNullOrEmpty(provider.ApiVersion) || Regex.IsMatch(provider.ApiVersion, LlmProviderRules.ApiVersionPattern));

    private static bool Fits(SharedAiModel model, string name) =>
        !string.IsNullOrWhiteSpace(model.ModelId)
        && model.ModelId.Length <= LlmFieldLimits.ModelIdLength
        && Regex.IsMatch(model.ModelId, LlmModelIdRules.AddressablePattern)
        && !string.IsNullOrWhiteSpace(model.ApiModelId)
        && model.ApiModelId.Length <= LlmFieldLimits.ModelIdLength
        && name.Length > 0;
}
