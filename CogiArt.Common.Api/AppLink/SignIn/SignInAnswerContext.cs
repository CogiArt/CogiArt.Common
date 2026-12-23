// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Protocol;

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// The question a sealed answer belongs to; both sides bind all of it into the associated data. A collection has no session
/// reference yet. A status question for a session that did not come from the source has a fresh random attempt id, the kind open
/// and no session reference.
/// </summary>
public sealed class SignInAnswerContext
{
    private readonly byte[] requestNumber;

    /// <param name="linkId">The link</param>
    /// <param name="kind">The kind of the attempt</param>
    /// <param name="attemptId">The attempt the yes or the session came from</param>
    /// <param name="sessionReference">The session asked about, or null</param>
    /// <param name="requestNumber">The fresh number of this one request</param>
    public SignInAnswerContext(Guid linkId, SignInKind kind, Guid attemptId, string? sessionReference, byte[] requestNumber)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (sessionReference is not null && !SignInSessionReference.IsValid(sessionReference))
        {
            throw new ArgumentException("Not a session reference.", nameof(sessionReference));
        }

        if (requestNumber.Length != AppLinkProtocol.RequestNumberBytes)
        {
            throw new ArgumentException("Not a request number.", nameof(requestNumber));
        }

        LinkId = linkId;
        Kind = kind;
        AttemptId = attemptId;
        SessionReference = sessionReference;
        this.requestNumber = [.. requestNumber];
    }

    public Guid LinkId { get; }

    public SignInKind Kind { get; }

    public Guid AttemptId { get; }

    public string? SessionReference { get; }

    internal byte[] RequestNumber => requestNumber;
}
