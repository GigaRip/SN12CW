// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN12C.Engine.Tests;

/// <summary>
/// Drives the calculator by key names, as the handbook's examples are written.
///
/// A key is named by what is printed on its face, and a shifted function by the shift
/// followed by that face, so <c>g yx</c> is √x. A run of digits, such as <c>123.4</c>, is keyed
/// one key at a time. <c>Rdn</c> is R↓, <c>x&lt;&gt;y</c> the exchange key, <c>D%</c> is Δ% and <c>S+</c> is Σ+.
/// </summary>
public sealed class Machine
{
    public Calculator Calculator = new();

    private static readonly Dictionary<string, Key> Names = new()
    {
        ["0"] = Key.D0, ["1"] = Key.D1, ["2"] = Key.D2, ["3"] = Key.D3, ["4"] = Key.D4,
        ["5"] = Key.D5, ["6"] = Key.D6, ["7"] = Key.D7, ["8"] = Key.D8, ["9"] = Key.D9,
        ["."] = Key.Dot, ["ENTER"] = Key.Enter, ["+"] = Key.Add, ["-"] = Key.Subtract,
        ["*"] = Key.Multiply, ["/"] = Key.Divide, ["f"] = Key.ShiftF, ["g"] = Key.ShiftG,
        ["STO"] = Key.Sto, ["RCL"] = Key.Rcl, ["CHS"] = Key.Chs, ["EEX"] = Key.Eex,
        ["n"] = Key.N, ["i"] = Key.I, ["PV"] = Key.Pv, ["PMT"] = Key.Pmt, ["FV"] = Key.Fv,
        ["yx"] = Key.Yx, ["1/x"] = Key.Inv, ["%T"] = Key.PercentT, ["D%"] = Key.DeltaPercent,
        ["%"] = Key.Percent, ["R/S"] = Key.Rs, ["SST"] = Key.Sst, ["Rdn"] = Key.RollDown,
        ["x<>y"] = Key.Swap, ["CLx"] = Key.Clx, ["S+"] = Key.SigmaPlus, ["ON"] = Key.On,
    };

    public static List<Key> Keys(string text)
    {
        var keys = new List<Key>();
        foreach (var token in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (Names.TryGetValue(token, out var key)) keys.Add(key);
            else keys.AddRange(token.Select(character => Names[character.ToString()]));
        }
        return keys;
    }

    /// <summary>Presses the keys, running any program they start to its end, and returns the display.</summary>
    public string Press(string text)
    {
        foreach (var key in Keys(text))
        {
            Calculator.Press(key);
            Finish();
        }
        return Display;
    }

    public void Finish()
    {
        var steps = 0;
        while ((Calculator.Running || Calculator.Pausing) && steps < 2_000_000)
        {
            if (Calculator.Pausing)
            {
                Calculator.Pausing = false;
                Calculator.Running = true;
            }
            Calculator.Step();
            steps += 1;
        }
    }

    /// <summary>What the display shows while the last of the keys is held down.</summary>
    public string Hold(string text)
    {
        var keys = Keys(text);
        foreach (var key in keys.Take(keys.Count - 1)) Calculator.Press(key);
        Calculator.KeyDown(keys[^1]);
        var shown = Display;
        Calculator.KeyUp();
        Finish();
        return shown;
    }

    public string Display => Calculator.Display.Text;
}

// Every display expected below is what HP's own firmware showed for the same keys.

public class ArithmeticTests
{
    [Fact]
    public void StackArithmetic()
    {
        var m = new Machine();
        Assert.Equal("3.00", m.Press("1 ENTER 2 +"));
        Assert.Equal("5.50", m.Press("9 ENTER 17 + 4 - 4 /"));
        Assert.Equal("1.41", m.Press("2 g yx"));
        Assert.Equal("2.00", m.Press("g ENTER"));
        Assert.Equal("3.00", m.Press("3 ENTER 4 x<>y"));
        Assert.Equal("4.00", m.Press("Rdn"));
    }

    [Fact]
    public void Percentages()
    {
        var m = new Machine();
        Assert.Equal("50.00", m.Press("200 ENTER 25 %"));
        Assert.Equal("250.00", m.Press("+"));
        Assert.Equal("-10.41", m.Press("15.76 ENTER 14.12 D%"));
        Assert.Equal("20.00", m.Press("250 ENTER 50 %T"));
    }

    [Fact]
    public void NumberFunctions()
    {
        var m = new Machine();
        Assert.Equal("120.00", m.Press("5 g 3"));
        Assert.Equal("1,024.00", m.Press("2 ENTER 10 yx"));
        Assert.Equal("0.25", m.Press("4 1/x"));
        Assert.Equal("2.72", m.Press("1 g 1/x"));
        Assert.Equal("1.00", m.Press("g %T"));
        Assert.Equal("0.75", m.Press("3.75 g D%"));
        Assert.Equal("3.00", m.Press("3.75 g %"));
        Assert.Equal("0.67", m.Press("2 ENTER 3 / f PMT"));
    }

    [Fact]
    public void DisplayFormats()
    {
        var m = new Machine();
        Assert.Equal("3.1416", m.Press("3.14159265 f 4"));
        Assert.Equal("3.141592650", m.Press("f 9"));
        Assert.Equal("3.141592 00", m.Press("f ."));
        Assert.Equal("3.14", m.Press("f 2"));
        Assert.Equal("1.000000 12", m.Press("1 EEX 12 ENTER"));
        Assert.Equal("-12,345.678", m.Press("12345.678 CHS"));
    }

    [Fact]
    public void Registers()
    {
        var m = new Machine();
        Assert.Equal("8.00", m.Press("5 STO 1 3 STO + 1 RCL 1"));
        Assert.Equal("7.00", m.Press("7 STO . 5 CLx RCL . 5"));
        Assert.Equal("16.00", m.Press("2 STO * 1 RCL 1"));
        Assert.Equal("4.00", m.Press("4 STO / 1 RCL 1"));
        Assert.Equal("3.00", m.Press("1 STO - 1 RCL 1"));
    }
}

public class FinancialTests
{
    [Fact]
    public void AMortgagePayment()
    {
        var m = new Machine();
        Assert.Equal("-599.55", m.Press("f CLx 360 n .5 i 100000 PV PMT"));
        Assert.Equal("-596.57", m.Press("g 7 PMT"));
        Assert.Equal("-599.55", m.Press("g 8 PMT"));
    }

    [Fact]
    public void SolvingForTheOtherFour()
    {
        var m = new Machine();
        Assert.Equal("70.00", m.Press("f CLx 1 i 1000 CHS PV 2000 FV n"));
        Assert.Equal("1.53", m.Press("f CLx 12 n 1000 CHS PV 1200 FV i"));
        Assert.Equal("772.17", m.Press("f CLx 10 n 5 i 100 CHS PMT PV"));
        Assert.Equal("1,257.79", m.Press("f CLx 10 n 5 i 100 CHS PMT FV"));
        Assert.Equal("360.00", m.Press("30 g n"));
        Assert.Equal("0.50", m.Press("6 g i"));
    }

    [Fact]
    public void Amortization()
    {
        var m = new Machine();
        Assert.Equal("-5,966.60", m.Press("f CLx 360 n .5 i 100000 PV PMT 12 f n"));
        Assert.Equal("-1,228.00", m.Press("x<>y"));
        Assert.Equal("98,772.00", m.Press("RCL PV"));
        Assert.Equal("372.00", m.Press("RCL n"));
    }

    [Fact]
    public void SimpleInterest()
    {
        var m = new Machine();
        Assert.Equal("5.25", m.Press("f CLx 60 n 7 i 450 CHS PV f i"));
        Assert.Equal("450.00", m.Press("Rdn"));
        Assert.Equal("5.18", m.Press("Rdn"));
    }

    [Fact]
    public void NetPresentValueAndRateOfReturn()
    {
        var m = new Machine();
        Assert.Equal("-21.04", m.Press("f CLx 1000 CHS g PV 300 g PMT 400 g PMT 500 g PMT 10 i f PV"));
        Assert.Equal("8.90", m.Press("f FV"));
        Assert.Equal("3.00", m.Press("RCL n"));
    }

    [Fact]
    public void GroupedCashFlows()
    {
        var m = new Machine();
        Assert.Equal("335.71", m.Press("f CLx 5000 CHS g PV 1500 g PMT 3 g FV 2000 g PMT 8 i f PV"));
        Assert.Equal("10.85", m.Press("f FV"));
    }

    [Fact]
    public void StraightLineSumOfYearsAndDecliningBalance()
    {
        var m = new Machine();
        Assert.Equal("1,900.00", m.Press("f CLx 10000 PV 500 FV 5 n 1 f %T"));
        Assert.Equal("7,600.00", m.Press("x<>y"));
        Assert.Equal("2,533.33", m.Press("2 f D%"));
        Assert.Equal("3,800.00", m.Press("x<>y"));
        Assert.Equal("4,000.00", m.Press("200 i 1 f %"));
        Assert.Equal("5,500.00", m.Press("x<>y"));
    }

    [Fact]
    public void BondPriceAndYield()
    {
        var m = new Machine();
        Assert.Equal("120.38", m.Press("f CLx 4.75 i 6.75 PMT 4.282004 ENTER 6.042018 f yx"));
        Assert.Equal("123.07", m.Press("+"));
        Assert.Equal("4.60", m.Press("f CLx 122.125 PV 6.75 PMT 4.282004 ENTER 6.042018 f 1/x"));
    }
}

public class CalendarTests
{
    [Fact]
    public void ADateSomeDaysOn()
    {
        var m = new Machine();
        Assert.Equal("5,19,2004 3", m.Press("4.192004 ENTER 30 g CHS"));
        Assert.Equal("19,05,2004 3", m.Press("g 4 19.042004 ENTER 30 g CHS"));
        Assert.Equal("19.05", m.Press("g 5"));
    }

    [Fact]
    public void DaysBetweenDates()
    {
        var m = new Machine();
        Assert.Equal("359.00", m.Press("1.012000 ENTER 12.252000 g EEX"));
        Assert.Equal("354.00", m.Press("x<>y"));
    }

    [Fact]
    public void ADateThatDoesNotExist()
    {
        var m = new Machine();
        Assert.Equal("Error 8", m.Press("2.302001 ENTER 1 g CHS"));
    }
}

public class StatisticsTests
{
    [Fact]
    public void MeanAndDeviation()
    {
        var m = new Machine();
        Assert.Equal("3.00", m.Press("f SST 1 ENTER 2 S+ 3 ENTER 4 S+ 5 ENTER 7 S+"));
        Assert.Equal("4.33", m.Press("g 0"));
        Assert.Equal("3.00", m.Press("x<>y"));
        Assert.Equal("2.52", m.Press("g ."));
        Assert.Equal("2.00", m.Press("x<>y"));
    }

    [Fact]
    public void EstimatesAndCorrelation()
    {
        var m = new Machine();
        Assert.Equal("2.74", m.Press("f SST 1 ENTER 2 S+ 3 ENTER 4 S+ 5 ENTER 7 S+ 4 g 2"));
        Assert.Equal("0.99", m.Press("x<>y"));
        Assert.Equal("5.60", m.Press("4 g 1"));
        Assert.Equal("2.00", m.Press("9 ENTER 9 g S+ RCL 1"));
    }

    [Fact]
    public void WeightedMean()
    {
        var m = new Machine();
        Assert.Equal("4.60", m.Press("f SST 3 ENTER 1 S+ 4 ENTER 2 S+ 5 ENTER 7 S+ g 6"));
    }

    [Fact]
    public void TooFewPoints()
    {
        var m = new Machine();
        Assert.Equal("Error 2", m.Press("f SST g 0"));
    }

    [Fact]
    public void CorrelationOfVeryLargePointsOverflows()
    {
        // The squares of these numbers are past the largest number, and r comes from the
        // root of a number near 1E252. The HP-12C's square root halves an exponent of 250
        // or more wrongly, which leaves r past the largest number as well.
        var m = new Machine();
        Assert.Equal("9.999999 99", m.Press("f SST 2.05 CHS EEX 55 ENTER 9.56 EEX 70 S+ 8.71 CHS EEX 3 g 2 x<>y"));
        Assert.Equal("-9.999999 99", m.Press("f SST 4.62 EEX 90 ENTER 3.86 EEX 55 S+ 9.83 CHS EEX 13 g 2 x<>y"));
    }

    [Fact]
    public void CorrelationOfVerySmallPointsUnderflows()
    {
        // The same fault with an exponent below -250 leaves r too small to hold.
        var m = new Machine();
        Assert.Equal("0.00", m.Press("f SST 1.22 CHS EEX 53 CHS ENTER 6.31 EEX 77 CHS S+ 4.90 EEX 56 g 2 x<>y"));
    }

    [Fact]
    public void CorrelationOfLargePointsShortOfTheFault()
    {
        // Roots of numbers up to 1E249 are right, and r stays between -1 and 1.
        var m = new Machine();
        Assert.Equal("-1.00", m.Press("f SST 2 EEX 60 ENTER 3 EEX 60 S+ 5 g 2 x<>y"));
    }
}

public class ProgramTests
{
    [Fact]
    public void AProgramThatDoubles()
    {
        var m = new Machine();
        Assert.Equal("01-      2", m.Press("f R/S f Rdn 2"));
        Assert.Equal("02-     20", m.Press("*"));
        Assert.Equal("03-43,33 00", m.Press("g Rdn 00"));
        Assert.Equal("10.00", m.Press("f R/S 5 R/S"));
        Assert.Equal("42.00", m.Press("21 R/S"));
    }

    [Fact]
    public void ASteppedPauseDoesNotRunOn()
    {
        var m = new Machine();
        // 01 PSE, 02 1, 03 +. Stepping the pause leaves the program stopped on line 02.
        m.Press("f R/S f Rdn g R/S 1 + f R/S f Rdn");
        Assert.Equal("5.00", m.Press("5 SST"));
        Assert.Equal(2, m.Calculator.Pc);
        Assert.False(m.Calculator.Pausing);
    }

    [Fact]
    public void MemoryGrowsBySevenLines()
    {
        var m = new Machine();
        Assert.Equal("08-      8", m.Press("f R/S f Rdn 1 2 3 4 5 6 7 8"));
        Assert.Equal("09-      9", m.Press("9"));
    }

    [Fact]
    public void AConditionalSkipsALine()
    {
        var m = new Machine();
        Assert.Equal("12.00", m.Press("f R/S f Rdn g CLx 1 2 g Rdn 00 f R/S 0 R/S"));
        Assert.Equal("2.00", m.Press("5 R/S"));
    }

    [Fact]
    public void SteppingThroughAProgram()
    {
        var m = new Machine();
        Assert.Equal("42.", m.Press("f R/S f Rdn 2 * g Rdn 00 f R/S 4 SST"));
        Assert.Equal("0.00", m.Press("SST"));
        Assert.Equal("0.00", m.Press("SST"));
    }

    [Fact]
    public void ATestThatFailsAtTheKeyboardSkipsALine()
    {
        var m = new Machine();
        m.Press("f R/S f Rdn 1 2 3 f R/S g Rdn 01");
        // x is 5, so x=0 fails and line 01 is passed over.
        m.Press("5 g CLx");
        Assert.Equal(2, m.Calculator.Pc);
        // x=0 holds, and the program stays where it is.
        m.Press("0 g CLx");
        Assert.Equal(2, m.Calculator.Pc);
        // 5 is not less than or equal to 3.
        m.Press("3 ENTER 5 g x<>y");
        Assert.Equal(3, m.Calculator.Pc);
        Assert.Equal("03-      3", m.Press("f R/S"));
    }

    [Fact]
    public void ASkipFromTheLastLineGoesToLineZeroAndOnToLineOne()
    {
        var m = new Machine();
        m.Press("f R/S f Rdn 1 2 3 f R/S g Rdn 08 5 g CLx");
        Assert.Equal(0, m.Calculator.Pc);
        m.Press("g CLx");
        Assert.Equal(1, m.Calculator.Pc);
        // SST then shows and runs the line the skip stopped on.
        Assert.Equal("02-      2", m.Hold("g CLx SST"));
    }

    [Fact]
    public void ClearRegSendsTheProgramToLineZero()
    {
        var m = new Machine();
        m.Press("f R/S f Rdn 1 2 3 f R/S g Rdn 02 f CLx");
        Assert.Equal(0, m.Calculator.Pc);
        Assert.Equal("00-", m.Press("f R/S"));
    }

    [Fact]
    public void ClearRegDoesNothingInProgramMode()
    {
        var m = new Machine();
        m.Press("7 STO 1 9 n 4 ENTER 5 ENTER 6");
        Assert.Equal("00-", m.Press("f R/S f CLx"));
        Assert.Equal("6.00", m.Press("f R/S"));
        Assert.Equal("5.00", m.Press("x<>y"));
        Assert.Equal("7.00", m.Press("RCL 1"));
        Assert.Equal("9.00", m.Press("RCL n"));
    }

    [Fact]
    public void APointInsideGTOGoesToTheLineByHand()
    {
        var m = new Machine();
        // In Run mode the point starts no number, and the GTO still takes its second digit.
        Assert.Equal("3.00", m.Press("3 ENTER g Rdn 0 . 7"));
        Assert.Equal(7, m.Calculator.Pc);
        // In Program mode it makes GTO . of it: the program moves, and no line goes in.
        Assert.Equal("04-43,33 00", m.Press("f R/S f Rdn 1 g Rdn 0 . 4"));
        Assert.Equal("01-      1", m.Press("g Rdn . 0 . 1"));
    }

    [Fact]
    public void ASteppedFinancialKeyCalculatesAfterASteppedStore()
    {
        var m = new Machine();
        // 01 6, 02 0, 03 n, 04 PMT. PMT straight after n being stored works out the payment.
        m.Press("f R/S f Rdn 6 0 n PMT f R/S");
        Assert.Equal("60.00", m.Press("SST SST SST"));
        Assert.Equal("0.00", m.Press("SST"));
        Assert.Equal("0.00", m.Press("RCL PMT"));
        // And when R/S carries on from the store.
        m.Press("f CLx f R/S f Rdn 6 0 n PMT f R/S SST SST SST R/S");
        Assert.Equal("0.00", m.Press("RCL PMT"));
    }

    [Fact]
    public void RecallGRunStopRecallsNothing()
    {
        var m = new Machine();
        // With n at zero the stack lifts and X stays: 6, 6 and 8, then the 7 lifts it again.
        Assert.Equal("6.00", m.Press("8 ENTER 6 RCL g R/S"));
        Assert.Equal("6.00", m.Press("7 x<>y"));
        Assert.Equal("7.00", m.Press("Rdn"));
        Assert.Equal("6.00", m.Press("Rdn"));
        // It checks n as RCL g CFj does.
        Assert.Equal("Error 6", m.Press("21 n RCL g R/S"));
        // In a program it is a line of its own, not an R/S.
        Assert.Equal("02-45,43 31", m.Press("CLx f R/S f Rdn 1 RCL g R/S"));
    }

    [Fact]
    public void ARunningProgramStopsOnALineThatOverflows()
    {
        var m = new Machine();
        m.Press("f R/S f Rdn * 7 f R/S");
        Assert.Equal("9.999999 99", m.Press("9 EEX 60 ENTER ENTER R/S"));
        // It stops on the line itself, and R/S would try it again.
        Assert.Equal("01-     20", m.Press("f R/S"));
        Assert.Equal("9.999999 99", m.Press("f R/S R/S"));
        // 70! is past the largest number too.
        m = new Machine();
        Assert.Equal("9.999999 99", m.Press("f R/S f Rdn 70 g 3 7 f R/S R/S"));
        Assert.Equal("03-  43  3", m.Press("f R/S"));
        // At the keyboard nothing stops: the next number goes in as usual.
        m = new Machine();
        Assert.Equal("7.", m.Press("9 EEX 60 ENTER 9 EEX 60 * 7"));
    }
}

// The financial functions at their edges, as the firmware has them.
public class FinancialEdgesTests
{
    [Fact]
    public void TwelveTimesAndTwelveDivideLeaveLastXAlone()
    {
        var m = new Machine();
        Assert.Equal("60.00", m.Press("3 ENTER 4 + 5 g n"));
        Assert.Equal("4.00", m.Press("g ENTER"));
        m = new Machine();
        Assert.Equal("0.42", m.Press("3 ENTER 4 + 5 g i"));
        Assert.Equal("4.00", m.Press("g ENTER"));
    }

    [Fact]
    public void StraightLineLongAfterTheLifeIsZero()
    {
        var m = new Machine();
        Assert.Equal("0.00", m.Press("1 EEX 8 n f %T"));
        Assert.Equal("0.00", m.Press("5 n 1000 PV 1 EEX 30 f %T"));
    }

    [Fact]
    public void AFinancialKeyStillCalculatesAfterDepreciation()
    {
        var m = new Machine();
        // SL straight after PV is stored leaves FV ready to be worked out.
        Assert.Equal("0.62", m.Press("8 n 5 PV f %T"));
        Assert.Equal("-5.00", m.Press("FV"));
        // A number keyed in between makes FV a store, as ever.
        m = new Machine();
        Assert.Equal("0.62", m.Press("8 n 5 PV 3 f %T"));
        Assert.Equal("0.62", m.Press("FV"));
    }

    [Fact]
    public void SumOfTheYearsDigitsLeavesANumberInPMT()
    {
        var m = new Machine();
        // A life of 8.25 years leaves 8 + 2 × 0.25.
        Assert.Equal("1.08", m.Press("8.25 n 5 PV 3 PMT 1 f D%"));
        Assert.Equal("8.50", m.Press("RCL PMT"));
        // Past the asset's life PMT is left alone.
        m = new Machine();
        Assert.Equal("0.00", m.Press("2 n 5 PV 3 PMT 9 f D%"));
        Assert.Equal("3.00", m.Press("RCL PMT"));
    }

    [Fact]
    public void ALifeOfTenDigitsIsRefused()
    {
        var m = new Machine();
        Assert.Equal("Error 5", m.Press("1 EEX 10 n 5 PV 2 f %T"));
        Assert.Equal("0.00", m.Press("CLx 1 EEX 9 n 2 f %T"));
    }

    [Fact]
    public void TwelveTimesPastTheLargestNumberIsErrorOne()
    {
        var m = new Machine();
        Assert.Equal("Error 1", m.Press("9 EEX 99 g n"));
        // The next number keyed in replaces X, and n is left alone.
        Assert.Equal("9.000000 99", m.Press("2"));
        Assert.Equal("0.00", m.Press("x<>y"));
        Assert.Equal("0.00", m.Press("RCL n"));
    }

    [Fact]
    public void PercentOfATotalKeepsATinyAnswer()
    {
        var m = new Machine();
        Assert.Equal("3.333333-99", m.Press("3 CHS EEX 50 ENTER 1 CHS EEX 50 CHS %T"));
    }

    [Fact]
    public void AmortizingAFractionOfAPaymentIsRefused()
    {
        var m = new Machine();
        m.Press("5 i 1000 PV 50 CHS PMT");
        Assert.Equal("Error 5", m.Press("2.5 f n"));
        Assert.Equal("-100.00", m.Press("CLx 2 f n"));
        Assert.Equal("1,000.00", m.Press("RCL PV"));
    }

    [Fact]
    public void AmortizingAtARateOfMinusOneHundredLeavesTwoZeros()
    {
        var m = new Machine();
        Assert.Equal("Error 5", m.Press("100 CHS i 1000 PV 3 ENTER 4 ENTER 7 f n"));
        Assert.Equal("0.00", m.Press("CLx"));
        Assert.Equal("0.00", m.Press("x<>y"));
        Assert.Equal("7.00", m.Press("Rdn Rdn"));
    }

    [Fact]
    public void AmortizingAfterSigmaPlusLosesTheNumberOfPayments()
    {
        var m = new Machine();
        // Σ+ disables stack lift, so the principal replaces the 1 it left in X.
        Assert.Equal("-50.00", m.Press("5 i 1000 PV 50 CHS PMT 7 ENTER 8 ENTER 3 S+ f n"));
        Assert.Equal("0.00", m.Press("x<>y"));
        Assert.Equal("8.00", m.Press("Rdn Rdn"));
        Assert.Equal("7.00", m.Press("Rdn"));
    }

    [Fact]
    public void AmortizingRoundsTheBalanceAsTheDisplayShowsIt()
    {
        var m = new Machine();
        // 7.93 is taken as 8, so the interest at 44% is 4 and not 3.
        Assert.Equal("-4.", m.Press("f 0 44 i 7.93 PV 8 CHS PMT 1 f n"));
        Assert.Equal("-4.", m.Press("x<>y"));
        Assert.Equal("4.", m.Press("RCL PV"));
    }

    [Fact]
    public void AmortizedInterestTakesThePaymentsSignWhenItRoundsToNothing()
    {
        var m = new Machine();
        Assert.Equal("-0.5", m.Press("g 7 f 0 267 n 16 i 3.55 PV PMT"));
        Assert.Equal("-10.", m.Press("8 f n"));
    }

    // The HP-12C works through any number of payments, at about six a second. SN-12C
    // stops at ten million, which would take the real one nineteen days.
    [Fact]
    public void AmortizingMoreThanTenMillionPaymentsIsRefused()
    {
        var m = new Machine();
        m.Press("5 i 10000 PV 200 CHS PMT");
        Assert.Equal("Error 5", m.Press("1 EEX 9 f n"));
        Assert.Equal("-7,175.14", m.Press("CLx 12 f n"));
    }
}
