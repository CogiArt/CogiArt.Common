// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Secrets;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// Stored keys are protected with the app's Data Protection key ring under the purpose the app names; a value protected under one
/// purpose never opens under another, and the protector prints nothing of its state.
/// </summary>
[TestFixture]
public class DataProtectionSecretProtectorTests
{
    private const string Secret = "sk-test-0123456789";

    private readonly IDataProtectionProvider _provider = new EphemeralDataProtectionProvider();

    [Test]
    public void A_key_comes_back_after_a_round_trip()
    {
        var protector = Create("purpose-a");

        var protectedValue = protector.Protect(Secret);

        protectedValue.ShouldNotContain(Secret);
        protector.Unprotect(protectedValue).ShouldBe(Secret);
    }

    [Test]
    public void A_value_protected_under_another_purpose_does_not_open()
    {
        var protectedValue = Create("purpose-a").Protect(Secret);

        Should.Throw<CryptographicException>(() => Create("purpose-b").Unprotect(protectedValue));
    }

    [Test]
    public void The_protector_prints_no_state()
    {
        var protector = Create("purpose-a");
        protector.Protect(Secret);

        var text = protector.ToString() ?? string.Empty;

        text.ShouldNotContain("purpose-a");
        text.ShouldNotContain(Secret);
    }

    private DataProtectionSecretProtector Create(string purpose) =>
        new(_provider, Options.Create(new CogiArtCommonOptions { Llm = new() { SecretPurpose = purpose } }));
}