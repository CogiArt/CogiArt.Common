// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>
/// The checks and the material of the second factor, shared by sign-in, step-up, setup and removal (ported from the reference app). A
/// stored secret the key ring cannot open is treated as a wrong code and logged by the exception type only. Recovery codes are stored only
/// as password hashes of their normalized form; the codes in clear exist only in the one answer that shows them.
/// </summary>
/// <param name="secrets">Encrypts and opens the authenticator secret</param>
/// <param name="hasher">Hashes and checks the recovery codes</param>
/// <param name="factors">Reads the unused recovery codes</param>
/// <param name="options">The issuer name of the authenticator</param>
/// <param name="logger">Receives the exception type of a secret that could not be opened</param>
public sealed class OwnerSecondFactor(
    IOwnerTotpSecretProtector secrets,
    IOwnerPasswordHasher hasher,
    IOwnerSecondFactorRepository factors,
    IOptions<CogiArtCommonOptions> options,
    ILogger<OwnerSecondFactor> logger)
{
    /// <returns>The step the code belongs to, not yet stored; null when it is wrong, used already or no authenticator is set up</returns>
    public long? MatchTotp(OwnerAccount owner, string? code, DateTime nowUtc) => Match(owner, code, nowUtc, owner.TotpLastStep);

    /// <summary>True when the code is the authenticator's for this moment, whether it was used already or not.</summary>
    public bool IsTotpCode(OwnerAccount owner, string? code, DateTime nowUtc) => Match(owner, code, nowUtc, null) is not null;

    private long? Match(OwnerAccount owner, string? code, DateTime nowUtc, long? lastAcceptedStep)
    {
        if (!owner.HasTotp)
        {
            return null;
        }

        try
        {
            return Base32.TryDecode(secrets.Unprotect(owner.ProtectedTotpSecret!), out var secret)
                ? Totp.Match(secret, code, nowUtc, lastAcceptedStep)
                : null;
        }
        catch (CryptographicException exception)
        {
            logger.LogError("The authenticator secret could not be opened ({ExceptionType})", exception.GetType().Name);
            return null;
        }
    }

    public static long? MatchPending(string base32Secret, string? code, DateTime nowUtc) =>
        Base32.TryDecode(base32Secret, out var secret) ? Totp.Match(secret, code, nowUtc, null) : null;

    /// <returns>The unused stored code the typed one matches, or null</returns>
    public async Task<OwnerRecoveryCode?> MatchRecoveryCodeAsync(string? typed, CancellationToken cancellationToken)
    {
        var code = RecoveryCodes.Normalize(typed);
        if (code is null)
        {
            return null;
        }

        foreach (var stored in await factors.ListUnusedRecoveryCodesAsync(cancellationToken))
        {
            if (hasher.Verify(stored.CodeHash, code) != OwnerPasswordCheck.Wrong)
            {
                return stored;
            }
        }

        return null;
    }

    /// <summary>A new secret for a set-up, with an enrolment id when the first setup must name it.</summary>
    public static PendingTotpEnrolment NewEnrolment(DateTime expiresUtc, bool withEnrolmentId) =>
        new(
            Base32.Encode(Totp.NewSecret()),
            expiresUtc,
            withEnrolmentId ? Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(TotpDefaults.EnrolmentIdBytes)) : null);

    public string OtpAuthUri(string base32Secret) => Totp.OtpAuthUri(options.Value.Auth.TotpIssuer, base32Secret);

    public string Protect(string base32Secret) => secrets.Protect(base32Secret);

    public NewRecoveryCodes NewRecoveryCodes(DateTime nowUtc)
    {
        var plain = RecoveryCodes.Generate();
        var rows = plain
            .Select(code => new OwnerRecoveryCode
            {
                Id = Guid.NewGuid(),
                OwnerId = SingleOwnerId.OwnerId,
                CodeHash = hasher.Hash(RecoveryCodes.Normalize(code)!),
                CreatedUtc = nowUtc,
            })
            .ToList();
        return new NewRecoveryCodes(plain, rows);
    }
}