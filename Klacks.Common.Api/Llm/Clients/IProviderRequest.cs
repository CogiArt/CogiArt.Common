// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Llm.Clients;

public interface IProviderRequest
{
    string Model { get; set; }
    double Temperature { get; set; }
    int MaxTokens { get; set; }
}