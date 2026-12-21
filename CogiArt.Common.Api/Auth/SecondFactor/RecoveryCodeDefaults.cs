// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>
/// The recovery codes (the reference app's values): <see cref="Count"/> codes of <see cref="Length"/> characters drawn uniformly from
/// <see cref="Alphabet"/> (no 0, 1, I, L, O, U; about 49 bits per code), shown in two groups of <see cref="GroupLength"/> joined by
/// <see cref="GroupSeparator"/>; a typed code is at most <see cref="InputLength"/> characters, case, spaces and separators do not matter.
/// </summary>
public static class RecoveryCodeDefaults
{
    public const int Count = 10;
    public const int Length = 10;
    public const int GroupLength = 5;
    public const char GroupSeparator = '-';
    public const int InputLength = 32;
    public const string Alphabet = "23456789ABCDEFGHJKMNPQRSTVWXYZ";
}