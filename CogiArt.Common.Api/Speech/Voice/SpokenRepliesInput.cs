// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.Speech.Voice;

public sealed class SpokenRepliesInput
{
    [Required]
    public bool? SpokenReplies { get; set; }
}
