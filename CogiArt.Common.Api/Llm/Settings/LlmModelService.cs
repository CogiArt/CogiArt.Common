// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// Lists, adds, switches, deletes the stored models and chooses the default. A new model is enabled and not the default. The default
/// model can neither be deleted nor switched off (also not when a parallel switch made it the default first), so the app never loses
/// its model silently. Only a model that is usable (<see cref="LlmEndpointPolicy.IsUsable(LlmModelSetting, LlmProviderSetting)"/>:
/// enabled, provider enabled with an allowed endpoint and a key when it needs one) can become the default; the previous default is
/// cleared in the same transaction. A switch by the owner makes the model the owner's: the model update never tests, enables or
/// disables it again. A model of a disabled provider may be switched on; it is not used until its provider is enabled. A model a task
/// uses is not protected: the task falls back to the default model. Models of a provider managed at a linked source are read-only:
/// none is added, switched or deleted here; the default stays this app's own choice.
/// </summary>
/// <param name="repository">Reads and stores providers and models</param>
/// <param name="endpointPolicy">Decides whether a model is usable, with the app's switch for a key over plain http</param>
public sealed class LlmModelService(ILlmSettingsRepository repository, LlmEndpointPolicy endpointPolicy)
{
    public async Task<List<LlmModelSummary>> ListAsync(CancellationToken cancellationToken)
    {
        var models = await repository.ListModelsAsync(cancellationToken);
        return models
            .Select(model => new LlmModelSummary(
                model.ModelId, model.ModelName, model.ApiModelId, model.ProviderId, model.IsEnabled, model.IsDefault) { Id = model.Id })
            .ToList();
    }

    public async Task<AddLlmModelResult> AddAsync(LlmModelInput input, CancellationToken cancellationToken)
    {
        var modelId = input.ModelId.Trim();
        var owner = await repository.FindProviderAsync(input.ProviderId, cancellationToken);
        if (owner is null)
        {
            return AddLlmModelResult.UnknownProvider;
        }

        if (owner.IsShared)
        {
            return AddLlmModelResult.ManagedElsewhere;
        }

        if (await repository.FindModelAsync(modelId, cancellationToken) is not null)
        {
            return AddLlmModelResult.DuplicateModelId;
        }

        await repository.AddModelAsync(
            new LlmModelSetting
            {
                Id = Guid.NewGuid(),
                ModelId = modelId,
                ModelName = input.ModelName.Trim(),
                ApiModelId = input.ApiModelId.Trim(),
                ProviderId = input.ProviderId,
                IsEnabled = true,
                IsDefault = false,
            },
            cancellationToken);
        return AddLlmModelResult.Added;
    }

    /// <param name="address">A model's database id, or its identifier</param>
    /// <returns>The identifier of the model so addressed; the address itself where no database id is meant</returns>
    public async Task<string> IdentifierOfAsync(string address, CancellationToken cancellationToken) =>
        Guid.TryParse(address, out var id)
            && (await repository.ListModelsAsync(cancellationToken)).FirstOrDefault(model => model.Id == id) is { } found
            ? found.ModelId
            : address;

    public async Task<DeleteLlmModelResult> DeleteAsync(string modelId, CancellationToken cancellationToken)
    {
        var model = await repository.FindModelAsync(modelId, cancellationToken);
        if (model is null)
        {
            return DeleteLlmModelResult.UnknownModel;
        }

        if (await IsSharedAsync(model, cancellationToken))
        {
            return DeleteLlmModelResult.ManagedElsewhere;
        }

        if (model.IsDefault)
        {
            return DeleteLlmModelResult.IsDefault;
        }

        if (await repository.RemoveNonDefaultModelAsync(modelId, cancellationToken))
        {
            return DeleteLlmModelResult.Deleted;
        }

        var current = await repository.FindModelAsync(modelId, cancellationToken);
        return current is null ? DeleteLlmModelResult.UnknownModel : DeleteLlmModelResult.IsDefault;
    }

    public async Task<SetLlmModelEnabledResult> SetEnabledAsync(string modelId, bool isEnabled, CancellationToken cancellationToken)
    {
        var model = await repository.FindModelAsync(modelId, cancellationToken);
        if (model is not null && await IsSharedAsync(model, cancellationToken))
        {
            return SetLlmModelEnabledResult.ManagedElsewhere;
        }

        if (await repository.SetModelEnabledByOwnerAsync(modelId, isEnabled, cancellationToken))
        {
            return SetLlmModelEnabledResult.Done;
        }

        return await repository.FindModelAsync(modelId, cancellationToken) is null
            ? SetLlmModelEnabledResult.UnknownModel
            : SetLlmModelEnabledResult.IsDefault;
    }

    private async Task<bool> IsSharedAsync(LlmModelSetting model, CancellationToken cancellationToken) =>
        (await repository.FindProviderAsync(model.ProviderId, cancellationToken))?.IsShared == true;

    public async Task<SetDefaultLlmModelResult> SetDefaultAsync(string modelId, CancellationToken cancellationToken)
    {
        var current = await repository.FindDefaultModelAsync(cancellationToken);
        if (current is { IsEnabled: true } && current.ModelId != modelId
            && await repository.FindProviderAsync(current.ProviderId, cancellationToken) is { IsShared: true, IsEnabled: true })
        {
            return SetDefaultLlmModelResult.ManagedElsewhere;
        }

        var model = await repository.FindModelAsync(modelId, cancellationToken);
        if (model is null)
        {
            return SetDefaultLlmModelResult.UnknownModel;
        }

        var provider = await repository.FindProviderAsync(model.ProviderId, cancellationToken);
        if (provider is null || !endpointPolicy.IsUsable(model, provider))
        {
            return SetDefaultLlmModelResult.ProviderNotReady;
        }

        return await repository.SetDefaultModelAsync(model.ModelId, cancellationToken)
            ? SetDefaultLlmModelResult.Done
            : SetDefaultLlmModelResult.UnknownModel;
    }
}
