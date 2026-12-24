// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.PairTool;

/// <summary>What the tool ends with. 1, 2, 4, 5 and 9 mean the same as in the pairing commands and are passed on from the side that refused.</summary>
internal static class PairToolExitCodes
{
    internal const int Paired = 0;
    internal const int Failed = 1;
    internal const int Usage = 2;

    /// <summary>A program could not be started.</summary>
    internal const int NotStarted = 3;
    internal const int NotReady = 4;
    internal const int NoCode = 5;

    /// <summary>The pairing failed and the offer could not be taken back: the house may hold a connection the app does not use.</summary>
    internal const int NotTakenBack = 6;

    /// <summary>A program did not end in time, or the run was stopped.</summary>
    internal const int Stopped = 7;
    internal const int NoSuchSide = 9;

    /// <param name="exitCode">What a pairing command ended with, not 0</param>
    internal static int Of(int exitCode) => exitCode is Usage or NotReady or NoCode or NoSuchSide ? exitCode : Failed;
}
