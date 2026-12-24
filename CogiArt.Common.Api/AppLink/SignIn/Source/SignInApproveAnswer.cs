// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>
/// The answer of <see cref="SignInRoutes.Approve"/> and <see cref="SignInRoutes.ApproveFresh"/>. The release value is only given with done; not a record, so nothing prints it.
/// </summary>
public sealed class SignInApproveAnswer
{
    public string Status { get; init; } = SignInApproveStatuses.Refused;

    public string? Release { get; init; }

    /// <summary>Where a plain browser takes the release: the return origin stored with the link and the fixed page.</summary>
    public string? ReturnAddress { get; init; }

    /// <summary>A hint for the page: the yes comes from an emergency sign-in, which not every app can hold. Left out unless true.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Restricted { get; init; }

    /// <summary>The name the app was paired with, only given with ask.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AppName { get; init; }

    /// <summary>One of <see cref="SignInApproveReasons"/>, only given with refused.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Reason { get; init; }

    internal static SignInApproveAnswer Refused(string reason = SignInApproveReasons.NotAllowed) => new() { Reason = reason };
}
