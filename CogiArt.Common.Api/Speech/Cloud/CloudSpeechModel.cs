// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Cloud;

/// <summary>
/// One recognition model of a cloud provider.
/// </summary>
/// <param name="Id">The id of the choice, as it is stored</param>
/// <param name="ProviderId">The provider whose address and key the app hands over (<see cref="ICloudSpeechProviderSource"/>)</param>
/// <param name="ServiceName">The name the owner knows the provider by</param>
/// <param name="ApiModelId">The id of the model at the provider</param>
/// <param name="LanguageField">The form field the provider takes the language in</param>
public sealed record CloudSpeechModel(string Id, string ProviderId, string ServiceName, string ApiModelId, string LanguageField)
{
    /// <summary>What the owner agrees to: the provider and its model.</summary>
    public string ConsentName => $"{ServiceName} ({ApiModelId})";
}
