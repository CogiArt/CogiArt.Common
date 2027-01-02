// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>The check digits that tell an IBAN, a card number and a Swiss AHV number from digits that only look like one.</summary>
internal static class LlmMaskChecksums
{
    private const int AhvCheckModulus = 10;
    private const int AhvEvenPlaceWeight = 3;
    private const int DecimalBase = 10;
    private const int IbanCheckRotation = 4;
    private const int IbanLetterOffset = 10;
    private const int IbanModulus = 97;
    private const int IbanRemainder = 1;
    private const int LuhnDoubleBase = 9;
    private const int LuhnDoubleFactor = 2;
    private const int LuhnModulus = 10;
    private const int TwoDigitBase = 100;

    internal static bool IsValidIban(string compact)
    {
        if (compact.Length < LlmMaskDefaults.MinimumIbanLength || compact.Length > LlmMaskDefaults.MaximumIbanLength)
        {
            return false;
        }

        var remainder = 0;
        for (var i = 0; i < compact.Length; i++)
        {
            var c = char.ToUpperInvariant(compact[(i + IbanCheckRotation) % compact.Length]);
            if (c is >= '0' and <= '9')
            {
                remainder = (remainder * DecimalBase + (c - '0')) % IbanModulus;
            }
            else if (c is >= 'A' and <= 'Z')
            {
                remainder = (remainder * TwoDigitBase
                    + (c - 'A' + IbanLetterOffset)) % IbanModulus;
            }
            else
            {
                return false;
            }
        }

        return remainder == IbanRemainder;
    }

    internal static bool IsValidAhv(string digits) =>
        digits.Select((digit, place) => (digit - '0') * (int.IsEvenInteger(place) ? 1 : AhvEvenPlaceWeight)).Sum()
            % AhvCheckModulus == 0;

    internal static bool IsValidLuhn(string digits)
    {
        var sum = 0;
        var doubleIt = false;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var digit = digits[i] - '0';
            if (digit is < 0 or > LuhnDoubleBase)
            {
                return false;
            }

            if (doubleIt)
            {
                digit *= LuhnDoubleFactor;
                if (digit > LuhnDoubleBase)
                {
                    digit -= LuhnDoubleBase;
                }
            }

            sum += digit;
            doubleIt = !doubleIt;
        }

        return sum % LuhnModulus == 0;
    }
}
