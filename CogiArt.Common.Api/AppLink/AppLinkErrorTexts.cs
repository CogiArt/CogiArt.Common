// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// The problem titles of the AppLink routes. They name the rule only and never repeat a submitted value.
/// </summary>
public static class AppLinkErrorTexts
{
    public const string SettingsLockedTitle = "appLinkSettingsLocked";
    public const string IsLinkedTitle = "appLinkIsLinked";
    public const string UnknownSectionTitle = "appLinkUnknownSection";
    public const string UnknownAppTitle = "appLinkUnknownApp";
    public const string AlreadyConnectedTitle = "appLinkAlreadyConnected";
    public const string CodeNotValidTitle = "appLinkCodeNotValid";
    public const string CodeRefusedTitle = "appLinkCodeRefused";
    public const string SourceUnreachableTitle = "appLinkSourceUnreachable";
    public const string SourceAnswerNotValidTitle = "appLinkSourceAnswerNotValid";
    public const string NotConnectedTitle = "appLinkNotConnected";
    public const string PreviewOutdatedTitle = "appLinkPreviewOutdated";
    public const string BusyTitle = "appLinkBusy";
    public const string OwnProvidersTitle = "appLinkOwnProviders";
    public const string NothingChosenTitle = "appLinkNothingChosen";
    public const string ApplyFailedTitle = "appLinkApplyFailed";
    public const string MaskKindsChangedTitle = "appLinkMaskKindsChanged";
    public const string BodyKey = "$";

    public const string BodyNotValid = "The body is not a valid JSON request.";
}
