// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>Whether a connected app may use the sign-in.</summary>
public sealed record SignInRightAnswer(bool Allowed);
