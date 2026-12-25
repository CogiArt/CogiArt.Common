// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Mvc;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>A controller that states a kind for its actions and another one for a single action.</summary>
[ApiController]
[KcWrite(KcWriteKind.Ordinary)]
[Route("api/test/controller")]
public sealed class KcWriteTestController : ControllerBase
{
    [HttpPost("ordinary")]
    public IActionResult Ordinary() => NoContent();

    [HttpPost("own-page")]
    [KcWrite(KcWriteKind.OwnPage)]
    public IActionResult OwnPage() => NoContent();
}
