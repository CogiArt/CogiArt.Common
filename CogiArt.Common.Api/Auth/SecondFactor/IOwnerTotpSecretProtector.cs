// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>Encrypts and opens the owner's authenticator secret for the owner row.</summary>
public interface IOwnerTotpSecretProtector
{
    string Protect(string base32Secret);

    string Unprotect(string protectedSecret);
}