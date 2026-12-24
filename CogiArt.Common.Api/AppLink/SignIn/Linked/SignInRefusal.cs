// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>The 409 of <see cref="SignInRoutes.Start"/> and <see cref="SignInRoutes.Finish"/>.</summary>
/// <param name="Reason">One of <see cref="SignInStartReasons"/> or <see cref="SignInFinishReasons"/></param>
public sealed record SignInRefusal(string Reason);
