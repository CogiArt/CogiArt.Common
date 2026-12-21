// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Common.Api.Auth.Sessions;

namespace CogiArt.Common.Api.Auth.SignInLog;

/// <summary>
/// One row of the sign-in log, in <c>sign_in_event</c>: when, what, how it ended, the sign-in method when one applies, the client address,
/// the device in the closed vocabulary and the session the step concerns. It never holds a password, a code, a token, a session id of a
/// cookie or a User-Agent. The session is a plain value without a foreign key, so the log outlives swept sessions and an owner reset.
/// </summary>
public class SignInEvent
{
    public Guid Id { get; set; }

    public DateTime OccurredUtc { get; set; }

    public SignInEventKind Kind { get; set; }

    public SignInEventOutcome Outcome { get; set; }

    public OwnerAuthMethod? Method { get; set; }

    [MaxLength(AuthFieldLimits.IpAddressLength)]
    public string? Ip { get; set; }

    public DevicePlatform DevicePlatform { get; set; }

    public DeviceBrowser DeviceBrowser { get; set; }

    public Guid? SessionId { get; set; }
}