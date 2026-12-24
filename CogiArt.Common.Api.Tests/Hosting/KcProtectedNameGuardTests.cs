// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>What <see cref="KcProtectedNameGuard"/> lets pass and what it reports, one statement at a time.</summary>
[TestFixture]
public class KcProtectedNameGuardTests
{
    private const string FileName = "src/Rows/Writer.cs";

    [TestCase("row.ProtectedKey = protector.Protect(key);")]
    [TestCase("this.TokenProtected = _protector!.Protect(key);")]
    [TestCase("row.ProtectedKey ??= protector.Protect(key);")]
    [TestCase("row.ProtectedKey =protector.Protect(key);")]
    [TestCase("if (key.Length == 0) { return; } row.ProtectedKey = protector\n    .Protect(key);")]
    [TestCase("var row = new Row { Id = 1, ProtectedKey = key is null ? null : protector.Protect(key) };")]
    [TestCase("row.ProtectedKey = (a >= b && a == c) ? protector.Protect(key) : row.ProtectedKey;")]
    [TestCase("row.ProtectedKey = Convert.ToBase64String(Services(a, b).Get<IProtector>().Protect(key));")]
    [TestCase("string Protect(string value);")]
    [TestCase("public byte[]? Protect(byte[] value);")]
    [TestCase("public Task<string> Protect(string value);")]
    [TestCase("// row.Key = protector.Protect(key);")]
    [TestCase("/* protector.Protect(key) */ var text = \"protector.Protect(key)\";")]
    [TestCase("var key = protector.Unprotect(row.ProtectedKey);")]
    [TestCase("var link = \"http://example.org\"; row.ProtectedKey = protector.Protect(key);")]
    public void A_target_named_protected_and_what_is_no_call_pass(string code) => Problems(code).ShouldBeEmpty();

    [TestCase("row.Key = protector.Protect(key);")]
    [TestCase("row.UnprotectedKey = protector.Protect(key);")]
    [TestCase("row.IsProtected == protector.Protect(key);")]
    [TestCase("var protectedKey = protector.Protect(key);")]
    [TestCase("var keyProtected = protector.Protect(key);")]
    [TestCase("string ProtectedKey = protector.Protect(key);")]
    [TestCase("return protector.Protect(key);")]
    [TestCase("return Protect(key);")]
    [TestCase("public string Hide(string key) => protector.Protect(key);")]
    [TestCase("await store.SaveAsync(id, protector.Protect(key));")]
    [TestCase("row.ProtectedKey = Shorten(protector.Protect(key));")]
    [TestCase("row.Set(ProtectedKey, protector.Protect(key));")]
    [TestCase("var row = new Row { ProtectedKey = old, Key = protector.Protect(key) };")]
    [TestCase("row.Key = row.ProtectedKey = protector.Protect(key);")]
    [TestCase("row.ProtectedKeys = keys.Select(protector.Protect).ToList();")]
    [TestCase("row.ProtectedKeys = keys.Select(key => protector.Protect(key)).ToList();")]
    [TestCase("row.ProtectedKey = $\"v1:{protector.Protect(key)}\";")]
    [TestCase("protector.Protect(key);")]
    public void Everything_else_is_a_finding(string code) => Problems(code).ShouldHaveSingleItem().ShouldStartWith($"{FileName}:1 ");

    [Test]
    public void A_finding_names_its_line_and_code() =>
        Problems("line();\n\n    row.Key = protector.Protect(key);\n").ShouldHaveSingleItem()
            .ShouldBe($"{FileName}:3 protects a value whose target is not named Protected: row.Key = protector.Protect(key);");

    [TestCase("Rows/Writer.cs", "row.Key =", "written nowhere", 0)]
    [TestCase("Rows/Writer.cs", "row.Key =", " ", 1)]
    [TestCase("Rows/Writer.cs", "row.Other =", "written nowhere", 2)]
    [TestCase("ows/Writer.cs", "row.Key =", "written nowhere", 2)]
    [TestCase("Rows/Writer.cs", "", "written nowhere", 2)]
    public void An_exception_needs_its_call_and_a_reason(string file, string code, string reason, int problems) =>
        Problems("row.Key = protector.Protect(key);", new KcProtectedNameException(file, code, reason)).Count.ShouldBe(problems);

    [Test]
    public void An_exception_covers_one_call_only() =>
        Problems("row.Key = protector.Protect(a);\nrow.Key = protector.Protect(b);", new KcProtectedNameException("Writer.cs", "row.Key =", "why"))
            .ShouldHaveSingleItem().ShouldContain("fits 2 calls");

    private static IReadOnlyList<string> Problems(string code, params KcProtectedNameException[] exceptions) =>
        KcProtectedNameGuard.Problems(new Dictionary<string, string> { [FileName.Replace('/', '\\')] = code }, exceptions);
}
