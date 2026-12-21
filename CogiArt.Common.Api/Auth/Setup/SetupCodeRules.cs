// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Setup;

/// <summary>
/// The one-time setup code (the reference app's rules): <see cref="Length"/> characters from <see cref="Alphabet"/> (32 symbols, 80 bits),
/// shown in groups of <see cref="GroupLength"/> separated by <see cref="GroupSeparator"/>; spaces and separators are ignored and letters
/// may be typed in lower case. It stays the same until the setup is done, also across restarts (kept in the code file), at most
/// <see cref="MaxAgeDays"/> days; after <see cref="MaxFailedAttempts"/> wrong codes every check is refused for <see cref="BlockMinutes"/>
/// minutes (one window for all callers). The code never goes to the log; the app's command line switch <see cref="LinkSwitch"/> shows it
/// as the setup link.
/// </summary>
public static class SetupCodeRules
{
    public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    public const int Length = 16;
    public const int GroupLength = 4;
    public const char GroupSeparator = '-';
    public const int MaxInputLength = 64;
    public const int MaxFailedAttempts = 6;
    public const int BlockMinutes = 15;
    public const int MaxAgeDays = 7;
    public const string TemporaryFileSuffix = ".tmp";
    public const string LinkSwitch = "--setup-link";
    public const string LinkFragment = "#code=";
}