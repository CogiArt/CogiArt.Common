// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Tests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// Owner and recovery-code rows written with Auditus' column names and Auditus' hashes (raw SQL, as its database holds them) are read by
/// the library: a code as Auditus showed it (any case, with or without the separator) matches its row, is used once, and never again.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ReferenceAppRecoveryCodeTests
{
    private const string InsertOwner =
        "INSERT INTO owner_account (id, password_hash, created_utc, password_changed_utc) VALUES ({0}, {1}, {2}, {2})";

    private const string InsertCode =
        "INSERT INTO owner_recovery_code (id, owner_id, code_hash, created_utc, used_utc) VALUES ({0}, {1}, {2}, {3}, NULL)";

    private const int UsedIndex = 3;
    private const string Separator = "-";

    private ReferenceAppAuthFixture _fixture = null!;
    private AuthTestDbContext _context = null!;
    private OwnerSecondFactorRepository<AuthTestDbContext> _repository = null!;
    private OwnerSecondFactor _check = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _fixture = ReferenceAppAuthFixture.Load();
        _context = TestDatabase.CreateAuthContext();
        await _context.Database.ExecuteSqlRawAsync(InsertOwner, SingleOwnerId.OwnerId, _fixture.PasswordHash, _fixture.InstantUtc);
        foreach (var row in _fixture.RecoveryCodeRows)
        {
            await _context.Database.ExecuteSqlRawAsync(InsertCode, row.Id, row.OwnerId, row.CodeHash, row.CreatedUtc);
        }

        _repository = new OwnerSecondFactorRepository<AuthTestDbContext>(_context);
        _check = new OwnerSecondFactor(
            Substitute.For<IOwnerTotpSecretProtector>(),
            new AspNetOwnerPasswordHasher(),
            _repository,
            Options.Create(new CogiArtCommonOptions()),
            NullLogger<OwnerSecondFactor>.Instance);
    }

    [TearDown]
    public void TearDown() => _context.Dispose();

    [Test]
    public async Task A_reference_code_matches_its_row_and_is_used_once()
    {
        var typed = _fixture.RecoveryCodesPlain[UsedIndex].ToLowerInvariant();
        var expected = _fixture.RecoveryCodeRows[UsedIndex].Id;

        var matched = (await _check.MatchRecoveryCodeAsync(typed, CancellationToken.None)).ShouldNotBeNull();
        matched.Id.ShouldBe(expected);

        (await UseAsync(expected)).ShouldBeTrue();
        (await UseAsync(expected)).ShouldBeFalse();
        (await _check.MatchRecoveryCodeAsync(typed, CancellationToken.None)).ShouldBeNull();
        (await _repository.ListUnusedRecoveryCodesAsync(CancellationToken.None)).Count.ShouldBe(RecoveryCodeDefaults.Count - 1);
    }

    private async Task<bool> UseAsync(Guid id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var used = await RecoveryCodeUse.TryUseAsync(
            _context, id, _fixture.InstantUtc, new SignInDevice(DevicePlatform.Unknown, DeviceBrowser.Other, null));
        await transaction.CommitAsync();
        return used is not null;
    }

    [Test]
    public async Task Every_other_reference_code_still_matches_without_its_separator()
    {
        (await UseAsync(_fixture.RecoveryCodeRows[UsedIndex].Id)).ShouldBeTrue();

        for (var index = 0; index < _fixture.RecoveryCodesPlain.Count; index++)
        {
            var typed = _fixture.RecoveryCodesPlain[index].Replace(Separator, string.Empty, StringComparison.Ordinal);
            var matched = await _check.MatchRecoveryCodeAsync(typed, CancellationToken.None);
            if (index == UsedIndex)
            {
                matched.ShouldBeNull();
            }
            else
            {
                matched.ShouldNotBeNull().Id.ShouldBe(_fixture.RecoveryCodeRows[index].Id);
            }
        }
    }
}
