// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN12C.Engine;

/// <summary>A function that takes no further keys: one press, or a shift key and one press.</summary>
public enum Fn
{
    N, I, Pv, Pmt, Fv, Power, Reciprocal, PercentTotal, PercentChange, Percent,
    RunStop, RollDown, Swap, SigmaPlus, Add, Subtract, Multiply, Divide,
    Amortize, Interest, NetPresentValue, Round, RateOfReturn, BondPrice, BondYield,
    StraightLine, SumOfYears, DecliningBalance, ClearSigma, ClearFinancial, ClearRegisters,
    TwelveTimes, TwelveDivide, FirstFlow, NextFlow, FlowCount, Date, Begin, End,
    Sqrt, Exp, Ln, Frac, Int, DaysBetween, DayMonthYear, MonthDayYear, WeightedMean,
    Pse, XLessEqualY, XEqualZero, LastX, XEstimate, YEstimate, Factorial,
    Mean, StandardDeviation, SigmaMinus,
}

public static class Fns
{
    public static readonly IReadOnlyDictionary<Key, Fn> Plain = new Dictionary<Key, Fn>
    {
        [Key.N] = Fn.N, [Key.I] = Fn.I, [Key.Pv] = Fn.Pv, [Key.Pmt] = Fn.Pmt, [Key.Fv] = Fn.Fv,
        [Key.Yx] = Fn.Power, [Key.Inv] = Fn.Reciprocal, [Key.PercentT] = Fn.PercentTotal,
        [Key.DeltaPercent] = Fn.PercentChange, [Key.Percent] = Fn.Percent, [Key.Rs] = Fn.RunStop,
        [Key.RollDown] = Fn.RollDown, [Key.Swap] = Fn.Swap, [Key.SigmaPlus] = Fn.SigmaPlus,
        [Key.Add] = Fn.Add, [Key.Subtract] = Fn.Subtract, [Key.Multiply] = Fn.Multiply, [Key.Divide] = Fn.Divide,
    };

    public static readonly IReadOnlyDictionary<Key, Fn> Gold = new Dictionary<Key, Fn>
    {
        [Key.N] = Fn.Amortize, [Key.I] = Fn.Interest, [Key.Pv] = Fn.NetPresentValue, [Key.Pmt] = Fn.Round,
        [Key.Fv] = Fn.RateOfReturn, [Key.Yx] = Fn.BondPrice, [Key.Inv] = Fn.BondYield,
        [Key.PercentT] = Fn.StraightLine, [Key.DeltaPercent] = Fn.SumOfYears, [Key.Percent] = Fn.DecliningBalance,
        [Key.Sst] = Fn.ClearSigma, [Key.Swap] = Fn.ClearFinancial, [Key.Clx] = Fn.ClearRegisters,
    };

    public static readonly IReadOnlyDictionary<Key, Fn> Blue = new Dictionary<Key, Fn>
    {
        [Key.N] = Fn.TwelveTimes, [Key.I] = Fn.TwelveDivide, [Key.Pv] = Fn.FirstFlow, [Key.Pmt] = Fn.NextFlow,
        [Key.Fv] = Fn.FlowCount, [Key.Chs] = Fn.Date, [Key.D7] = Fn.Begin, [Key.D8] = Fn.End,
        [Key.Yx] = Fn.Sqrt, [Key.Inv] = Fn.Exp, [Key.PercentT] = Fn.Ln, [Key.DeltaPercent] = Fn.Frac,
        [Key.Percent] = Fn.Int, [Key.Eex] = Fn.DaysBetween, [Key.D4] = Fn.DayMonthYear,
        [Key.D5] = Fn.MonthDayYear, [Key.D6] = Fn.WeightedMean, [Key.Rs] = Fn.Pse, [Key.Swap] = Fn.XLessEqualY,
        [Key.Clx] = Fn.XEqualZero, [Key.Enter] = Fn.LastX, [Key.D1] = Fn.XEstimate, [Key.D2] = Fn.YEstimate,
        [Key.D3] = Fn.Factorial, [Key.D0] = Fn.Mean, [Key.Dot] = Fn.StandardDeviation,
        [Key.SigmaPlus] = Fn.SigmaMinus,
    };

    private static readonly Dictionary<Fn, string[]> AllCodes = MakeCodes();

    private static Dictionary<Fn, string[]> MakeCodes()
    {
        var codes = new Dictionary<Fn, string[]>();
        foreach (var (key, fn) in Plain) codes[fn] = [key.Keycode()];
        // A digit key under a shift key is a function, and its code takes two positions.
        foreach (var (key, fn) in Gold) codes[fn] = ["42", key.Digit() == null ? key.Keycode() : " " + key.Keycode()];
        foreach (var (key, fn) in Blue) codes[fn] = ["43", key.Digit() == null ? key.Keycode() : " " + key.Keycode()];
        return codes;
    }

    public static string[] Codes(this Fn fn) => AllCodes.TryGetValue(fn, out var codes) ? codes : [];

    /// <summary>0 to 4 for the five financial keys.</summary>
    public static int? Financial(this Fn fn) => fn switch
    {
        Fn.N => 0,
        Fn.I => 1,
        Fn.Pv => 2,
        Fn.Pmt => 3,
        Fn.Fv => 4,
        _ => null,
    };
}

/// <summary>The arithmetic a STO can do on a register.</summary>
public enum Arithmetic
{
    Add, Subtract, Multiply, Divide,
}

public static class Arithmetics
{
    public static Arithmetic? ForKey(Key key) => key switch
    {
        Key.Add => Arithmetic.Add,
        Key.Subtract => Arithmetic.Subtract,
        Key.Multiply => Arithmetic.Multiply,
        Key.Divide => Arithmetic.Divide,
        _ => null,
    };

    public static string Code(this Arithmetic arithmetic) => arithmetic switch
    {
        Arithmetic.Add => "40",
        Arithmetic.Subtract => "30",
        Arithmetic.Multiply => "20",
        _ => "10",
    };
}

public enum OpKind
{
    Digit, Dot, Eex, Chs, Enter, Clx,
    Fn,
    /// <summary>R0 to R9 are 0 to 9, and R.0 to R.9 are 10 to 19.</summary>
    Sto, Rcl,
    /// <summary>n, i, PV, PMT and FV are 0 to 4.</summary>
    StoFinancial, RclFinancial,
    /// <summary>RCL g CFj and RCL g Nj.</summary>
    RclFlow, RclFlowCount,
    /// <summary>
    /// RCL g R/S, which the keyboard does not show: it checks n as RCL g CFj does and
    /// recalls nothing.
    /// </summary>
    RclNothing,
    /// <summary>RCL g 12× and RCL g 12÷: n as years, and i as a yearly rate.</summary>
    RclYears, RclYearlyRate,
    Fix, Sci,
    Gto,
    // These are never program lines.
    GotoLine, Sst, Bst, ProgramMode, ClearProgram, ClearPrefix, Memory, Compound,
}

/// <summary>What the keys pressed so far amount to.</summary>
public enum ParseKind
{
    Incomplete, Invalid, Op,
}

/// <summary>One instruction: what a program line holds, or what a key sequence does at once.</summary>
/// <param name="Kind">Which instruction.</param>
/// <param name="Arg">The digit, register, financial register, number of places or line it names.</param>
/// <param name="Arith">The storage arithmetic of a STO.</param>
/// <param name="Fn">The function of an <see cref="OpKind.Fn"/>.</param>
public readonly record struct Op(OpKind Kind, int Arg = 0, Arithmetic? Arith = null, Fn Fn = default)
{
    public static Op Digit(int digit) => new(OpKind.Digit, digit);
    public static Op OfFn(Fn fn) => new(OpKind.Fn, Fn: fn);
    public static Op Sto(int register, Arithmetic? arithmetic = null) => new(OpKind.Sto, register, arithmetic);
    public static Op Rcl(int register) => new(OpKind.Rcl, register);
    public static Op StoFinancial(int index) => new(OpKind.StoFinancial, index);
    public static Op RclFinancial(int index) => new(OpKind.RclFinancial, index);
    public static Op Fix(int places) => new(OpKind.Fix, places);
    public static Op Gto(int line) => new(OpKind.Gto, line);
    public static Op GotoLine(int line) => new(OpKind.GotoLine, line);
    public static Op Of(OpKind kind) => new(kind);

    public bool IsFn(Fn fn) => Kind == OpKind.Fn && Fn == fn;

    /// <summary>True for the instructions that act at once in Program mode and are never recorded.</summary>
    public bool IsImmediate => Kind switch
    {
        OpKind.GotoLine or OpKind.Sst or OpKind.Bst or OpKind.ProgramMode or OpKind.ClearProgram
            or OpKind.ClearPrefix or OpKind.Memory or OpKind.Compound => true,
        // D.MY and M.DY are set at once, even in Program mode. CLEAR REG is never a line
        // either, and does nothing there.
        OpKind.Fn => Fn is Fn.DayMonthYear or Fn.MonthDayYear or Fn.ClearRegisters,
        _ => false,
    };

    /// <summary>The keycodes a program line shows.</summary>
    public string[] Codes => Kind switch
    {
        OpKind.Digit => [Arg.ToString()],
        OpKind.Dot => ["48"],
        OpKind.Eex => ["26"],
        OpKind.Chs => ["16"],
        OpKind.Enter => ["36"],
        OpKind.Clx => ["35"],
        OpKind.Fn => Fn.Codes(),
        OpKind.Sto when Arith is { } arithmetic => ["44", arithmetic.Code(), Arg.ToString()],
        OpKind.Sto => Arg < 10 ? ["44", Arg.ToString()] : ["44", "48", (Arg - 10).ToString()],
        OpKind.Rcl => Arg < 10 ? ["45", Arg.ToString()] : ["45", "48", (Arg - 10).ToString()],
        OpKind.StoFinancial => ["44", (11 + Arg).ToString()],
        OpKind.RclFinancial => ["45", (11 + Arg).ToString()],
        OpKind.RclYears => ["45", "43", "11"],
        OpKind.RclYearlyRate => ["45", "43", "12"],
        OpKind.RclFlow => ["45", "43", "14"],
        OpKind.RclFlowCount => ["45", "43", "15"],
        OpKind.RclNothing => ["45", "43", "31"],
        OpKind.Fix => ["42", Arg.ToString()],
        OpKind.Sci => ["42", "48"],
        OpKind.Gto => ["43", "33", DecimalFloat.Padded((ulong)Arg, 2)],
        _ => [],
    };

    private static (ParseKind, Op) Incomplete => (ParseKind.Incomplete, default);
    private static (ParseKind, Op) Invalid => (ParseKind.Invalid, default);
    private static (ParseKind, Op) Parsed(Op op) => (ParseKind.Op, op);

    /// <summary>What the keys pressed so far amount to.</summary>
    public static (ParseKind Kind, Op Op) Classify(IReadOnlyList<Key> keys)
    {
        if (keys.Count == 0) return Incomplete;
        var first = keys[0];
        var rest = keys.Skip(1).ToArray();
        switch (first)
        {
            case Key.ShiftF:
            {
                if (rest.Length == 0) return Incomplete;
                var key = rest[0];
                if (Fns.Gold.TryGetValue(key, out var fn)) return Parsed(OfFn(fn));
                if (key.Digit() is { } digit) return Parsed(Fix(digit));
                return key switch
                {
                    Key.Dot => Parsed(Of(OpKind.Sci)),
                    Key.Rs => Parsed(Of(OpKind.ProgramMode)),
                    Key.RollDown => Parsed(Of(OpKind.ClearProgram)),
                    Key.Enter => Parsed(Of(OpKind.ClearPrefix)),
                    // A key with no gold legend acts as it does on its own.
                    _ => Invalid,
                };
            }
            case Key.ShiftG:
            {
                if (rest.Length == 0) return Incomplete;
                var key = rest[0];
                if (key == Key.RollDown) return ClassifyGoto(rest.AsSpan(1));
                if (Fns.Blue.TryGetValue(key, out var fn)) return Parsed(OfFn(fn));
                return key switch
                {
                    Key.Sst => Parsed(Of(OpKind.Bst)),
                    Key.D9 => Parsed(Of(OpKind.Memory)),
                    _ => Invalid,
                };
            }
            case Key.Sto:
            {
                if (rest.Length == 0) return Incomplete;
                var key = rest[0];
                if (key.Digit() is { } digit) return Parsed(Sto(digit));
                if (key.Financial() is { } index) return Parsed(StoFinancial(index));
                if (key == Key.Eex) return Parsed(Of(OpKind.Compound));
                if (key == Key.Dot)
                {
                    if (rest.Length <= 1) return Incomplete;
                    return rest[1].Digit() is { } register ? Parsed(Sto(10 + register)) : Invalid;
                }
                if (Arithmetics.ForKey(key) is { } arithmetic)
                {
                    if (rest.Length <= 1) return Incomplete;
                    if (rest[1].Digit() is { } register) return Parsed(Sto(register, arithmetic));
                    // R.0 to R.9 take no storage arithmetic, and the point alone is refused.
                    if (rest[1] == Key.Dot) return Parsed(Sto(10, arithmetic));
                    return Invalid;
                }
                return Invalid;
            }
            case Key.Rcl:
            {
                if (rest.Length == 0) return Incomplete;
                var key = rest[0];
                if (key.Digit() is { } digit) return Parsed(Rcl(digit));
                if (key.Financial() is { } index) return Parsed(RclFinancial(index));
                if (key == Key.Dot)
                {
                    if (rest.Length <= 1) return Incomplete;
                    return rest[1].Digit() is { } register ? Parsed(Rcl(10 + register)) : Invalid;
                }
                if (key == Key.ShiftG)
                {
                    if (rest.Length <= 1) return Incomplete;
                    return rest[1] switch
                    {
                        Key.N => Parsed(Of(OpKind.RclYears)),
                        Key.I => Parsed(Of(OpKind.RclYearlyRate)),
                        Key.Pmt => Parsed(Of(OpKind.RclFlow)),
                        Key.Fv => Parsed(Of(OpKind.RclFlowCount)),
                        Key.Rs => Parsed(Of(OpKind.RclNothing)),
                        _ => Invalid,
                    };
                }
                return Invalid;
            }
            default:
            {
                if (rest.Length != 0) return Invalid;
                if (first.Digit() is { } digit) return Parsed(Digit(digit));
                if (Fns.Plain.TryGetValue(first, out var fn)) return Parsed(OfFn(fn));
                return first switch
                {
                    Key.Dot => Parsed(Of(OpKind.Dot)),
                    Key.Eex => Parsed(Of(OpKind.Eex)),
                    Key.Chs => Parsed(Of(OpKind.Chs)),
                    Key.Enter => Parsed(Of(OpKind.Enter)),
                    Key.Clx => Parsed(Of(OpKind.Clx)),
                    Key.Sst => Parsed(Of(OpKind.Sst)),
                    _ => Invalid,
                };
            }
        }
    }

    /// <summary>g GTO and two digits, or g GTO, the point and two digits to go to a line by hand.</summary>
    private static (ParseKind, Op) ClassifyGoto(ReadOnlySpan<Key> keys)
    {
        // A decimal point anywhere among the digits makes it GTO . and is not a digit itself.
        var byHand = false;
        var digits = new List<Key>();
        foreach (var key in keys)
        {
            if (key == Key.Dot) byHand = true;
            else digits.Add(key);
        }
        foreach (var key in digits)
            if (key.Digit() == null) return Invalid;
        if (digits.Count != 2) return digits.Count < 2 ? Incomplete : Invalid;
        var line = digits[0].Digit()!.Value * 10 + digits[1].Digit()!.Value;
        return Parsed(byHand ? GotoLine(line) : Gto(line));
    }
}
