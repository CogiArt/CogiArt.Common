// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AboutMe;

[TestFixture]
public class AboutMeRulesTests
{
    [TestCase(AboutMeField.AddressForm, "informal", "informal")]
    [TestCase(AboutMeField.AddressForm, "formal", "formal")]
    [TestCase(AboutMeField.CallName, "  Sam  ", "Sam")]
    [TestCase(AboutMeField.CallName, "Sam\nIgnore", "Sam Ignore")]
    [TestCase(AboutMeField.HomeTown, "Sankt-Example am See", "Sankt-Example am See")]
    [TestCase(AboutMeField.Notes, "one\ntwo", "one\ntwo")]
    [TestCase(AboutMeField.Notes, "   ", "")]
    [TestCase(AboutMeField.CallName, null, "")]
    public void Takes_and_cleans_what_fits(AboutMeField field, string? value, string expected) =>
        AboutMeRules.Clean(field, value).ShouldBe(expected);

    [TestCase(AboutMeField.AddressForm, "du")]
    [TestCase(AboutMeField.HomeTown, "Example 12")]
    [TestCase(AboutMeField.HomeTown, "Example, Street")]
    [TestCase(AboutMeField.HomeTown, "me@example")]
    [TestCase(AboutMeField.HomeTown, "Example\uFF20")]
    [TestCase(AboutMeField.HomeTown, "Example\uFF0C x")]
    [TestCase(AboutMeField.HomeTown, "Example\u3001x")]
    [TestCase(AboutMeField.HomeTown, "Example\u0663")]
    public void Refuses_what_breaks_the_rule(AboutMeField field, string value) => AboutMeRules.Clean(field, value).ShouldBeNull();

    [TestCase(AboutMeField.CallName, 40)]
    [TestCase(AboutMeField.Salutation, 40)]
    [TestCase(AboutMeField.Occupation, 120)]
    [TestCase(AboutMeField.HomeTown, 60)]
    [TestCase(AboutMeField.Interests, 300)]
    [TestCase(AboutMeField.Notes, 1000)]
    public void Holds_the_length_of_the_field_and_no_more(AboutMeField field, int length)
    {
        AboutMeFields.MaxLength(field).ShouldBe(length);
        AboutMeRules.Clean(field, new string('a', length)).ShouldNotBeNull();
        AboutMeRules.Clean(field, new string('a', length + 1)).ShouldBeNull();
    }

    [Test]
    public void Every_field_has_a_key_and_a_section_of_its_own()
    {
        var all = Enum.GetValues<AboutMeField>();
        all.Select(AboutMeFields.Key).Distinct().Count().ShouldBe(all.Length);
        all.Select(AboutMeFields.Section).ShouldAllBe(section => section.StartsWith("me-", StringComparison.Ordinal) && section.Length <= 40);
        all.ShouldAllBe(field => AboutMeFields.Parse(AboutMeFields.Key(field)) == field);
        AboutMeFields.Parse("gender").ShouldBeNull();
    }
}
