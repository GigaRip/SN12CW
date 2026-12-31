// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

using N = SN12C.Engine.Firmware.Number;

namespace SN12C.Engine;

/// <summary>The financial functions and the calendar.</summary>
public sealed partial class Calculator
{
    /// <summary>A day of the Gregorian calendar and its count from a fixed day.</summary>
    public readonly record struct CalendarDay(long Year, long Month, long Day)
    {
        /// <summary>Days from 1 January 1970, which was a Thursday.</summary>
        public long Number
        {
            get
            {
                var y = Month <= 2 ? Year - 1 : Year;
                var era = (y >= 0 ? y : y - 399) / 400;
                var yearOfEra = y - era * 400;
                var dayOfYear = (153 * (Month + (Month > 2 ? -3 : 9)) + 2) / 5 + Day - 1;
                var dayOfEra = yearOfEra * 365 + yearOfEra / 4 - yearOfEra / 100 + dayOfYear;
                return era * 146_097 + dayOfEra - 719_468;
            }
        }

        /// <summary>1 for Monday to 7 for Sunday.</summary>
        public int Weekday => (int)(((Number % 7) + 7 + 3) % 7 + 1);

        public static CalendarDay FromNumber(long number)
        {
            var z = number + 719_468;
            var era = (z >= 0 ? z : z - 146_096) / 146_097;
            var dayOfEra = z - era * 146_097;
            var yearOfEra = (dayOfEra - dayOfEra / 1460 + dayOfEra / 36_524 - dayOfEra / 146_096) / 365;
            var dayOfYear = dayOfEra - (365 * yearOfEra + yearOfEra / 4 - yearOfEra / 100);
            var shifted = (5 * dayOfYear + 2) / 153;
            var day = dayOfYear - (153 * shifted + 2) / 5 + 1;
            var month = shifted < 10 ? shifted + 3 : shifted - 9;
            var year = yearOfEra + era * 400 + (month <= 2 ? 1 : 0);
            return new CalendarDay(year, month, day);
        }

        public static long DaysIn(long month, long year) => month switch
        {
            2 => (year % 4 == 0 && year % 100 != 0) || year % 400 == 0 ? 29 : 28,
            4 or 6 or 9 or 11 => 30,
            _ => 31,
        };

        /// <summary>The same day of the month so many months away, or the month's last day if it has no such day.</summary>
        public CalendarDay AddingMonths(long months)
        {
            var total = Year * 12 + (Month - 1) + months;
            long newYear = total / 12, newMonth = total % 12 + 1;
            return new CalendarDay(newYear, newMonth, Math.Min(Day, DaysIn(newMonth, newYear)));
        }
    }

    /// <summary>The first and last days the calendar functions take: 15 October 1582 and 25 November 4046.</summary>
    private static readonly long FirstDay = new CalendarDay(1582, 10, 15).Number;
    private static readonly long LastDay = new CalendarDay(4046, 11, 25).Number;

    /// <summary>IRR asked of flows that are all zero.</summary>
    public sealed class NothingToSearch() : EngineException("Nothing to search");

    /// <summary>
    /// A search for IRR that started and could not finish. Error 3 then comes with the
    /// rate the search had reached in i and in X.
    /// </summary>
    public sealed class SearchFailure(DecimalFloat estimate) : EngineException("The search failed")
    {
        public DecimalFloat Estimate { get; } = estimate;
    }

    // ---- The financial keys ----

    private DD FinancialDD(int index) => Financial[index].ToDD();

    private static N Num(long value) => N.FromInt(value);

    /// <summary>n, i, PV, PMT or FV: stores X, or straight after another of them works the value out.</summary>
    private void FinancialKey(int index, bool solving)
    {
        EndEntry();
        if (solving)
        {
            var value = TimeValue(index);
            Financial[index] = value;
            Push(value);
        }
        else
        {
            // A number keyed next takes the place of the one just stored.
            Financial[index] = X;
            LiftEnabled = false;
        }
        FinancialPending = true;
    }

    private DecimalFloat TimeValue(int unknown)
    {
        DD rate = FinancialDD(1) / new DD(100), pv = FinancialDD(2), pmt = FinancialDD(3), fv = FinancialDD(4);
        var growth = DD.One + rate;
        if (unknown != 1 && (growth.IsNegative || growth.IsZero)) throw new CalcError(5);
        var timing = Begin ? growth : DD.One;
        switch (unknown)
        {
            case 0:
            {
                DD periods;
                if (rate.IsZero)
                {
                    if (pmt.IsZero) throw new CalcError(5);
                    periods = (pv + fv).Negated / pmt;
                }
                else
                {
                    var level = timing * pmt / rate;
                    var below = level + pv;
                    if (below.IsZero) throw new CalcError(5);
                    var ratio = (level - fv) / below;
                    if (ratio.IsNegative || ratio.IsZero) throw new CalcError(5);
                    periods = ratio.Logarithm / growth.Logarithm;
                }
                if (periods.IsNegative) throw new CalcError(5);
                // n is rounded up to a whole number of periods, unless it is barely past one.
                var floor = periods.Truncated;
                periods = !((periods - floor) < new DD(0.005)) ? floor + DD.One : floor;
                return Rounded(periods);
            }
            case 1:
            {
                var found = PeriodicRate(
                    Financial[0], new N(Financial[2]), new N(Financial[3]), new N(Financial[4]), Begin, Compound);
                return Firmware.ToRealResult(N.Multiply(found, Num(100)).RoundedToTen).Value;
            }
            default:
                return Amount(unknown);
        }
    }

    /// <summary>
    /// PV, PMT or FV from the other four values, in the original's own thirteen-digit
    /// steps, so that the last digit agrees.
    /// </summary>
    private DecimalFloat Amount(int unknown)
    {
        N whole = new(Financial[0].IntegerPart), part = new(Financial[0].FractionalPart);
        var rate = N.Divide(new N(Financial[1]), Num(100));
        N pv = new(Financial[2]), pmt = new(Financial[3]), fv = new(Financial[4]);
        var growth = N.Add(N.One, rate);
        if (growth.IsZero || growth.Negative) throw new CalcError(5);
        var log = rate.IsZero ? N.Zero : Firmware.NaturalLogOnePlus(rate);
        // An odd first period earns simple interest, or compound interest with C lit.
        var odd = N.One;
        if (!part.IsZero)
        {
            odd = Compound ? Firmware.ExponentialOfProduct(log, part) : N.Add(N.One, N.Multiply(part, rate));
        }
        if (unknown == 4)
        {
            N power = N.One, paid = N.Multiply(pmt, whole);
            if (!rate.IsZero)
            {
                var compounded = Firmware.ExponentialOfProductAndMinusOne(log, whole);
                power = compounded.Power;
                paid = N.Multiply(N.Divide(compounded.PowerMinusOne, rate), pmt);
            }
            if (Begin) paid = N.Multiply(paid, growth);
            var grown = N.Multiply(N.Multiply(pv, odd), power);
            return Firmware.ToRealResult(N.Add(paid, grown).Negated).Value;
        }
        // The annuity is kept with its sign reversed, as the original has it.
        N discount = N.One, annuity = whole.Negated;
        if (!rate.IsZero)
        {
            var discounted = Firmware.ExponentialOfProductAndMinusOne(log, whole.Negated);
            discount = discounted.Power;
            annuity = N.Divide(discounted.PowerMinusOne, rate);
        }
        if (Begin) annuity = N.Multiply(annuity, growth);
        var end = N.Multiply(fv, discount);
        if (unknown == 2)
        {
            return Firmware.ToRealResult(N.Divide(N.Add(N.Multiply(pmt, annuity), end.Negated), odd)).Value;
        }
        if (annuity.IsZero) throw new CalcError(5);
        return Firmware.ToRealResult(N.Divide(N.Add(N.Multiply(pv, odd), end), annuity)).Value;
    }

    /// <summary>
    /// The rate per period, as a fraction, found by the original's own search: Newton's
    /// method on the logarithm of one plus the rate, started from a rate of zero and worked
    /// in thirteen-digit steps. Following its steps is what makes the last digits agree, and
    /// the cases it gives up on.
    ///
    /// The equation is held as two sides of opposite sign, and the search is on the
    /// logarithm of their ratio. The payments always stand on the first side. What grows
    /// from the start stands on the other, unless the amount at the end is the one that
    /// opposes the payments.
    /// </summary>
    public N PeriodicRate(DecimalFloat periods, N present, N payment, N future, bool begin, bool compound) =>
        RateSearch(periods, present, payment, future, begin, compound).Rate;

    /// <summary>The search behind <see cref="PeriodicRate"/>, which also gives the rate the last pass started from.</summary>
    public (N Rate, N Before) RateSearch(
        DecimalFloat periods, N present, N payment, N future, bool begin, bool compound)
    {
        if (periods.IsZero || periods.Negative) throw new CalcError(5);
        N count = new(periods), whole = new(periods.IntegerPart), part = new(periods.FractionalPart);
        var compoundOdd = !part.IsZero && compound;

        // The amount at the end, and what grows from the start. An odd first period at
        // simple interest splits the present value in two, one part growing a period longer.
        N atEnd = future, grown = present, longer = N.Zero;
        var paymentGrows = false;
        if (compoundOdd)
        {
            if (begin) paymentGrows = true;
            else atEnd = N.Add(future, payment);
        }
        else
        {
            if (!part.IsZero)
            {
                longer = N.Multiply(part, present);
                grown = N.Add(present, longer.Negated);
            }
            if (begin) grown = N.Add(grown, payment);
            else atEnd = N.Add(future, payment);
        }
        // Money has to go both ways. The original looks only at the signs: the amount at
        // the start against the amount at the end, or against the payments if one is zero.
        var atStart = longer.IsZero ? grown : longer;
        if (atStart.IsZero || atEnd.IsZero)
        {
            var other = atStart.IsZero ? atEnd : atStart;
            if (other.IsZero || payment.IsZero || other.Negative == payment.Negative) throw new CalcError(5);
        }
        else if (atStart.Negative == atEnd.Negative)
        {
            throw new CalcError(5);
        }
        var endWithPayments = atEnd.IsZero || payment.IsZero || atEnd.Negative == payment.Negative;

        var rate = N.Zero;
        for (var pass = 0; pass < 200; pass++)
        {
            var growth = N.Add(N.One, rate);
            N power = N.One, oddPower = N.One;
            // The payments' sum less one, and how fast that sum grows with the logarithm.
            N series, slope;
            if (rate.IsZero)
            {
                series = N.Add(whole, N.MinusOne);
                slope = N.Divide(N.Multiply(whole, series), N.Two);
            }
            else
            {
                if (growth.IsZero || growth.Negative) throw new CalcError(5);
                var log = Firmware.NaturalLogOnePlus(rate);
                var compounded = Firmware.ExponentialOfProductAndMinusOne(log, whole);
                power = compounded.Power;
                var sum = N.Divide(compounded.PowerMinusOne, rate);
                series = N.Add(sum, N.MinusOne);
                var slopeFirst = N.Multiply(N.Add(whole, N.MinusOne), sum);
                var slopeSecond = N.Divide(N.Add(sum, whole.Negated), rate);
                slope = N.Add(slopeFirst, slopeSecond.Negated);
                if (compoundOdd) oddPower = Firmware.ExponentialOfProduct(log, part);
            }
            var paid = N.Multiply(payment, series);
            // The odd period's growth is applied before the whole periods'.
            var first = N.Multiply(compoundOdd ? N.Multiply(grown, oddPower) : grown, power);
            var second = longer.IsZero ? N.Zero : N.Multiply(N.Multiply(longer, power), growth);
            var lastPayment = paymentGrows ? N.Multiply(payment, power) : N.Zero;

            // The logarithm of one side over the other, signs aside. The original divides
            // the side that is negative by the one that is positive, and the last digits
            // of the quotient depend on which way round that is.
            N LogOf(N side, N other)
            {
                if (side.IsZero || other.IsZero) throw new CalcError(5);
                if (!side.Negative && other.Negative)
                    return Firmware.NaturalLog(N.Divide(other.Magnitude, side.Magnitude)).Negated;
                return Firmware.NaturalLog(N.Divide(side.Magnitude, other.Magnitude));
            }

            // How fast the growing amounts grow, as a share of the side they stand on.
            N ShareOf(N side)
            {
                if (compoundOdd) return N.Divide(N.Multiply(count, first), side);
                var plain = N.Divide(N.Multiply(whole, first), side);
                if (longer.IsZero) return plain;
                return N.Add(plain, N.Divide(N.Multiply(N.Add(whole, N.One), second), side));
            }

            N step;
            if (endWithPayments)
            {
                var paying = N.Add(N.Add(atEnd, paid), lastPayment);
                var growing = N.Add(first, second);
                if (paying.IsZero || growing.IsZero) throw new CalcError(5);
                var weight = ShareOf(growing);
                if (paymentGrows)
                    weight = N.Add(weight, N.Divide(N.Multiply(whole, lastPayment), paying).Negated);
                weight = N.Add(weight, N.Divide(N.Multiply(payment, slope), paying).Negated);
                if (weight.IsZero) throw new CalcError(5);
                step = N.Multiply(LogOf(paying, growing), N.Divide(N.One, weight));
            }
            else
            {
                var paying = N.Add(N.Add(N.Add(paid, first), second), lastPayment);
                if (paying.IsZero) throw new CalcError(5);
                var weight = ShareOf(paying);
                if (paymentGrows) weight = N.Add(weight, N.Divide(N.Multiply(whole, lastPayment), paying));
                weight = N.Add(N.Divide(N.Multiply(payment, slope), paying), weight);
                if (weight.IsZero) throw new CalcError(5);
                step = N.Multiply(LogOf(paying, atEnd).Negated, N.Divide(N.One, weight));
            }
            // Two sides that agree in every digit end the search where it stands.
            if (step.IsZero) return (rate, rate);
            var change = N.Multiply(growth, Firmware.ExponentialAndMinusOne(step).PowerMinusOne);
            var next = N.Add(rate, change);
            // The search ends when the rate, in its ten digits, has moved by less than 1e-8.
            var before = new N(rate.Negative, rate.Mantissa / 1000 * 1000, rate.Exponent);
            var moved = N.Add(next.RoundedToTen, before.Negated);
            var last = rate;
            rate = next;
            // A rate that has fallen to minus one hundred per cent is the answer.
            if (N.Add(N.One, rate).IsZero) return (rate, last);
            if (moved.IsZero || moved.Exponent < -8) return (rate, last);
        }
        throw new CalcError(5);
    }

    // ---- Cash flows ----

    /// <summary>The number in n as the index of a cash flow.</summary>
    private int FlowIndex(int lowest = 0)
    {
        if (Financial[0].IntegerValue is { } index && Financial[0].IsInteger && index >= lowest
            && index <= RegisterCount && index <= 20)
        {
            return (int)index;
        }
        throw new CalcError(6);
    }

    /// <summary>CF0 to CF19 are R0 to R.9, and the one after the last register there is, is FV.</summary>
    private DecimalFloat Flow(int index)
    {
        if (index < 0 || index > RegisterCount) throw new CalcError(6);
        return index < RegisterCount ? Registers[index] : Financial[4];
    }

    private void SetFlow(int index, DecimalFloat value)
    {
        if (index < 0 || index > RegisterCount) throw new CalcError(6);
        if (index < RegisterCount) Registers[index] = value;
        else Financial[4] = value;
    }

    /// <summary>How many times in a row the flow at an index occurs.</summary>
    private long FlowRepeats(int index) => index == 0 ? 1 : FlowCounts[index].IntegerMagnitude ?? 1;

    /// <summary>
    /// NPV, in the original's own thirteen-digit steps. It works back from the last
    /// flow, dividing by one plus the rate for each period, takes a repeated flow as an
    /// annuity, and carries the division one period past the first flow before
    /// multiplying it back.
    /// </summary>
    private DecimalFloat NetPresentValue()
    {
        var last = FlowIndex();
        var rate = N.Divide(new N(Financial[1]), Num(100));
        var growth = N.Add(N.One, rate);
        if (growth.IsZero || growth.Negative) throw new CalcError(5);
        var value = N.Zero;
        for (var index = last; index >= 0; index--)
        {
            var amount = new N(Flow(index));
            var count = FlowRepeats(index);
            if (count == 1)
            {
                value = N.Divide(N.Add(value, amount), growth);
            }
            else if (rate.IsZero)
            {
                value = N.Add(N.Multiply(amount, Num(count)), value);
            }
            else if (count > 1)
            {
                var log = Firmware.NaturalLog(growth);
                var discount = Firmware.ExponentialOfProductAndMinusOne(log, Num(count).Negated);
                var annuity = N.Divide(discount.PowerMinusOne.Negated, rate);
                value = N.Add(N.Multiply(amount, annuity), N.Multiply(value, discount.Power));
            }
        }
        return Firmware.ToRealResult(N.Multiply(value, growth).RoundedToTen).Value;
    }

    /// <summary>How many times the sign changes along a run of values, zeros aside.</summary>
    private static int SignChanges(IEnumerable<DD> values)
    {
        var changes = 0;
        bool? previous = null;
        foreach (var value in values)
        {
            if (value.IsZero) continue;
            if (previous is { } sign && sign != value.IsNegative) changes += 1;
            previous = value.IsNegative;
        }
        return changes;
    }

    /// <summary>
    /// IRR. The original looks at the flows before it starts: with no change of sign
    /// among them there is no rate to find, and it gives up if their running total
    /// changes sign more than once. Its search then starts from a
    /// guess made from the totals either side of the running total's low point.
    /// </summary>
    private DecimalFloat RateOfReturn()
    {
        var last = FlowIndex();
        var amounts = new List<DD>();
        for (var index = 0; index <= last; index++)
        {
            var amount = Flow(index).ToDD();
            var count = FlowRepeats(index);
            for (long repeat = 0; repeat < count; repeat++) amounts.Add(amount);
        }
        var totals = new List<DD>();
        var total = DD.Zero;
        foreach (var amount in amounts)
        {
            total = total + amount;
            totals.Add(total);
        }
        // With nothing but zeros the answer is zero, and it takes the place of X as well.
        if (amounts.All(amount => amount.IsZero)) throw new NothingToSearch();
        var flowChanges = SignChanges(amounts);
        if (flowChanges <= 0) throw new CalcError(7);
        var totalChanges = SignChanges(totals);
        if (totalChanges >= 2) throw new CalcError(3);
        // A running total that never changes sign leaves only a rate below zero to
        // find, and the total run from the last flow backwards is judged the same way.
        if (totalChanges == 0)
        {
            var backwards = new List<DD>();
            var sum = DD.Zero;
            for (var index = amounts.Count - 1; index >= 0; index--)
            {
                sum = sum + amounts[index];
                backwards.Add(sum);
            }
            var backwardChanges = SignChanges(backwards);
            if (backwardChanges <= 0) throw new CalcError(7);
            if (backwardChanges >= 2) throw new CalcError(3);
        }

        // The low point of the running total divides what is put in from what comes back.
        var startsNegative = amounts.First(amount => !amount.IsZero).IsNegative;
        var low = 0;
        for (var index = 0; index < totals.Count; index++)
        {
            if (startsNegative ? totals[index] < totals[low] : totals[low] < totals[index]) low = index;
        }

        // From here on the work is in the original's thirteen digits.
        // One plus the rate is kept to twelve digits between passes.
        static N Kept(N value) => new(value.Negative, value.Mantissa / 10 * 10, value.Exponent);

        // The first guess: the money back over the money put in, spread over the time
        // between the middle of one and the middle of the other.
        var growth = N.One;
        N put = N.Zero, back = N.Zero, putTime = N.Zero, backTime = N.Zero;
        var time = 0;
        for (var index = 0; index <= last; index++)
        {
            var amount = new N(Flow(index));
            var count = FlowRepeats(index);
            for (long repeat = 0; repeat < count; repeat++)
            {
                var weighted = N.Multiply(Num(time), amount);
                if (time <= low)
                {
                    put = N.Add(put, amount);
                    putTime = N.Add(putTime, weighted);
                }
                else
                {
                    back = N.Add(back, amount);
                    backTime = N.Add(backTime, weighted);
                }
                time += 1;
            }
        }
        if (!put.IsZero && !back.IsZero && put.Negative != back.Negative)
        {
            var span = N.Add(N.Divide(backTime, back), N.Divide(putTime, put).RoundedToTen.Negated);
            if (!span.IsZero)
            {
                var log = Firmware.NaturalLog(N.Divide(back.Magnitude, put.Magnitude));
                var power = N.Multiply(log, N.Divide(N.One, span));
                growth = N.Add(N.One, Firmware.ExponentialAndMinusOne(power).PowerMinusOne);
            }
        }
        growth = Kept(growth);

        // Newton's method on the flows' value at the time the money starts to come back.
        var turn = Num(low + 1);
        // Where the search had got to when it could go no further.
        static SearchFailure FailureAt(N growth)
        {
            var rate = N.Multiply(N.Add(growth, N.MinusOne), Num(100)).RoundedToTen;
            return new SearchFailure(Firmware.ToRealResult(rate).Value);
        }
        for (var pass = 0; pass < 100; pass++)
        {
            if (growth.IsZero || growth.Negative) throw FailureAt(growth);
            var rate = N.Add(growth, N.MinusOne);
            // The value of the flows and its slope, worked back from the last flow. A
            // repeated flow is taken as an annuity, and the division is carried one
            // period past the first flow.
            N value = N.Zero, slope = N.Zero;
            for (var index = last; index >= 0; index--)
            {
                var amount = new N(Flow(index));
                var count = FlowRepeats(index);
                if (count == 1)
                {
                    slope = N.Divide(N.Add(slope, value), growth);
                    value = N.Divide(N.Add(value, amount), growth);
                }
                else if (rate.IsZero)
                {
                    slope = N.Add(
                        N.Add(slope, N.Multiply(Num(count), value)),
                        N.Multiply(amount, Num(count * (count - 1) / 2)));
                    value = N.Add(value, N.Multiply(amount, Num(count)));
                }
                else if (count > 1)
                {
                    var log = Firmware.NaturalLog(growth);
                    var discount = Firmware.ExponentialOfProductAndMinusOne(log, Num(count).Negated);
                    var annuity = N.Divide(discount.PowerMinusOne.Negated, rate);
                    var following = N.Add(N.Multiply(amount, annuity), N.Multiply(value, discount.Power));
                    // The new value goes into the count's product as its ten stored digits.
                    var carried = N.Add(
                        N.Multiply(Num(count), following.RoundedToTen), N.Multiply(slope, discount.Power));
                    var shortfall = N.Divide(N.Add(Num(count), annuity.Negated), rate);
                    slope = N.Add(carried, N.Multiply(amount, shortfall).Negated);
                    value = following;
                }
            }
            var next = growth;
            var settled = true;
            if (!value.IsZero)
            {
                var divisor = N.Add(N.Divide(slope, value), turn.Negated);
                if (divisor.IsZero) throw FailureAt(growth);
                // A step down never takes away more than two thirds.
                var limit = new N(true, 1_500_000_000_000, 0);
                if (divisor.Negative
                    && (divisor.Exponent < 0 || (divisor.Exponent == 0 && divisor.Mantissa < limit.Mantissa)))
                {
                    divisor = limit;
                }
                var step = N.Divide(growth, divisor);
                next = N.Add(growth, step);
                // The search ends with a step too small to show in ten digits.
                settled = step.IsZero || step.Exponent - growth.Exponent < -10;
            }
            if (settled)
            {
                return Firmware.ToRealResult(N.Multiply(N.Add(next, N.MinusOne), Num(100)).RoundedToTen).Value;
            }
            growth = Kept(next);
        }
        throw FailureAt(growth);
    }

    // ---- Amortization and simple interest ----

    /// <summary>
    /// The most payments AMORT will work through. The HP-12C takes any number and works
    /// through them at about six a second, so this many would keep it busy for nineteen days.
    /// </summary>
    private const long MostPayments = 10_000_000;

    /// <summary>
    /// AMORT: the interest and the principal paid over the number of payments in X. It
    /// returns whether any amount went past the largest number.
    /// </summary>
    private bool Amortize()
    {
        if (X.Negative || !X.IsInteger || X.IsZero) throw new CalcError(5);
        // A rate of -100% or below is refused, as the other financial functions refuse it,
        // but only after two zeros have gone into the stack where the answers would.
        if (DecimalFloat.Compare(Financial[1], DecimalFloat.FromInt(-100)) <= 0)
        {
            Push(DecimalFloat.Zero);
            Push(DecimalFloat.Zero);
            throw new CalcError(5);
        }
        var count = X.IntegerMagnitude;
        if (count == null || count.Value > MostPayments) throw new CalcError(5);
        var payments = count.Value;
        var rate = DecimalFloat.Divide(Financial[1], DecimalFloat.FromInt(100))?.Value ?? DecimalFloat.Zero;
        // The payment is taken as the display shows it.
        var payment = RoundedForDisplay(Financial[3]);
        // The balance is taken as the display shows it too.
        var remaining = RoundedForDisplay(Financial[2]);
        DecimalFloat interestPaid = DecimalFloat.Zero, principalPaid = DecimalFloat.Zero;
        var overflowed = false;

        // The value of a sum or product, noting whether it overflowed.
        DecimalFloat Noted((DecimalFloat Value, bool Overflow) result)
        {
            if (result.Overflow) overflowed = true;
            return result.Value;
        }

        for (long index = 0; index < payments; index++)
        {
            // With payments at the beginning, the first one of all carries no interest.
            var free = Begin && index == 0 && Financial[0].IsZero;
            // The interest on the balance is rounded as the display shows it. What the
            // payment leaves after it is worked out first, and the balance moves by that,
            // which matters once the sums are too long for ten digits.
            var interest = free
                ? DecimalFloat.Zero
                : RoundedForDisplay(Noted(DecimalFloat.Multiply(remaining, rate)));
            var principal = Noted(DecimalFloat.Add(payment, interest));
            remaining = RoundedForDisplay(Noted(DecimalFloat.Add(remaining, principal)));
            // The interest is totalled as an amount, and shown with the payment's sign.
            interestPaid = Noted(DecimalFloat.Add(interestPaid, interest.Magnitude));
            principalPaid = Noted(DecimalFloat.Add(principalPaid, principal));
        }
        // The sign is the payment's own, even when the payment rounds to nothing.
        if (Financial[3].Negative) interestPaid = interestPaid.Negated;
        Financial[0] = DecimalFloat.Add(Financial[0], DecimalFloat.FromInt(payments)).Value;
        Financial[2] = remaining;
        // The principal and then the interest go in as two numbers recalled would, so the
        // number of payments stays in Z unless stack lift was disabled, as after ENTER or Σ+.
        Push(principalPaid);
        Push(interestPaid);
        return overflowed;
    }

    /// <summary>
    /// INT: simple interest on PV over n days at i a year, on a 360-day year in X and a
    /// 365-day year in Z, with the principal in Y.
    /// </summary>
    private void SimpleInterest()
    {
        var product = (FinancialDD(0) * FinancialDD(2) * FinancialDD(1) / new DD(100)).Negated;
        Push(Rounded(product / new DD(365)));
        Push(Financial[2].Negated);
        Push(Rounded(product / new DD(360)));
    }

    // ---- The calendar ----

    /// <summary>A date keyed as M.DDYYYY, or as D.MMYYYY with D.MY lit.</summary>
    private CalendarDay ToCalendarDay(DecimalFloat value)
    {
        if (value.Negative || value.IsZero || value.Exponent < 0 || value.Exponent > 1) throw new CalcError(8);
        var scaled = (long)(value.Mantissa / (ulong)DecimalFloat.Pow10(3 - value.Exponent));
        long first = scaled / 1_000_000, second = scaled / 10_000 % 100, year = scaled % 10_000;
        long month = DayMonthYear ? second : first, day = DayMonthYear ? first : second;
        if (month < 1 || month > 12 || day < 1 || day > CalendarDay.DaysIn(month, year)) throw new CalcError(8);
        var result = new CalendarDay(year, month, day);
        if (result.Number < FirstDay || result.Number > LastDay) throw new CalcError(8);
        return result;
    }

    /// <summary>DATE: the date so many days from the one in Y, shown with its day of the week.</summary>
    private void AddDays()
    {
        var start = ToCalendarDay(Y);
        var days = X.IntegerPart.IntegerValue ?? throw new CalcError(8);
        var number = start.Number + days;
        if (number < FirstDay || number > LastDay) throw new CalcError(8);
        var day = CalendarDay.FromNumber(number);
        long first = DayMonthYear ? day.Day : day.Month, second = DayMonthYear ? day.Month : day.Day;
        var coefficient = (UInt128)(ulong)(first * 1_000_000 + second * 10_000 + day.Year);
        Binary(DecimalFloat.Make(false, coefficient, -6).Value);
        ShownDate = new DateShown((int)first, (int)second, (int)day.Year, day.Weekday);
    }

    /// <summary>ΔDYS: the days from the date in Y to the date in X, and in Y the same on a 30-day month.</summary>
    private void DaysBetween()
    {
        CalendarDay from = ToCalendarDay(Y), to = ToCalendarDay(X);
        var fromDay = from.Day == 31 ? 30 : from.Day;
        var toDay = to.Day == 31 && from.Day >= 30 ? 30 : to.Day;
        var thirty = 360 * (to.Year - from.Year) + 30 * (to.Month - from.Month) + (toDay - fromDay);
        LastX = X;
        X = DecimalFloat.FromInt(to.Number - from.Number);
        Y = DecimalFloat.FromInt(thirty);
    }

    // ---- Bonds ----

    /// <summary>
    /// PRICE and YTM for a bond with a coupon every six months, bought on the date in Y
    /// and maturing on the date in X. PMT is the coupon rate; i is the yield, or PV the price.
    /// </summary>
    private void Bond(bool findsYield)
    {
        CalendarDay settlement = ToCalendarDay(Y), maturity = ToCalendarDay(X);
        if (settlement.Number >= maturity.Number) throw new CalcError(8);
        // Coupons fall every six months back from maturity.
        var coupons = 1;
        var next = maturity;
        var previous = maturity.AddingMonths(-6);
        while (previous.Number > settlement.Number)
        {
            next = previous;
            coupons += 1;
            previous = maturity.AddingMonths(-6 * coupons);
        }
        var days = next.Number - previous.Number;
        // More than the one period still to run.
        var severalPeriods = days < maturity.Number - settlement.Number;
        var daysToNext = next.Number - settlement.Number;

        // The price is worked out in the original's own thirteen-digit steps, so that
        // every digit of it agrees.
        (DecimalFloat Value, N Interest, DecimalFloat Part) ExactPrice(N? found = null)
        {
            var elapsed = N.Divide(Num(days - daysToNext), Num(days)).RoundedToTen;
            var periods = N.Add(Num(coupons), elapsed.Negated).RoundedToTen.ToDecimalFloat();
            N whole = new(periods.IntegerPart), part = new(periods.FractionalPart);
            // After a search for the yield, the rate found is used with all its digits.
            var rate = found ?? N.Divide(new N(Financial[1]), Num(200)).RoundedToTen;
            var coupon = N.Divide(new N(Financial[3]), Num(2));
            var growth = N.Add(N.One, rate);
            if (growth.IsZero || growth.Negative) throw new CalcError(5);
            var log = Firmware.NaturalLogOnePlus(rate);
            var discount = Firmware.ExponentialOfProductAndMinusOne(log, whole.Negated);
            // The coupons after the next one, as an annuity, then the next one with them.
            var annuity = rate.IsZero ? whole : N.Divide(discount.PowerMinusOne.Negated, rate);
            var couponsValue = N.Multiply(coupon, N.Multiply(annuity, growth));
            var redemption = N.Multiply(N.Add(Num(100), coupon), discount.Power);
            var atNextCoupon = N.Add(redemption, couponsValue);
            // Brought back to the settlement date, and rounded to ten digits there.
            // A lone period to run earns simple interest.
            var odd = severalPeriods
                ? Firmware.ExponentialOfProduct(log, part)
                : N.Add(N.One, N.Multiply(part, rate));
            var today = N.Divide(atNextCoupon, odd).RoundedToTen;
            // On a coupon date no interest has accrued, and the coupon paid that day is not the buyer's.
            var interest = part.IsZero ? N.Zero : N.Multiply(coupon, N.Add(N.One, part.Negated));
            var value = N.Add(today, (part.IsZero ? coupon : interest).Negated);
            return (Firmware.ToRealResult(value).Value, interest, periods.FractionalPart);
        }

        if (!findsYield)
        {
            var price = ExactPrice();
            Financial[2] = price.Value;
            Financial[0] = price.Part;
            T = Y;
            Z = X;
            Y = Firmware.ToRealResult(price.Interest).Value;
            X = price.Value;
            return;
        }

        // The yield comes from the same search as the i key: the coupons as payments at
        // the start of each period, the first period an odd one, and the price with its
        // accrued interest paid. The odd period earns compound interest unless it is the
        // only one, and a settlement on a coupon date has whole periods with payments at the end.
        {
            var price = new N(Financial[2]);
            if (price.IsZero || price.Negative) throw new CalcError(5);
            // The part of the period gone by is rounded to ten digits, and the accrued
            // interest and the periods still to run are both reckoned from that.
            var elapsed = N.Divide(Num(days - daysToNext), Num(days)).RoundedToTen;
            var periods = N.Add(Num(coupons), elapsed.Negated).RoundedToTen.ToDecimalFloat();
            var coupon = N.Divide(new N(Financial[3]), Num(2));
            var paid = N.Add(price, N.Multiply(coupon, elapsed)).RoundedToTen;
            var onCouponDate = periods.FractionalPart.IsZero;
            var search = RateSearch(
                periods, paid.Negated, coupon, onCouponDate ? Num(100) : N.Add(Num(100), coupon),
                begin: !onCouponDate, compound: severalPeriods);
            var rate = search.Rate;
            var yield = Firmware.ToRealResult(N.Multiply(N.Multiply(rate, Num(100)).RoundedToTen, N.Two)).Value;
            Financial[1] = yield;
            Financial[0] = periods.FractionalPart;
            // The price is then worked out again from the yield found, and left in PV.
            if (severalPeriods) Financial[2] = ExactPrice(rate).Value;
            Push(yield);
        }
    }

    // ---- Depreciation ----

    /// <summary>
    /// SL, SOYD and DB: the depreciation for the year in X, and in Y what is left to
    /// depreciate. n is the life, PV the cost, FV the salvage value and i the DB factor.
    /// </summary>
    private void Depreciation(Fn method)
    {
        DD life = FinancialDD(0), cost = FinancialDD(2), salvage = FinancialDD(4), factor = FinancialDD(1);
        if (life.IsNegative || life.IsZero || X.Negative || X.IsZero || !X.IsInteger) throw new CalcError(5);
        // A year too large to count is long after any life there can be.
        var year = X.IntegerMagnitude ?? long.MaxValue;
        // Declining balance is worked out a year at a time, so it alone has a limit, the one
        // AMORT has, and only for years inside the asset's life: later ones have nothing
        // left to take.
        var insideLife = new DD((double)(year - 1)) < life;
        if (method == Fn.DecliningBalance && year > MostPayments && insideLife) throw new CalcError(5);
        // A life of ten digits or more is refused.
        if (!(life < new DD(1e10))) throw new CalcError(5);
        DD whole = life.Truncated, part = life - whole;
        var yearsSum = (whole + DD.One) * (whole + new DD(2) * part) / new DD(2);
        // SOYD leaves one factor of that sum in PMT, unless the asset's life is already over.
        if (method == Fn.SumOfYears && insideLife) Financial[3] = Rounded(whole + new DD(2) * part);

        // What is left to depreciate after so many years.
        DD Remaining(long years)
        {
            var elapsed = new DD((double)years);
            // Declining balance has nothing to take when the asset is already worth less
            // than its salvage value.
            if (method == Fn.DecliningBalance && cost < salvage) return DD.Zero;
            if (years <= 0) return cost - salvage;
            // The last year takes whatever is left, and later years have nothing.
            if (!(elapsed < life)) return DD.Zero;
            switch (method)
            {
                case Fn.StraightLine:
                    return (cost - salvage) * (DD.One - elapsed / life);
                case Fn.SumOfYears:
                {
                    var taken = elapsed * (new DD(2) * life - elapsed + DD.One) / new DD(2);
                    return (cost - salvage) * (DD.One - taken / yearsSum);
                }
                default:
                {
                    var book = cost;
                    var keep = DD.One - factor / (new DD(100) * life);
                    for (long i = 0; i < years; i++) book = book * keep;
                    // The book value never goes below the salvage value.
                    return book < salvage ? DD.Zero : book - salvage;
                }
            }
        }

        // Each year's amount is the difference of two values rounded as the display shows them.
        var before = RoundedForDisplay(Rounded(Remaining(year - 1)));
        var after = RoundedForDisplay(Rounded(Remaining(year)));
        T = Y;
        Z = X;
        Y = after;
        X = DecimalFloat.Subtract(before, after).Value;
    }
}
