// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Common.Api.AppLink.Protocol;

namespace CogiArt.Common.Api.AppLink.SameMachine;

/// <summary>What proves that the source read the file: bound to its purpose, the link and the file's name.</summary>
internal static class AppLinkSameMachineProof
{
    private const string Purpose = "cogiart/app-link/v1/same-machine";

    internal static string Of(byte[] secret, Guid linkId, string id) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(
            secret, AppLinkFields.Join(AppLinkFields.Text(Purpose), linkId.ToByteArray(), AppLinkFields.Text(id))));
}
