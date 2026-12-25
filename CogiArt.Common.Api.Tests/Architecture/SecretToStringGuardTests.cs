// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using CogiArt.Common.Api.Mcp.Tokens;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Architecture;

/// <summary>
/// No record of the library, private and nested ones included, prints a secret: for every stored string property whose name ends in one
/// of <see cref="SecretEndings"/>, <c>ToString()</c> must not contain its value. A record with such a member writes its own
/// <c>PrintMembers</c> or <c>ToString</c>. Collections and byte arrays are not looked at: a record prints them by their type name only.
/// </summary>
[TestFixture]
public class SecretToStringGuardTests
{
    private const string Marker = "secret-value-marker";
    private const string PrintMembers = "PrintMembers";
    private const string TokenLineRecord = "Content";
    private const string BackingFieldFormat = "<{0}>k__BackingField";
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly string[] SecretEndings = ["Password", "Token", "Secret", "Code", "PlainKey", "ApiKey", "Verifier"];

    [Test]
    public void No_record_of_the_library_prints_a_secret() =>
        typeof(McpAppTokenLine).Assembly.GetTypes().SelectMany(PrintedSecrets).ShouldBeEmpty();

    [Test]
    public void The_check_finds_a_private_record_that_prints_its_secret_and_passes_one_that_does_not()
    {
        PrintedSecrets(typeof(PrintingSample)).Count().ShouldBe(1);
        PrintedSecrets(typeof(SilentSample)).ShouldBeEmpty();
    }

    [Test]
    public void The_record_of_the_token_line_prints_its_id_and_never_its_token()
    {
        var id = Guid.NewGuid();
        var record = typeof(McpAppTokenLine).GetNestedType(TokenLineRecord, BindingFlags.NonPublic).ShouldNotBeNull();

        var content = Activator.CreateInstance(record, id, Marker, DateTime.UnixEpoch).ShouldNotBeNull();

        content.ToString().ShouldBe($"{TokenLineRecord} {{ Id = {id} }}");
    }

    private static IEnumerable<string> PrintedSecrets(Type type) =>
        !IsRecord(type) || type.IsAbstract || type.ContainsGenericParameters
            ? []
            : type.GetProperties(AnyInstance)
                .Where(property => property.PropertyType == typeof(string)
                                   && SecretEndings.Any(ending => property.Name.EndsWith(ending, StringComparison.Ordinal))
                                   && Prints(type, property))
                .Select(property => $"{type.FullName}.{property.Name}");

    private static bool IsRecord(Type type) =>
        type.GetMethod(PrintMembers, AnyInstance | BindingFlags.DeclaredOnly, [typeof(StringBuilder)]) is not null;

    private static bool Prints(Type type, PropertyInfo property)
    {
        if (property.DeclaringType!.GetField(string.Format(BackingFieldFormat, property.Name), AnyInstance) is not { } field)
        {
            return false;
        }

        var instance = RuntimeHelpers.GetUninitializedObject(type);
        field.SetValue(instance, Marker);
        return instance.ToString()!.Contains(Marker, StringComparison.Ordinal);
    }

    private sealed record PrintingSample(string Token);

    private sealed record SilentSample(string Token)
    {
        public override string ToString() => nameof(SilentSample);
    }
}
