// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>When the owner last signed out everywhere (one row), for a source that uses the library's Auth area.</summary>
public class SignInSignOutMark
{
    public const int SingleId = 1;

    public int Id { get; set; }

    public DateTime OccurredUtc { get; set; }
}
