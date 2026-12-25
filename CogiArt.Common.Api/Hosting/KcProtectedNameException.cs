// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>One <c>Protect</c> call an app accepts although <see cref="KcProtectedNameGuard"/> cannot see where its result goes.</summary>
/// <param name="File">The end of the file's path, whole segments, with <c>/</c></param>
/// <param name="SourceText">A part of the call's source line that no other finding of the file has</param>
/// <param name="Reason">Why nothing protected ends up in a column without "protected" in its name</param>
public sealed record KcProtectedNameException(string File, string SourceText, string Reason);
