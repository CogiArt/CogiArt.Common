// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>Gives <see cref="SignInTestLink"/> the database context of whatever source a test started.</summary>
/// <param name="context">The source's context</param>
internal sealed class SignInSourceTestDbContextAccessor(DbContext context)
{
    internal DbContext Context { get; } = context;
}
