// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>The 200 of <see cref="SignInRoutes.Finish"/>: no session was opened, the present one was confirmed.</summary>
/// <param name="Kind">The wire text of the attempt's kind</param>
public sealed record SignInFinishAnswer(string Kind);
