// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// What a code stands for: a name, a mail address, a phone number, a web address, an IBAN, a Swiss AHV number, another number or
/// identifier, or a part of a postal address (a street with its number, or a postcode).
/// </summary>
public enum LlmMaskKind
{
    Name = 0,
    Mail = 1,
    Phone = 2,
    Url = 3,
    Iban = 4,
    Ahv = 5,
    Reference = 6,
    Address = 7,
}
