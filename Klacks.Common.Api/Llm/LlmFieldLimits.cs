// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Llm;

/// <summary>
/// The column lengths of the LLM tables, identical to the apps' existing schema, and the longest key the owner may enter (it still
/// fits <see cref="SecretLength"/> once encrypted).
/// </summary>
public static class LlmFieldLimits
{
    public const int ProviderIdLength = 50;
    public const int NameLength = 200;
    public const int SecretLength = 4000;
    public const int SecretInputLength = 800;
    public const int ModelIdLength = 100;
    public const int UrlLength = 500;
    public const int ApiVersionLength = 50;
}