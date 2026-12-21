// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Secrets;

/// <summary>
/// Protects stored secrets such as provider keys. <see cref="Unprotect"/> throws a
/// <see cref="System.Security.Cryptography.CryptographicException"/> when the value cannot be opened (other key ring or purpose).
/// </summary>
public interface ISecretProtector
{
    string Protect(string plainText);

    string Unprotect(string protectedText);
}