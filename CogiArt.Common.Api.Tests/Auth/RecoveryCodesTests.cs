// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.SecondFactor;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>Ten different codes of ten characters from the alphabet without look-alikes, shown in two groups; typing is forgiving.</summary>
[TestFixture]
public class RecoveryCodesTests
{
    [Test]
    public void Ten_different_codes_in_two_groups_are_made()
    {
        var codes = RecoveryCodes.Generate();

        codes.Count.ShouldBe(10);
        codes.Distinct().Count().ShouldBe(10);
        codes.ShouldAllBe(code => code.Length == 11 && code[5] == '-');
        codes.SelectMany(code => code.Replace("-", string.Empty)).ShouldAllBe(character => RecoveryCodeDefaults.Alphabet.Contains(character));
    }

    [TestCase("abcde-fghjk", "ABCDEFGHJK")]
    [TestCase(" ABCDE FGHJK ", "ABCDEFGHJK")]
    [TestCase("ABCDE-FGHJ0", null)]
    [TestCase("ABCDE-FGHJ", null)]
    [TestCase(null, null)]
    public void Typing_is_normalized(string? typed, string? expected) => RecoveryCodes.Normalize(typed).ShouldBe(expected);
}