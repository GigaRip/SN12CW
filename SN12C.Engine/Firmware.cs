// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN12C.Engine;

/// <summary>Something the calculator itself reports or gives up on, as against a bug in the engine.</summary>
public abstract class EngineException : Exception
{
    protected EngineException(string message) : base(message) { }
}

/// <summary>
/// The mathematics of the HP-12C as its firmware does it: thirteen-digit decimal
/// arithmetic, the digit-by-digit kernels built on it, and the functions that use them.
/// Everything here is integer arithmetic that follows the microcode step by step, so
/// the answers agree with the calculator in every digit.
///
/// Only what the 12C uses is here. The Swift original still carries the trigonometry,
/// complex and gamma routines of SN-15C, which no 12C key reaches.
/// </summary>
public static partial class Firmware
{
    /// <summary>An Error display. <see cref="Code"/> is the number shown.</summary>
    public sealed class Failure(int code) : EngineException($"Error {code}")
    {
        public int Code { get; } = code;

        /// <summary>Error 0: an improper mathematical operation.</summary>
        public static Failure ImproperOperation() => new(0);
    }

    public const ulong TenTo12 = 1_000_000_000_000;
    public const ulong TenTo13 = 10_000_000_000_000;
    public const ulong TenTo14 = 100_000_000_000_000;

    /// <summary>Powers of ten that fit in 64 bits: 10^0 to 10^19.</summary>
    public static readonly ulong[] PowersOfTen = MakePowersOfTen();

    private static ulong[] MakePowersOfTen()
    {
        var powers = new ulong[20];
        powers[0] = 1;
        for (var i = 1; i < powers.Length; i++) powers[i] = powers[i - 1] * 10;
        return powers;
    }

    /// <summary><paramref name="value"/> with its last <paramref name="count"/> digits dropped.</summary>
    public static ulong DroppingDigits(ulong value, int count) =>
        count < PowersOfTen.Length ? value / PowersOfTen[count] : 0;

    /// <summary><c>a - b</c> in a fourteen-digit register, where a borrow off the top is lost.</summary>
    public static ulong SubtractIn14Digits(ulong a, ulong b) => (a % TenTo14 + TenTo14 - b % TenTo14) % TenTo14;

    /// <summary>Division rounding toward minus infinity.</summary>
    public static int FloorDivide(int a, int b)
    {
        var quotient = a / b;
        return a % b != 0 && (a < 0) != (b < 0) ? quotient - 1 : quotient;
    }

    /// <summary>
    /// A number as the firmware holds it part-way through a calculation: a sign, a
    /// thirteen-digit mantissa and a power of ten. A ten-digit number is the same with
    /// the last three digits zero. The sign and the exponent of a zero are kept as the
    /// firmware leaves them, because a few routines look at them.
    /// </summary>
    /// <param name="Negative">The sign.</param>
    /// <param name="Mantissa">Zero, or thirteen digits in 1_000_000_000_000...9_999_999_999_999.</param>
    /// <param name="Exponent">Power of ten of the leading mantissa digit.</param>
    public readonly record struct Number(bool Negative, ulong Mantissa, int Exponent)
    {
        public static readonly Number Zero = default;
        public static readonly Number One = new(false, TenTo12, 0);
        public static readonly Number MinusOne = new(true, TenTo12, 0);
        public static readonly Number Two = new(false, 2 * TenTo12, 0);

        /// <summary>A ten-digit number, exactly.</summary>
        public Number(DecimalFloat value)
            : this(!value.IsZero && value.Negative, value.Mantissa * 1000, value.IsZero ? 0 : value.Exponent) { }

        /// <summary>A whole number.</summary>
        public static Number FromInt(long value) => new(DecimalFloat.FromInt(value));

        public bool IsZero => Mantissa == 0;

        /// <summary>
        /// The ten leading digits as a stored number. The last three digits are dropped,
        /// not rounded, and the exponent must already be in range.
        /// </summary>
        public DecimalFloat ToDecimalFloat()
        {
            var digits = Mantissa / 1000;
            return digits == 0 ? DecimalFloat.Zero : new DecimalFloat(Negative, digits, Exponent);
        }

        /// <summary>The sign changed, even that of a zero.</summary>
        public Number SignFlipped => this with { Negative = !Negative };

        /// <summary>The number with the opposite sign. Zero stays a plain zero.</summary>
        public Number Negated => IsZero ? Zero : SignFlipped;

        /// <summary>The sign cleared.</summary>
        public Number Magnitude => this with { Negative = false };

        /// <summary>The same digits and exponent with the sign given.</summary>
        public Number WithSign(bool negative) => this with { Negative = negative };

        /// <summary>The exponent changed by <paramref name="shift"/>: the number times a power of ten.</summary>
        public Number Scaled(int shift) => this with { Exponent = Exponent + shift };

        /// <summary>Whether a ten-digit number has no fraction.</summary>
        public bool IsWhole
        {
            get
            {
                if (Mantissa == 0) return true;
                if (Exponent < 0) return false;
                if (Exponent >= 12) return true;
                return Mantissa % PowersOfTen[12 - Exponent] == 0;
            }
        }

        // ---- Thirteen-digit arithmetic ----

        /// <summary>
        /// Exponents live in a three-digit ten's complement field, so they wrap around
        /// outside -500...499.
        /// </summary>
        public static int WrapExponent(int exponent)
        {
            var shifted = (exponent + 500) % 1000;
            return (shifted < 0 ? shifted + 1000 : shifted) - 500;
        }

        /// <summary>
        /// Turns the raw result of an operation, of up to fourteen digits, into a number
        /// of thirteen digits: one digit is dropped from the right if there are fourteen,
        /// and leading zeros are shifted out. A zero result keeps the exponent it has.
        /// </summary>
        public static Number Normalized(bool negative, ulong raw, int exponent)
        {
            var value = raw;
            if (value >= TenTo13)
            {
                value /= 10;
                exponent += 1;
            }
            if (value == 0) return new Number(false, 0, WrapExponent(exponent));
            while (value < TenTo12)
            {
                value *= 10;
                exponent -= 1;
            }
            return new Number(negative, value, WrapExponent(exponent));
        }

        /// <summary>
        /// Rounded half up to ten digits, the value every arithmetic routine also leaves
        /// for storing. The exponent is not checked.
        /// </summary>
        public Number RoundedToTen
        {
            get
            {
                var digits = Mantissa / 1000;
                var exponent = Exponent;
                if (Mantissa % 1000 >= 500)
                {
                    digits += 1;
                    if (digits == 10_000_000_000)
                    {
                        digits = 1_000_000_000;
                        exponent += 1;
                    }
                }
                return digits == 0 ? Zero : new Number(Negative, digits * 1000, exponent);
            }
        }

        /// <summary>
        /// The range check of a ten-digit result: past the largest number it becomes the
        /// largest number with <paramref name="overflow"/> set, and too small to hold it becomes zero.
        /// </summary>
        public Number RangeChecked(ref bool overflow)
        {
            if (Mantissa == 0) return Zero;
            if (Exponent > 99)
            {
                overflow = true;
                return new Number(Negative, 9_999_999_999_000, 99);
            }
            return Exponent < -99 ? Zero : this;
        }

        /// <summary>
        /// The sum. The smaller number is shifted right to line up with the larger one and
        /// loses the digits that fall off. When the signs differ the larger number first
        /// gains a fourteenth digit, and the smaller one is rounded away from zero as it
        /// is shifted.
        /// </summary>
        public static Number Add(Number x, Number y)
        {
            if (x.Mantissa == 0) return Normalized(y.Negative, y.Mantissa, y.Exponent);
            if (y.Mantissa == 0) return Normalized(x.Negative, x.Mantissa, x.Exponent);
            Number small, big;
            if (y.Exponent < x.Exponent) (small, big) = (y, x);
            else if (x.Exponent < y.Exponent) (small, big) = (x, y);
            else if (x.Mantissa < y.Mantissa) (small, big) = (x, y);
            else (small, big) = (y, x);
            var shift = big.Exponent - small.Exponent;
            var exponent = big.Exponent;
            if (small.Negative == big.Negative)
            {
                var shifted = shift < 13 ? small.Mantissa / PowersOfTen[shift] : 0;
                return Normalized(big.Negative, big.Mantissa + shifted, exponent);
            }
            if (shift == 0) return Normalized(big.Negative, big.Mantissa - small.Mantissa, exponent);
            shift -= 1;
            ulong taken = 0;
            if (shift < 13)
            {
                var divisor = PowersOfTen[shift];
                taken = (small.Mantissa + divisor - 1) / divisor;
            }
            return Normalized(big.Negative, 10 * big.Mantissa - taken, exponent - 1);
        }

        /// <summary>
        /// The product before it is brought to thirteen digits. The firmware multiplies by
        /// one digit of <paramref name="y"/> at a time, from the last, and drops a digit of the running
        /// total at every step, so the last digit can depend on the order of the operands.
        /// </summary>
        public static (bool Negative, ulong Raw, int Exponent) MultiplyRaw(Number x, Number y)
        {
            ulong total = 0;
            var multiplier = y.Mantissa;
            for (var i = 0; i < 13; i++)
            {
                total = total / 10 + x.Mantissa * (multiplier % 10);
                multiplier /= 10;
            }
            return (x.Negative != y.Negative, total, x.Exponent + y.Exponent);
        }

        /// <summary>The product, with <paramref name="x"/> the multiplicand and <paramref name="y"/> the multiplier.</summary>
        public static Number Multiply(Number x, Number y)
        {
            var product = MultiplyRaw(x, y);
            return Normalized(product.Negative, product.Raw, product.Exponent);
        }

        /// <summary>
        /// Thirteen quotient digits of <c>a / b</c>, found a digit at a time. Each digit is the
        /// count of subtractions kept in one decimal digit, so only its last digit stays
        /// if the dividend is ten or more times the divisor.
        /// </summary>
        public static ulong QuotientDigits(ulong a, ulong b)
        {
            var remainder = a;
            ulong quotient = 0;
            for (var i = 0; i < 13; i++)
            {
                quotient = quotient * 10 + remainder / b % 10;
                remainder = remainder % b * 10;
            }
            return quotient;
        }

        /// <summary>The quotient, cut off after thirteen digits. A zero divisor is Error 0.</summary>
        public static Number Divide(Number x, Number y)
        {
            if (y.Mantissa == 0) throw Failure.ImproperOperation();
            var dividend = x.Mantissa;
            var exponent = x.Exponent - y.Exponent;
            if (dividend < y.Mantissa)
            {
                dividend *= 10;
                exponent -= 1;
            }
            return Normalized(x.Negative != y.Negative, QuotientDigits(dividend, y.Mantissa), exponent);
        }
    }

    // ---- Exponential ----

    /// <summary>ln 10.</summary>
    public const ulong Ln10 = 2_302_585_092_994;

    /// <summary>ln(1 + 10^-j) × 10^(13 + j) for j = 0...6.</summary>
    private static readonly ulong[] LnOnePlusPowers =
    [
        6_931_471_805_600, 9_531_017_980_433, 9_950_330_853_168, 9_995_003_330_835,
        9_999_500_033_331, 9_999_950_000_333, 9_999_995_000_003,
    ];

    private static bool AllZero(int[] counts)
    {
        foreach (var count in counts)
            if (count != 0) return false;
        return true;
    }

    private static bool AllZero(ulong[] counts)
    {
        foreach (var count in counts)
            if (count != 0) return false;
        return true;
    }

    /// <summary>
    /// Turns a small remainder r, with mantissa <paramref name="a"/> and exponent <paramref name="exponent"/>, into
    /// r / (1 - r/2). It is left alone when r/2 is too small to change 1 in its
    /// thirteenth digit.
    /// </summary>
    private static (ulong Mantissa, int Exponent) SecondOrder(ulong a, int exponent)
    {
        var half = DroppingDigits(5 * a, -exponent);
        if (half == 0) return (a, exponent);
        var divisor = TenTo13 - half;
        exponent += 1;
        if (a < divisor)
        {
            a *= 10;
            exponent -= 1;
        }
        return (Number.QuotientDigits(a, divisor), exponent);
    }

    /// <summary>
    /// e^x for a thirteen-digit x. The exponent of the result is not range-checked:
    /// past the range of the machine the result is 9.999999999999 with exponent 199
    /// or -200.
    /// </summary>
    public static Number Exponential(Number x) => ExponentialPair(x, minusOne: false).Power;

    /// <summary>e^x together with e^x - 1 kept accurate for small x.</summary>
    public static (Number Power, Number PowerMinusOne) ExponentialAndMinusOne(Number x) =>
        ExponentialPair(x, minusOne: true);

    /// <summary>
    /// The body of e^x. The argument is split into a multiple of ln 10, counts of
    /// ln(1 + 10^-j) for j = 0...6 and a small remainder; the result is then built up
    /// by multiplying by (1 + 10^-j) that many times, which takes only shifts and
    /// adds. With <paramref name="minusOne"/> the remainder gets a second-order correction, and
    /// e^x - 1 is returned as well.
    /// </summary>
    private static (Number Power, Number PowerMinusOne) ExponentialPair(Number x, bool minusOne)
    {
        var negative = x.Negative;
        var a = x.Mantissa;
        var e = x.Exponent;
        var counts = new int[7];
        var tens = 0;
        // A fourteen-digit argument is cut to thirteen digits when it is below 1.
        while (e < 0 && a >= TenTo13)
        {
            a /= 10;
            e += 1;
        }
        int j;
        int cx;
        if (e >= 0)
        {
            // The whole part of x / ln 10, a digit for each step of the exponent.
            while (true)
            {
                while (a >= Ln10)
                {
                    a -= Ln10;
                    tens += 1;
                }
                a *= 10;
                e -= 1;
                if (e < 0) break;
                tens *= 10;
                if (tens >= 1000) return ExponentialOverflow(negative);
            }
            if (tens >= 200) return ExponentialOverflow(negative);
            j = 0;
            cx = -1;
        }
        else
        {
            cx = e;
            j = -e - 1;
        }
        // Pseudo-division: x is the sum of counts[j] × ln(1 + 10^-j) and a remainder.
        if (j <= 6)
        {
            while (true)
            {
                while (a >= LnOnePlusPowers[j])
                {
                    a -= LnOnePlusPowers[j];
                    counts[j] += 1;
                }
                if (j == 6) break;
                a *= 10;
                cx -= 1;
                j += 1;
            }
        }
        if (minusOne) (a, cx) = SecondOrder(a, cx);
        // Pseudo-multiplication: a holds (y - 1) × 10^(13 + j).
        j = 6;
        while (true)
        {
            if (tens == 0 && AllZero(counts)) return ExponentialNearOne(negative, a, cx);
            while (counts[j] > 0)
            {
                counts[j] -= 1;
                a = (a + a / PowersOfTen[j] + TenTo13) % TenTo14;
            }
            cx += 1;
            a /= 10;
            j -= 1;
            if (j < 0) break;
        }
        var y = new Number(false, a + TenTo12, tens);
        if (negative) y = Number.Divide(Number.One, y);
        return (y, Number.Add(y, Number.MinusOne));
    }

    /// <summary>The result of e^x when it is out of range.</summary>
    private static (Number Power, Number PowerMinusOne) ExponentialOverflow(bool negative)
    {
        var y = new Number(false, TenTo13 - 1, negative ? -200 : 199);
        return (y, Number.Add(y, Number.MinusOne));
    }

    /// <summary>
    /// The end of e^x when the result is 1 + v with v = e^|x| - 1 small. For a negative
    /// x, v becomes -v / (1 + v), or just -v when 1 + v would not differ from 1.
    /// </summary>
    private static (Number Power, Number PowerMinusOne) ExponentialNearOne(bool negative, ulong a, int exponent)
    {
        var v = new Number(false, a, exponent);
        if (negative)
        {
            var shifted = DroppingDigits(a, -exponent);
            if (shifted != 0)
            {
                var divisor = shifted + TenTo12;
                var dividend = a;
                var e = exponent;
                if (dividend < divisor)
                {
                    dividend *= 10;
                    e -= 1;
                }
                v = new Number(true, Number.QuotientDigits(dividend, divisor), e);
            }
            else
            {
                v = new Number(true, a, exponent);
            }
        }
        return (Number.Add(v, Number.One), v);
    }

    /// <summary>The product of two numbers as the exponential takes it: with all fourteen digits when it has them.</summary>
    private static Number ProductForExponential(Number u, Number v)
    {
        var product = Number.MultiplyRaw(u, v);
        return product.Raw >= TenTo13
            ? new Number(product.Negative, product.Raw, product.Exponent)
            : Number.Normalized(product.Negative, product.Raw, product.Exponent);
    }

    /// <summary>e^(u × v), using all fourteen digits of the product when it has them.</summary>
    public static Number ExponentialOfProduct(Number u, Number v) => Exponential(ProductForExponential(u, v));

    /// <summary>
    /// e^(u × v) together with e^(u × v) - 1, using all fourteen digits of the product
    /// when it has them. The financial functions raise one plus the rate to a power this way.
    /// </summary>
    public static (Number Power, Number PowerMinusOne) ExponentialOfProductAndMinusOne(Number u, Number v) =>
        ExponentialPair(ProductForExponential(u, v), minusOne: true);

    // ---- Square root ----

    /// <summary>
    /// The square root to thirteen digits, a digit at a time: the trial value is
    /// subtracted from five times the number for as long as it fits, growing by one in
    /// the digit being found each time. A negative number is Error 0.
    /// </summary>
    public static Number SquareRoot(Number x)
    {
        if (x.Negative && x.Mantissa != 0) throw Failure.ImproperOperation();
        if (x.Mantissa == 0) return Number.Zero;
        var a = 5 * x.Mantissa;
        if (x.Exponent % 2 == 0) a /= 10;
        var c = 5 * PowersOfTen[11];
        var place = 12;
        while (true)
        {
            while (a >= c)
            {
                a -= c;
                c += PowersOfTen[place];
            }
            a *= 10;
            if (place == 0) break;
            // The trailing 5 of the trial value moves one place right, and is lost at the end.
            var unit = PowersOfTen[place];
            c = c / unit * unit + c % unit / 10;
            place -= 1;
        }
        return new Number(false, c, FloorDivide(x.Exponent, 2));
    }

    // ---- Natural logarithm ----

    /// <summary>ln x for a thirteen-digit x. Zero or a negative number is Error 0.</summary>
    public static Number NaturalLog(Number x)
    {
        var m = x.Mantissa;
        var e = x.Exponent;
        if (x.Negative || m == 0) throw Failure.ImproperOperation();
        if (e != 0)
        {
            // ln x = e ln 10 + ln m: the mantissa is driven up to 10.
            return LogSeries(TenTo13 - m, firstStep: 0, tens: e < 0 ? -e - 1 : e, negative: e < 0);
        }
        var a = m - TenTo12;
        if (a == 0) return Number.Zero;
        // 1 <= x < 10: ln x = -ln(1 - u) with u = (x - 1) / x.
        var ux = 0;
        while (a < TenTo12)
        {
            a *= 10;
            ux -= 1;
        }
        if (a < m)
        {
            a *= 10;
            ux -= 1;
        }
        return LogOfComplement(Number.QuotientDigits(a, m), ux, negative: false);
    }

    /// <summary>ln(1 + x) for a thirteen-digit x, accurate when x is small.</summary>
    public static Number NaturalLogOnePlus(Number x)
    {
        var m = x.Mantissa;
        var e = x.Exponent;
        if (e >= -1) return NaturalLog(Number.Add(x, Number.One));
        if (x.Negative) return LogOfComplement(m, e, negative: true);
        var shifted = DroppingDigits(m, -e);
        if (shifted != 0)
        {
            // u = x / (1 + x).
            var divisor = shifted + TenTo12;
            if (m < divisor)
            {
                m *= 10;
                e -= 1;
            }
            m = Number.QuotientDigits(m, divisor);
        }
        return LogOfComplement(m, e, negative: false);
    }

    /// <summary>
    /// -ln(1 - u) for u with mantissa <paramref name="a"/> and exponent <paramref name="ux"/>, which is below zero; the
    /// result is negated if <paramref name="negative"/>.
    /// </summary>
    private static Number LogOfComplement(ulong a, int ux, bool negative)
    {
        if (ux <= -8)
        {
            var (mantissa, exponent) = SecondOrder(a, ux);
            return Number.Normalized(negative, mantissa, exponent);
        }
        return LogSeries(a, firstStep: -ux - 1, tens: 0, negative: negative);
    }

    /// <summary>
    /// The body of the logarithm. <paramref name="start"/> is the distance of the mantissa from 10, or
    /// of 1 - u from 1, times 10^firstStep. It is multiplied by (1 + 10^-j) for as long
    /// as the distance stays positive, and the logarithms of those factors are then
    /// added up. <paramref name="tens"/> is the number of times ln 10 is to be added.
    /// </summary>
    private static Number LogSeries(ulong start, int firstStep, int tens, bool negative)
    {
        var a = start;
        var counts = new ulong[7];
        var j = firstStep;
        while (j < 7)
        {
            while (true)
            {
                var next = a + a / PowersOfTen[j];
                if (next < TenTo13) break;
                a = next - TenTo13;
                counts[j] += 1;
            }
            a *= 10;
            j += 1;
        }
        var cx = -7;
        a /= 10;
        if (tens == 0) (a, cx) = SecondOrder(a, cx);
        j = 6;
        while (true)
        {
            a += counts[j] * LnOnePlusPowers[j];
            counts[j] = 0;
            cx += 1;
            if (tens == 0 && AllZero(counts)) break;
            if (j == 0)
            {
                // Round to thirteen digits and bring in the exponent, a decimal digit at a time.
                a = (a + a % 10) / 10;
                if (!negative) a = SubtractIn14Digits(Ln10, a);
                while (true)
                {
                    a += (ulong)(tens % 10) * Ln10;
                    tens /= 10;
                    cx += 1;
                    if (tens == 0) break;
                    a /= 10;
                }
                break;
            }
            j -= 1;
            a /= 10;
        }
        if (a >= TenTo13) a /= 10;
        else cx -= 1;
        return Number.Normalized(negative, a, cx);
    }

    // ---- Real results ----

    /// <summary>What a real function leaves in X.</summary>
    /// <param name="Value">The result, or X as it was if there was an Error.</param>
    /// <param name="Overflow">Set when a result went past 9.999999999 × 10^99 and was held there.</param>
    /// <param name="Error">The number of the Error shown, if any.</param>
    public readonly record struct RealResult(DecimalFloat Value, bool Overflow, int? Error);

    /// <summary>A thirteen-digit result rounded to ten digits and range-checked.</summary>
    public static RealResult ToRealResult(Number value)
    {
        var overflow = false;
        var result = value.RoundedToTen.RangeChecked(ref overflow);
        return new RealResult(result.ToDecimalFloat(), overflow, null);
    }

    /// <summary>Runs a function of X. An Error leaves X as it was.</summary>
    private static RealResult Real(DecimalFloat x, Func<Number, Number> body)
    {
        try
        {
            return ToRealResult(body(new Number(x)));
        }
        catch (Failure failure)
        {
            return new RealResult(x, false, failure.Code);
        }
    }

    // ---- Real logarithms, exponentials and powers ----

    /// <summary>ln x. Zero or a negative number is Error 0.</summary>
    public static RealResult RealLn(DecimalFloat x) => Real(x, NaturalLog);

    /// <summary>e^x.</summary>
    public static RealResult RealExp(DecimalFloat x) => Real(x, Exponential);

    /// <summary>Whether a number is an odd integer, or null if it has a fraction.</summary>
    private static bool? IsOddInteger(Number x)
    {
        var e = x.Exponent;
        if (e < 0) return x.Mantissa != 0 ? null : false;
        if (e >= 13) return false;
        if (e < 12 && x.Mantissa % PowersOfTen[12 - e] != 0) return null;
        return x.Mantissa / PowersOfTen[12 - e] % 2 == 1;
    }

    /// <summary>
    /// y^x, as e^(x ln|y|). A negative y needs a whole x, and the result is then
    /// negative when x is odd. Zero to a power that is not positive is Error 0.
    /// </summary>
    public static RealResult RealPower(DecimalFloat y, DecimalFloat x) =>
        Real(x, power =>
        {
            var b = new Number(y);
            var negate = false;
            if (b.Negative) negate = IsOddInteger(power) ?? throw Failure.ImproperOperation();
            if (b.Mantissa == 0)
            {
                if (power.Mantissa == 0 || power.Negative) throw Failure.ImproperOperation();
                return Number.Zero;
            }
            var result = ExponentialOfProduct(NaturalLog(b.Magnitude), power);
            return negate ? result.Negated : result;
        });

    /// <summary>The square root. A negative number is Error 0.</summary>
    public static RealResult RealSqrt(DecimalFloat x) => Real(x, SquareRoot);

    /// <summary>1/x. Zero is Error 0.</summary>
    public static RealResult RealReciprocal(DecimalFloat x) => Real(x, n => Number.Divide(Number.One, n));

    /// <summary>x percent of y, with y the multiplicand.</summary>
    public static RealResult RealPercent(DecimalFloat y, DecimalFloat x) =>
        Real(x, n => Number.Multiply(new Number(y), n.Scaled(-2)));

    /// <summary>
    /// What percent x is of the total y: x / (y / 100). A zero y is Error 0. Only the
    /// answer is held to the range, so a quotient too small to show does not lose it.
    /// </summary>
    public static RealResult RealPercentTotal(DecimalFloat y, DecimalFloat x) =>
        Real(x, n => Number.Divide(n, new Number(y).Scaled(-2)));

    /// <summary>The percent difference of x from y: (x - y) / (y / 100). A zero y is Error 0.</summary>
    public static RealResult RealPercentChange(DecimalFloat y, DecimalFloat x) =>
        Real(x, n =>
        {
            var b = new Number(y);
            return Number.Divide(Number.Add(n, b.Negated), b.Scaled(-2));
        });

    // ---- Factorial ----

    /// <summary>
    /// n! for n from 0 to 99, by repeated addition in a twelve-digit register, as a
    /// ten-digit value. The final rounding doubles the three guard digits and then
    /// has the exponent added on top of them as well, as the firmware does, so a
    /// large exponent can round up a value below one half.
    /// </summary>
    private static Number FactorialOfInteger(int n)
    {
        var tens = n / 10;
        var units = n % 10;
        var product = PowersOfTen[11];
        ulong previous;
        var exponent = 0;
        while (true)
        {
            if (product >= TenTo12)
            {
                product /= 10;
                exponent += 1;
            }
            var a = (ulong)units * product;
            if (tens > 0)
            {
                a = a / 10 + 1 + (ulong)tens * product;
                exponent += 1;
            }
            previous = product;
            product = a;
            units -= 1;
            if (units < 0)
            {
                units = 9;
                tens -= 1;
                if (tens < 0) break;
            }
        }
        var rounded = previous * 10;
        rounded = (rounded + rounded % 1000) % TenTo13 + (ulong)exponent;
        return new Number(false, rounded - rounded % 1000, exponent);
    }

    /// <summary>
    /// x! for a whole number. A negative one overflows, as does one of three digits or more.
    /// The 12C takes the factorial of nothing else; the original's gamma function is left out.
    /// </summary>
    public static Number Factorial(Number x)
    {
        if (!x.IsWhole) throw Failure.ImproperOperation();
        if (x.Negative) return new Number(true, TenTo12, 100);
        if (x.Exponent >= 2) return new Number(false, x.Mantissa, x.Exponent + 100);
        return FactorialOfInteger((int)(x.Mantissa / PowersOfTen[12 - x.Exponent]));
    }

    /// <summary>x! for a whole number.</summary>
    public static RealResult RealFactorial(DecimalFloat x) => Real(x, Factorial);
}
