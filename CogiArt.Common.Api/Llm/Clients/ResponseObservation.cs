// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace CogiArt.Common.Api.Llm.Clients;

/// <summary>
/// What <see cref="ResponseObservingHandler"/> saw of the last request of one model test: its status, or the type of the failure that
/// ended it (<see cref="Blocked"/>: the app's customizer refused the destination; <see cref="AddressRefused"/>: the library's outbound
/// address guard refused it). A provider client turns a failed answer into text
/// that may carry the provider's own words, so the test is classified from this instead.
/// </summary>
public sealed class ResponseObservation
{
    public HttpStatusCode? StatusCode { get; set; }

    public bool Failed { get; set; }

    public bool Cancelled { get; set; }

    public bool Blocked { get; set; }

    public bool AddressRefused { get; set; }
}