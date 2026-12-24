// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Architecture;

/// <summary>The library's own <c>Protect</c> calls, so that <see cref="KcProtectedDataCheck"/> finds what the library stores.</summary>
[TestFixture]
public class ProtectedNameGuardTests
{
    private const string PassedOn = "a wrapper of the protector; its callers are scanned themselves";

    private static readonly KcProtectedNameException[] Exceptions =
    [
        new("AppLink/AppLinkSecretProtector.cs", "Protect(secret)", PassedOn),
        new("Auth/SecondFactor/DataProtectionOwnerTotpSecretProtector.cs", "Protect(base32Secret)", PassedOn),
        new("Auth/SecondFactor/OwnerSecondFactor.cs", "Protect(base32Secret)", PassedOn),
        new("Llm/Secrets/DataProtectionSecretProtector.cs", "Protect(plainText)", PassedOn),
        new("McpClient/Service/McpClientTokenProtector.cs", "Protect(token)", PassedOn),
        new("AppLink/Source/AppLinkSourceService.cs", "ActivateAsync(", "stored as AppLinkClient.ProtectedLinkKey"),
        new("Auth/Endpoints/SecondFactorEndpoints.cs", "Protect(enrolment.Base32Secret)", "stored as OwnerAccount.ProtectedTotpSecret"),
        new("Core/Audit/KcAuditKeyring.cs", "AddOrGetAsync(", "stored as the ProtectedKey of the area's audit key row"),
        new("Core/Audit/KcAuditKeyring.cs", "ReplaceAsync(", "stored as the ProtectedKey of the area's audit key row"),
        new("Hosting/KcKeyRingCheck.cs", "Protect(probe)", "a probe, never stored"),
    ];

    [Test]
    public void Every_protected_value_of_the_library_goes_to_a_column_named_protected() =>
        KcProtectedNameGuard.Problems(
                RepositoryPaths.LibrarySourceFiles().ToDictionary(RepositoryPaths.Relative, File.ReadAllText), Exceptions)
            .ShouldBeEmpty();
}
