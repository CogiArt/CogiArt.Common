// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.PairTool;

/// <summary>
/// The switches and marks of the pairing commands. The tool does not reference the library, so that an installer carries a small
/// program; a test compares them with the library's.
/// </summary>
internal static class PairingWords
{
    internal const string OfferSwitch = "--pair-offer";
    internal const string ReturnOriginSwitch = "--return-origin";
    internal const string LinkSwitch = "--link-to-house";
    internal const string WithdrawSwitch = "--withdraw-pairing";
    internal const string CodeMark = "cogiart-pairing-code:";
    internal const string OfferMark = "cogiart-pairing-offer:";
}
