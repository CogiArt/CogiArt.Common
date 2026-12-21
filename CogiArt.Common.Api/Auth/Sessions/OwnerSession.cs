// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;

namespace CogiArt.Common.Api.Auth.Sessions;

/// <summary>
/// One signed-in device of the owner, in <c>owner_session</c>. Only the lower-case hex SHA-256 of the random session id in the cookie is
/// stored (<see cref="TokenHash"/>), never the id itself. A session is active while it is not revoked, was used within the idle time and
/// is younger than the absolute limit: <see cref="IsActiveAt"/> and <see cref="ActiveAt"/> are the one rule for that (an end that equals
/// the moment counts as ended). <see cref="AuthenticatedUtc"/> is the last real sign-in or step-up, the base of the freshness. The device
/// is named from a closed vocabulary only. <see cref="RecoveryRestricted"/> is set when the session is opened and never changes: true for
/// a sign-in with a recovery code (or what an app's own sign-in way opens as such); it is never derived from <see cref="AuthMethod"/>,
/// which setting up an authenticator rewrites (see <c>KcRecoveryRestriction</c>). The string form names the type and the sign-in method only.
/// </summary>
public class OwnerSession
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    [MaxLength(AuthFieldLimits.SessionTokenHashLength)]
    public string TokenHash { get; set; } = string.Empty;

    public OwnerAuthMethod AuthMethod { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime LastSeenUtc { get; set; }

    public DateTime AuthenticatedUtc { get; set; }

    public bool RecoveryRestricted { get; set; }

    public DateTime IdleExpiresUtc { get; set; }

    public DateTime AbsoluteExpiresUtc { get; set; }

    public DevicePlatform DevicePlatform { get; set; }

    public DeviceBrowser DeviceBrowser { get; set; }

    [MaxLength(AuthFieldLimits.IpAddressLength)]
    public string? CreatedIp { get; set; }

    public DateTime? RevokedUtc { get; set; }

    /// <param name="nowUtc">The moment the state is taken at</param>
    public bool IsActiveAt(DateTime nowUtc) => RevokedUtc is null && IdleExpiresUtc > nowUtc && AbsoluteExpiresUtc > nowUtc;

    /// <summary>The query form of <see cref="IsActiveAt"/>.</summary>
    /// <param name="nowUtc">The moment the state is taken at</param>
    public static Expression<Func<OwnerSession, bool>> ActiveAt(DateTime nowUtc) =>
        session => session.RevokedUtc == null && session.IdleExpiresUtc > nowUtc && session.AbsoluteExpiresUtc > nowUtc;

    public override string ToString() => $"{nameof(OwnerSession)} {AuthMethod}";
}