// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>Whether a reset of the sign-in still stands among the newest rows of the log: the one thing told of it without a proof.</summary>
/// <param name="Reset">True while it does</param>
public sealed record SignInResetState(bool Reset);
