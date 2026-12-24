// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Xml.Linq;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The revocations a key ring repository holds, read the way the framework applies them: a revocation names one key, or
/// <c>*</c> for every key created before its date.
/// </summary>
/// <param name="elements">All elements of the repository</param>
internal sealed class KcKeyRevocations(IReadOnlyCollection<XElement> elements)
{
    private const string RevocationElement = "revocation";
    private const string RevocationDateElement = "revocationDate";
    private const string KeyElement = "key";
    private const string IdAttribute = "id";
    private const string AllKeys = "*";

    private readonly HashSet<Guid> _ids = elements
        .Where(element => element.Name.LocalName == RevocationElement)
        .Select(element => Guid.TryParse(RevokedId(element), out var id) ? id : (Guid?)null)
        .OfType<Guid>()
        .ToHashSet();

    private readonly DateTimeOffset _allBefore = elements
        .Where(element => element.Name.LocalName == RevocationElement && RevokedId(element) == AllKeys)
        .Select(element => Date(element, RevocationDateElement) ?? DateTimeOffset.MinValue)
        .DefaultIfEmpty(DateTimeOffset.MinValue)
        .Max();

    /// <param name="key">A key element of the repository</param>
    /// <param name="created">The key's creation date</param>
    public bool Covers(XElement key, DateTimeOffset created) =>
        created < _allBefore || (Guid.TryParse((string?)key.Attribute(IdAttribute), out var id) && _ids.Contains(id));

    /// <param name="element">The element</param>
    /// <param name="name">The child that holds the date</param>
    public static DateTimeOffset? Date(XElement element, string name) =>
        DateTimeOffset.TryParse(
            element.Elements().FirstOrDefault(child => child.Name.LocalName == name)?.Value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var date)
            ? date
            : null;

    private static string? RevokedId(XElement revocation) =>
        (string?)revocation.Elements().FirstOrDefault(child => child.Name.LocalName == KeyElement)?.Attribute(IdAttribute);
}
