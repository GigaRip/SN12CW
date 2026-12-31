// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN12C.Engine;

/// <summary>
/// A number as the HP-12C holds it part-way through a calculation: thirteen digits,
/// with whatever falls off the end dropped, not rounded. Answers are rounded to ten
/// digits only when they are stored.
/// </summary>
/// <param name="Negative">The sign.</param>
/// <param name="Mantissa">Zero, or thirteen digits in 1_000_000_000_000...9_999_999_999_999.</param>
/// <param name="Exponent">Power of ten of the leading mantissa digit.</param>
public readonly record struct Extended(bool Negative, ulong Mantissa, int Exponent)
{
    public static readonly Extended Zero = default;
    private const ulong Low = 1_000_000_000_000;
    private const ulong High = 10_000_000_000_000;

    public Extended(DecimalFloat value) : this(value.Negative, value.Mantissa * 1000, value.Exponent) { }

    public bool IsZero => Mantissa == 0;

    public Extended Negated => IsZero ? this : this with { Negative = !Negative };

    /// <summary>Rounded to ten digits but kept as it is otherwise, with no limit on its size.</summary>
    public Extended RoundedToTen
    {
        get
        {
            var mantissa = (Mantissa + 500) / 1000 * 1000;
            var exponent = Exponent;
            if (mantissa >= High)
            {
                mantissa /= 10;
                exponent += 1;
            }
            return new Extended(Negative, mantissa, exponent);
        }
    }

    /// <summary>Rounded to the ten digits of a stored number, with whether that overflowed.</summary>
    public (DecimalFloat Value, bool Overflow) Result => DecimalFloat.Make(Negative, Mantissa, Exponent - 12);

    /// <summary>The square root, to thirteen digits. The number must not be negative.</summary>
    public Extended SquareRoot
    {
        get
        {
            if (IsZero) return Zero;
            var even = Exponent % 2 == 0;
            var radicand = (UInt128)Mantissa * DecimalFloat.Pow10(even ? 12 : 13);
            var root = DecimalFloat.IntegerSquareRoot(radicand);
            return new Extended(false, (ulong)root, Halved(Exponent));
        }
    }

    /// <summary>
    /// Half an exponent, as the HP-12C's square root works it out: five times the exponent
    /// with its last digit dropped, in three digits of which 500 and up stand for negative
    /// numbers. It is half the exponent, rounded down, from -500 to 249. Past that the
    /// HP-12C goes wrong, and this goes wrong with it: 252 gives -74. Only the correlation
    /// coefficient of very large or very small points takes such a root.
    /// </summary>
    private static int Halved(int exponent)
    {
        var digits = ((exponent % 1000) + 1000) % 1000;
        // Twice the exponent, with what passes three digits kept in a fourth.
        var low = 2 * digits % 1000;
        var fourth = 2 * digits / 1000;
        // Four times, in three digits only. A carry out of them turns the fourth digit into
        // its nines complement.
        var doubled = 2 * low;
        low = doubled % 1000;
        if (doubled >= 1000) fourth = 9 - fourth;
        // Five times, and the carry of that goes into the fourth digit.
        var sum = digits + low;
        fourth = (fourth + sum / 1000) % 10;
        var shifted = fourth * 100 + sum % 1000 / 10;
        return shifted >= 500 ? shifted - 1000 : shifted;
    }

    public static Extended operator +(Extended a, Extended b)
    {
        if (a.IsZero) return b;
        if (b.IsZero) return a;
        var aIsLarger = a.Exponent != b.Exponent ? a.Exponent > b.Exponent : a.Mantissa >= b.Mantissa;
        var (large, small) = aIsLarger ? (a, b) : (b, a);
        var shift = large.Exponent - small.Exponent;
        var negative = large.Negative;
        var exponent = large.Exponent;
        ulong mantissa;
        if (large.Negative == small.Negative)
        {
            // The smaller number is shifted down to line up, losing digits.
            mantissa = large.Mantissa + (shift < 13 ? small.Mantissa / (ulong)DecimalFloat.Pow10(shift) : 0);
        }
        else if (shift == 0)
        {
            mantissa = large.Mantissa - small.Mantissa;
        }
        else
        {
            // The larger number gains a fourteenth digit, and the smaller one is rounded
            // away from zero as it is shifted down.
            var divisor = (ulong)DecimalFloat.Pow10(Math.Min(shift - 1, 13));
            var taken = shift - 1 < 13 ? (small.Mantissa + divisor - 1) / divisor : 0;
            mantissa = large.Mantissa * 10 - taken;
            exponent -= 1;
        }
        if (mantissa == 0) return Zero;
        while (mantissa >= High)
        {
            mantissa /= 10;
            exponent += 1;
        }
        while (mantissa < Low)
        {
            mantissa *= 10;
            exponent -= 1;
        }
        return new Extended(negative, mantissa, exponent);
    }

    public static Extended operator -(Extended a, Extended b) => a + b.Negated;

    /// <summary>
    /// The machine multiplies one digit of <paramref name="b"/> at a time, from the last, dropping a digit
    /// of the running total at every step, so the last digit can depend on the order.
    /// </summary>
    public static Extended operator *(Extended a, Extended b)
    {
        if (a.IsZero || b.IsZero) return Zero;
        var exponent = a.Exponent + b.Exponent;
        ulong total = 0;
        var multiplier = b.Mantissa;
        for (var i = 0; i < 13; i++)
        {
            total = total / 10 + a.Mantissa * (multiplier % 10);
            multiplier /= 10;
        }
        if (total >= High)
        {
            total /= 10;
            exponent += 1;
        }
        return new Extended(a.Negative != b.Negative, total, exponent);
    }

    /// <summary>The divisor must not be zero.</summary>
    public static Extended operator /(Extended a, Extended b)
    {
        if (a.IsZero) return Zero;
        var negative = a.Negative != b.Negative;
        var exponent = a.Exponent - b.Exponent;
        var quotient = (UInt128)a.Mantissa * DecimalFloat.Pow10(13) / (UInt128)b.Mantissa;
        if (quotient >= (UInt128)High) return new Extended(negative, (ulong)(quotient / 10u), exponent);
        return new Extended(negative, (ulong)quotient, exponent - 1);
    }
}
