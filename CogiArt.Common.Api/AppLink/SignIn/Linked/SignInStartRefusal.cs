// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>The 409 answer of <see cref="SignInRoutes.Start"/>.</summary>
/// <param name="Reason">One of <see cref="SignInStartReasons"/></param>
public sealed record SignInStartRefusal(string Reason);
