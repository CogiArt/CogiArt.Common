// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Pairing;

/// <summary>
/// Ends every open pairing code at once; called by the owner's sign-in steps (password change, authenticator set-up or removal, owner
/// reset) at the moment they revoke the devices. Registered only with the Devices area on.
/// </summary>
public interface IPairingCodeRevoker
{
    /// <returns>How many codes were still open (waiting or being used)</returns>
    int EndAll();
}
