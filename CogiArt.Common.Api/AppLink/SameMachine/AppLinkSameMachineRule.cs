// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Endpoints;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink.SameMachine;

/// <summary>
/// Whether a linked app asks for the proof and whether a source answers it. A server is not the owner's computer, and a request that
/// came through a proxy tells nothing about where it started.
/// </summary>
internal static class AppLinkSameMachineRule
{
    internal static bool MayAsk(bool serverMode, string sourceAddress) =>
        !serverMode && AppLinkHostRule.IsThisMachine(sourceAddress);

    internal static bool MayAnswer(bool serverMode, HttpContext context) => !serverMode && KcThisComputerRequest.Is(context);
}
