// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>The routes of the about-me area and the fixed texts of their refusals, none of which holds a value.</summary>
public static class AboutMeRoutes
{
    public const string AboutMe = "api/about-me";
    public const int MaxBodyBytes = 16 * 1024;
    public const string BodyKey = "body";
    public const string BodyNotValid = "The request is not valid.";
    public const string FieldKey = "key";
    public const string UnknownField = "There is no such kind.";
    public const string ValueKey = "value";
    public const string ValueNotValid = "The value does not fit this kind.";
    public const string LabelKey = "label";
    public const string LabelNotValid = "The label does not fit.";
    public const string RowKey = "id";
    public const string RowNotValid = "There is no such entry, or there are too many of this kind.";
}
