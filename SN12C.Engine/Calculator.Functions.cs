// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN12C.Engine;

/// <summary>What each instruction does.</summary>
public sealed partial class Calculator
{
    /// <summary>
    /// Executes an instruction, from the keyboard or from a program line. It returns
    /// whether the answer went past the largest number, which stops a running program.
    /// </summary>
    public bool Perform(Op op, bool inProgram = false)
    {
        var overflowed = false;
        var solving = FinancialPending;
        FinancialPending = false;
        switch (op.Kind)
        {
            case OpKind.Digit:
                EnterDigit(op.Arg);
                break;
            case OpKind.Dot:
                EnterPoint();
                break;
            case OpKind.Eex:
                EnterExponent();
                break;
            case OpKind.Chs:
                if (Entering)
                {
                    if (Entry.Exponent != null) Entry.ExponentNegative = !Entry.ExponentNegative;
                    else Entry.Negative = !Entry.Negative;
                    UpdateEntry();
                }
                else
                {
                    X = X.Negated;
                    LiftEnabled = true;
                }
                break;
            case OpKind.Enter:
                EndEntry();
                Lift();
                LiftEnabled = false;
                break;
            case OpKind.Clx:
                ClearX();
                break;
            case OpKind.Sto:
                EndEntry();
                if (op.Arith is { } arithmetic)
                {
                    // Only R0 to R4 take storage arithmetic.
                    if (op.Arg > 4) throw new CalcError(4);
                    var current = Registers[op.Arg];
                    var result = arithmetic switch
                    {
                        Arithmetic.Add => DecimalFloat.Add(current, X),
                        Arithmetic.Subtract => DecimalFloat.Subtract(current, X),
                        Arithmetic.Multiply => DecimalFloat.Multiply(current, X),
                        _ => DecimalFloat.Divide(current, X) ?? throw new CalcError(0),
                    };
                    if (result.Overflow) throw new CalcError(1);
                    Registers[op.Arg] = result.Value;
                }
                else
                {
                    if (op.Arg >= RegisterCount) throw new CalcError(6);
                    Registers[op.Arg] = X;
                }
                LiftEnabled = true;
                break;
            case OpKind.Rcl:
                EndEntry();
                if (op.Arg >= RegisterCount) throw new CalcError(6);
                Push(Registers[op.Arg]);
                break;
            case OpKind.StoFinancial:
                EndEntry();
                // The same as pressing the key itself to store.
                Financial[op.Arg] = X;
                LiftEnabled = false;
                FinancialPending = true;
                break;
            case OpKind.RclFinancial:
                EndEntry();
                Push(Financial[op.Arg]);
                break;
            case OpKind.RclYears:
                EndEntry();
                Push(DecimalFloat.Divide(Financial[0], DecimalFloat.FromInt(12))!.Value.Value);
                break;
            case OpKind.RclYearlyRate:
                EndEntry();
                Push(DecimalFloat.Multiply(Financial[1], DecimalFloat.FromInt(12)).Value);
                break;
            case OpKind.RclFlow:
            {
                EndEntry();
                var index = FlowIndex();
                Push(Flow(index));
                Financial[0] = DecimalFloat.FromInt(index - 1);
                break;
            }
            case OpKind.RclFlowCount:
                EndEntry();
                Push(FlowCounts[FlowIndex()]);
                break;
            case OpKind.RclNothing:
                // With n at zero the stack lifts as for a recall, and X stays as it was. With
                // n at one or more the HP-12C does not come back, which is not copied here.
                EndEntry();
                FlowIndex();
                Push(X);
                break;
            case OpKind.Fix:
                EndEntry();
                Places = op.Arg;
                Scientific = false;
                break;
            case OpKind.Sci:
                EndEntry();
                Scientific = true;
                break;
            case OpKind.Fn:
                Function(op.Fn, solving, inProgram, ref overflowed);
                break;
        }
        return overflowed;
    }

    /// <summary>X rounded to what the display shows, as RND and AMORT round.</summary>
    public DecimalFloat RoundedForDisplay(DecimalFloat value) =>
        // With an exponent showing, nothing is rounded.
        Scientific ? value : value.RoundedToDecimalPlaces(Places);

    private static DecimalFloat Result(Firmware.RealResult real, ref bool overflowed)
    {
        if (real.Error is { } code) throw new CalcError(code);
        if (real.Overflow) overflowed = true;
        return real.Value;
    }

    private static DecimalFloat Result((DecimalFloat Value, bool Overflow) sum, ref bool overflowed)
    {
        if (sum.Overflow) overflowed = true;
        return sum.Value;
    }

    private void Function(Fn fn, bool solving, bool inProgram, ref bool overflowed)
    {
        if (fn.Financial() is { } financialIndex)
        {
            FinancialKey(financialIndex, solving);
            return;
        }
        EndEntry();
        bool? lifts = true;
        switch (fn)
        {
            case Fn.Add:
                Binary(Result(DecimalFloat.Add(Y, X), ref overflowed));
                break;
            case Fn.Subtract:
                Binary(Result(DecimalFloat.Subtract(Y, X), ref overflowed));
                break;
            case Fn.Multiply:
                Binary(Result(DecimalFloat.Multiply(Y, X), ref overflowed));
                break;
            case Fn.Divide:
            {
                var quotient = DecimalFloat.Divide(Y, X) ?? throw new CalcError(0);
                Binary(Result(quotient, ref overflowed));
                break;
            }
            case Fn.Power:
                Binary(Result(Firmware.RealPower(Y, X), ref overflowed));
                break;
            case Fn.Reciprocal:
                Unary(Result(Firmware.RealReciprocal(X), ref overflowed));
                break;
            case Fn.Sqrt:
                Unary(Result(Firmware.RealSqrt(X), ref overflowed));
                break;
            case Fn.Exp:
                Unary(Result(Firmware.RealExp(X), ref overflowed));
                break;
            case Fn.Ln:
                Unary(Result(Firmware.RealLn(X), ref overflowed));
                break;
            case Fn.Percent:
                Unary(Result(Firmware.RealPercent(Y, X), ref overflowed));
                break;
            case Fn.PercentChange:
                Unary(Result(Firmware.RealPercentChange(Y, X), ref overflowed));
                break;
            case Fn.PercentTotal:
                Unary(Result(Firmware.RealPercentTotal(Y, X), ref overflowed));
                break;
            case Fn.Frac:
                Unary(X.FractionalPart);
                break;
            case Fn.Int:
                Unary(X.IntegerPart);
                break;
            case Fn.Round:
                Unary(RoundedForDisplay(X));
                break;
            case Fn.Factorial:
                if (!X.IsInteger || X.Negative) throw new CalcError(0);
                // Past 69! the answer is the largest number there is.
                if (X.IntegerMagnitude is <= 69)
                {
                    Unary(Result(Firmware.RealFactorial(X), ref overflowed));
                }
                else
                {
                    Unary(DecimalFloat.Largest);
                    overflowed = true;
                }
                break;
            case Fn.RollDown:
                (X, Y, Z, T) = (Y, Z, T, X);
                break;
            case Fn.Swap:
                (X, Y) = (Y, X);
                break;
            case Fn.LastX:
                Push(LastX);
                break;
            case Fn.XLessEqualY:
                if (DecimalFloat.Compare(X, Y) > 0)
                {
                    if (inProgram) SkipLine();
                    else SkipLineFromKeyboard();
                }
                lifts = null;
                break;
            case Fn.XEqualZero:
                if (!X.IsZero)
                {
                    if (inProgram) SkipLine();
                    else SkipLineFromKeyboard();
                }
                lifts = null;
                break;
            case Fn.Begin:
                // BEG and END leave a financial key ready to calculate again.
                Begin = true;
                FinancialPending = solving;
                lifts = null;
                break;
            case Fn.End:
                Begin = false;
                FinancialPending = solving;
                lifts = null;
                break;
            case Fn.DayMonthYear:
                DayMonthYear = true;
                lifts = null;
                break;
            case Fn.MonthDayYear:
                DayMonthYear = false;
                lifts = null;
                break;
            case Fn.Pse:
                Pausing = inProgram;
                lifts = null;
                break;
            case Fn.RunStop:
                lifts = null;
                break;

            // Statistics.
            case Fn.SigmaPlus:
            case Fn.SigmaMinus:
                Accumulate(removing: fn == Fn.SigmaMinus);
                lifts = false;
                break;
            case Fn.Mean:
            {
                var n = new Extended(Registers[1]);
                if (n.IsZero) throw new CalcError(2);
                PushPair(
                    (new Extended(Registers[2]) / n).Result.Value, (new Extended(Registers[4]) / n).Result.Value);
                break;
            }
            case Fn.StandardDeviation:
            {
                // n times the sum of squares, less the square of the sum, is divided by n and
                // then by n less one. That is rounded to ten digits before its root is taken.
                var sums = Sums();
                var less = sums.N - new Extended(DecimalFloat.One);
                if (sums.N.IsZero || less.IsZero) throw new CalcError(2);
                var varianceX = (sums.M / sums.N / less).RoundedToTen;
                var varianceY = (sums.NN / sums.N / less).RoundedToTen;
                if (varianceX.Negative || varianceY.Negative) throw new CalcError(2);
                PushPair(varianceX.SquareRoot.Result.Value, varianceY.SquareRoot.Result.Value);
                break;
            }
            case Fn.YEstimate:
            case Fn.XEstimate:
            {
                var value = new Extended(X);
                var sums = Sums();
                // The product is rounded to ten digits before its root is taken.
                var product = (sums.M * sums.NN).RoundedToTen;
                if (product.IsZero || product.Negative) throw new CalcError(2);
                var correlation = sums.P / product.SquareRoot;
                Extended estimate;
                if (fn == Fn.YEstimate)
                {
                    if (sums.M.IsZero || sums.N.IsZero) throw new CalcError(2);
                    estimate = (sums.M * sums.SumY + sums.P * (sums.N * value - sums.SumX)) / sums.M / sums.N;
                }
                else
                {
                    // The same line, read the other way.
                    if (sums.P.IsZero || sums.N.IsZero) throw new CalcError(2);
                    estimate = (sums.P * sums.SumX + sums.M * (sums.N * value - sums.SumY)) / sums.P / sums.N;
                }
                // The estimate replaces X, and the correlation coefficient goes in above it.
                LastX = X;
                T = Z;
                Z = Y;
                Y = correlation.Result.Value;
                X = estimate.Result.Value;
                break;
            }
            case Fn.WeightedMean:
            {
                var weights = new Extended(Registers[2]);
                if (weights.IsZero) throw new CalcError(2);
                Push((new Extended(Registers[6]) / weights).Result.Value);
                break;
            }
            case Fn.ClearSigma:
                for (var index = 1; index <= 6; index++) Registers[index] = DecimalFloat.Zero;
                X = DecimalFloat.Zero;
                Y = DecimalFloat.Zero;
                Z = DecimalFloat.Zero;
                T = DecimalFloat.Zero;
                break;
            case Fn.ClearFinancial:
                Financial = new DecimalFloat[5];
                lifts = null;
                break;
            case Fn.ClearRegisters:
                Registers = new DecimalFloat[20];
                Financial = new DecimalFloat[5];
                FlowCounts = Enumerable.Repeat(DecimalFloat.One, 21).ToArray();
                X = DecimalFloat.Zero;
                Y = DecimalFloat.Zero;
                Z = DecimalFloat.Zero;
                T = DecimalFloat.Zero;
                LastX = DecimalFloat.Zero;
                // It also sends the program back to line 00.
                Pc = 0;
                break;

            // Finance and the calendar.
            case Fn.TwelveTimes:
            {
                // Past the largest number is Error 1, as for storage arithmetic, and the next
                // number keyed in replaces X.
                var years = DecimalFloat.Multiply(X, DecimalFloat.FromInt(12));
                if (years.Overflow)
                {
                    LiftEnabled = false;
                    throw new CalcError(1);
                }
                // 12× and 12÷ leave LSTx as it was.
                var kept = LastX;
                Unary(years.Value);
                LastX = kept;
                Financial[0] = X;
                FinancialPending = true;
                lifts = false;
                break;
            }
            case Fn.TwelveDivide:
            {
                var kept = LastX;
                Unary(DecimalFloat.Divide(X, DecimalFloat.FromInt(12))?.Value ?? DecimalFloat.Zero);
                LastX = kept;
                Financial[1] = X;
                FinancialPending = true;
                lifts = false;
                break;
            }
            case Fn.FirstFlow:
                Registers[0] = X;
                FlowCounts[0] = DecimalFloat.One;
                Financial[0] = DecimalFloat.Zero;
                break;
            case Fn.NextFlow:
            {
                var index = FlowIndex(lowest: -1) + 1;
                SetFlow(index, X);
                FlowCounts[index] = DecimalFloat.One;
                Financial[0] = DecimalFloat.FromInt(index);
                break;
            }
            case Fn.FlowCount:
            {
                var index = FlowIndex();
                if (!X.IsInteger || X.Negative || X.IntegerMagnitude is not <= 99) throw new CalcError(6);
                FlowCounts[index] = X;
                break;
            }
            case Fn.Amortize:
                if (Amortize()) overflowed = true;
                break;
            case Fn.Interest:
                SimpleInterest();
                break;
            case Fn.NetPresentValue:
            {
                var value = NetPresentValue();
                Financial[2] = value;
                Push(value);
                break;
            }
            case Fn.RateOfReturn:
                try
                {
                    var value = RateOfReturn();
                    Financial[1] = value;
                    Push(value);
                }
                catch (NothingToSearch)
                {
                    Financial[1] = DecimalFloat.Zero;
                    X = DecimalFloat.Zero;
                    Push(DecimalFloat.Zero);
                }
                catch (SearchFailure failure)
                {
                    Financial[1] = failure.Estimate;
                    Push(failure.Estimate);
                    throw new CalcError(3);
                }
                break;
            case Fn.BondPrice:
            case Fn.BondYield:
                Bond(findsYield: fn == Fn.BondYield);
                break;
            case Fn.StraightLine:
            case Fn.SumOfYears:
            case Fn.DecliningBalance:
                // Depreciation that gives an answer leaves stack lift, and a financial key left
                // ready to calculate, just as they were: straight after PV is stored, FV then
                // works out FV.
                Depreciation(fn);
                FinancialPending = solving;
                lifts = null;
                break;
            case Fn.Date:
                AddDays();
                break;
            case Fn.DaysBetween:
                DaysBetween();
                break;
        }
        if (lifts is { } enabled) LiftEnabled = enabled;
    }

    // ---- Statistics ----

    /// <summary>
    /// The sums in R1 to R6 and the combinations of them the formulas use, worked out
    /// to thirteen digits from the ten-digit sums.
    /// </summary>
    private (Extended N, Extended SumX, Extended SumY, Extended M, Extended NN, Extended P) Sums()
    {
        Extended n = new(Registers[1]), sumX = new(Registers[2]), sumX2 = new(Registers[3]);
        Extended sumY = new(Registers[4]), sumY2 = new(Registers[5]), sumXY = new(Registers[6]);
        return (n, sumX, sumY, n * sumX2 - sumX * sumX, n * sumY2 - sumY * sumY, n * sumXY - sumX * sumY);
    }

    /// <summary>Σ+ and Σ−: adds the point in X and Y to the sums, or takes it out, and shows n.</summary>
    private void Accumulate(bool removing)
    {
        if (RegisterCount < 7) throw new CalcError(6);
        Extended ea = new(X), eb = new(Y);
        Extended[] terms = [new Extended(DecimalFloat.One), ea, ea * ea, eb, eb * eb, ea * eb];
        var updated = (DecimalFloat[])Registers.Clone();
        for (var offset = 0; offset < terms.Length; offset++)
        {
            var current = new Extended(Registers[1 + offset]);
            // A sum too large to hold is kept as the largest number, with no error.
            updated[1 + offset] = (removing ? current - terms[offset] : current + terms[offset]).Result.Value;
        }
        Registers = updated;
        LastX = X;
        X = Registers[1];
    }

    /// <summary>Two results placed in X and Y, lifting the stack for each as stack lift allows.</summary>
    private void PushPair(DecimalFloat first, DecimalFloat second)
    {
        Push(second);
        LiftEnabled = true;
        Push(first);
    }
}
