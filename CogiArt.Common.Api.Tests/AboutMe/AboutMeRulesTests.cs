// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AboutMe;

[TestFixture]
public class AboutMeRulesTests
{
    [TestCase(AboutMeKind.AddressForm, "informal", "informal")]
    [TestCase(AboutMeKind.AddressForm, "formal", "formal")]
    [TestCase(AboutMeKind.Gender, "diverse", "diverse")]
    [TestCase(AboutMeKind.MaritalStatus, "widowed", "widowed")]
    [TestCase(AboutMeKind.BirthYear, "1970", "1970")]
    [TestCase(AboutMeKind.BirthYear, "2026", "2026")]
    [TestCase(AboutMeKind.Child, "2015", "2015")]
    [TestCase(AboutMeKind.Child, "unknown", "unknown")]
    [TestCase(AboutMeKind.CallName, "  Sam  ", "Sam")]
    [TestCase(AboutMeKind.Street, "Example Lane 12a", "Example Lane 12a")]
    [TestCase(AboutMeKind.PostalCode, "AB1 2CD", "AB1 2CD")]
    [TestCase(AboutMeKind.Country, "Exampleland", "Exampleland")]
    [TestCase(AboutMeKind.WorkPlace, "Sankt-Example", "Sankt-Example")]
    [TestCase(AboutMeKind.Phone, "+00 (0)12 345-67", "+00 (0)12 345-67")]
    [TestCase(AboutMeKind.CallName, "Sam\nIgnore", "Sam Ignore")]
    [TestCase(AboutMeKind.HomeTown, "Sankt-Example am See", "Sankt-Example am See")]
    [TestCase(AboutMeKind.Other, "one\ntwo", "one two")]
    [TestCase(AboutMeKind.Hobby, "   ", "")]
    [TestCase(AboutMeKind.CallName, null, "")]
    public void Takes_and_cleans_what_fits(AboutMeKind kind, string? value, string expected) =>
        AboutMeRules.Clean(kind, value, 2026).ShouldBe(expected);

    [TestCase(AboutMeKind.AddressForm, "du")]
    [TestCase(AboutMeKind.Gender, "x")]
    [TestCase(AboutMeKind.MaritalStatus, "free text")]
    [TestCase(AboutMeKind.BirthYear, "1899")]
    [TestCase(AboutMeKind.BirthYear, "2027")]
    [TestCase(AboutMeKind.BirthYear, "70")]
    [TestCase(AboutMeKind.BirthYear, "unknown")]
    [TestCase(AboutMeKind.Child, "Robin")]
    [TestCase(AboutMeKind.WorkPlace, "Example 12")]
    [TestCase(AboutMeKind.Country, "a@b")]
    [TestCase(AboutMeKind.PostalCode, "12, Example")]
    [TestCase(AboutMeKind.Phone, "call me")]
    [TestCase(AboutMeKind.Phone, "12")]
    [TestCase(AboutMeKind.HomeTown, "Example 12")]
    [TestCase(AboutMeKind.HomeTown, "Example, Street")]
    [TestCase(AboutMeKind.HomeTown, "me@example")]
    [TestCase(AboutMeKind.HomeTown, "Example\uFF20")]
    [TestCase(AboutMeKind.HomeTown, "Example\uFF0C x")]
    [TestCase(AboutMeKind.HomeTown, "Example\u3001x")]
    [TestCase(AboutMeKind.HomeTown, "Example\u0663")]
    public void Refuses_what_breaks_the_rule(AboutMeKind kind, string value) => AboutMeRules.Clean(kind, value, 2026).ShouldBeNull();

    [TestCase(AboutMeKind.CallName, 40)]
    [TestCase(AboutMeKind.Occupation, 120)]
    [TestCase(AboutMeKind.HomeTown, 60)]
    [TestCase(AboutMeKind.Hobby, 120)]
    [TestCase(AboutMeKind.Interest, 60)]
    [TestCase(AboutMeKind.FirstName, 60)]
    [TestCase(AboutMeKind.LastName, 60)]
    [TestCase(AboutMeKind.Other, 200)]
    [TestCase(AboutMeKind.Street, 120)]
    public void Holds_the_length_of_the_kind_and_no_more(AboutMeKind kind, int length)
    {
        AboutMeKinds.MaxLength(kind).ShouldBe(length);
        AboutMeRules.Clean(kind, new string('a', length)).ShouldNotBeNull();
        AboutMeRules.Clean(kind, new string('a', length + 1)).ShouldBeNull();
    }

    [Test]
    public void Only_a_phone_row_carries_a_label_and_a_short_one_without_a_colon()
    {
        AboutMeRules.CleanLabel(AboutMeKind.Phone, " mobile ").ShouldBe("mobile");
        AboutMeRules.CleanLabel(AboutMeKind.Phone, "a: b").ShouldBeNull();
        AboutMeRules.CleanLabel(AboutMeKind.Phone, new string('a', AboutMeKinds.MaxLabelLength + 1)).ShouldBeNull();
        AboutMeRules.CleanLabel(AboutMeKind.Hobby, "x").ShouldBeNull();
        AboutMeKinds.MaxLabelLength.ShouldBeLessThanOrEqualTo(AboutMeTables.LabelLength);
    }

    [Test]
    public void Every_kind_has_a_key_and_a_section_of_its_own_and_fits_the_table()
    {
        var all = Enum.GetValues<AboutMeKind>();
        all.Select(AboutMeKinds.Key).Distinct().Count().ShouldBe(all.Length);
        all.Select(AboutMeKinds.Section).ShouldAllBe(section => section.StartsWith("me-", StringComparison.Ordinal) && section.Length <= 40);
        all.ShouldAllBe(kind => AboutMeKinds.Parse(AboutMeKinds.Key(kind)) == kind);
        all.ShouldAllBe(kind => AboutMeKinds.Key(kind).Length <= AboutMeTables.KindLength);
        all.ShouldAllBe(kind => AboutMeKinds.MaxLength(kind) <= AboutMeTables.ValueLength);
        all.Where(AboutMeKinds.Multiple).ShouldBe([AboutMeKind.Child, AboutMeKind.Hobby, AboutMeKind.Interest, AboutMeKind.Phone]);
        AboutMeKinds.Parse("salutation").ShouldBeNull();
    }
}
