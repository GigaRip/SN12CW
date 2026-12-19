// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN12C.Engine.Tests;

/// <summary>Continuous memory: what is kept between launches.</summary>
public class StoreTests
{
    private static Calculator Relaunch(Machine machine) =>
        CalculatorStore.Load(CalculatorStore.Save(machine.Calculator)) ?? new Calculator();

    private static string State(Calculator calculator) => CalculatorStore.Save(calculator);

    [Fact]
    public void NothingSavedIsNoCalculator()
    {
        Assert.Null(CalculatorStore.Load(null));
        Assert.Null(CalculatorStore.Load(""));
    }

    [Fact]
    public void EverythingIsKeptBetweenLaunches()
    {
        var first = new Machine();
        // A stack, LAST X, a register, the format, BEGIN, D.MY, a financial register, a
        // statistic, a cash flow and a program. Keys are named by their faces: f R/S is
        // P/R, g Rdn is GTO, g 7 is BEG and g 4 is D.MY.
        first.Press("f R/S 2 * g Rdn 00 f R/S");
        first.Press("f 4 g 7 g 4 7 STO 1 360 n .5 i");
        first.Press("1 ENTER 2 S+ 100 g PMT 6 ENTER 5 +");

        var second = Relaunch(first);
        Assert.Equal(State(first.Calculator), State(second));
        Assert.Equal(first.Calculator.Display, second.Display);
        Assert.Equal(8, second.Program.Count);
        Assert.True(second.Begin && second.DayMonthYear);
        Assert.Equal(DecimalFloat.FromInt(360), second.Financial[0]);
        // The program still runs.
        var machine = new Machine { Calculator = second };
        machine.Press("8 R/S");
        Assert.Equal(DecimalFloat.FromInt(16), machine.Calculator.X);
    }

    [Fact]
    public void ItWakesInRunModeWithNothingRunning()
    {
        var first = new Machine();
        first.Press("f R/S 1 +");
        Assert.True(first.Calculator.ProgramMode);

        var second = Relaunch(first);
        Assert.False(second.ProgramMode);
        Assert.False(second.Running);
        Assert.Equal(first.Calculator.Program, second.Program);
    }

    [Fact]
    public void APrefixHalfKeyedIsForgotten()
    {
        var first = new Machine();
        first.Press("5 STO");

        // The next key is another digit of the number being keyed, not the register to
        // store it in.
        var second = new Machine { Calculator = Relaunch(first) };
        second.Press("3");
        Assert.Equal(DecimalFloat.FromInt(53), second.Calculator.X);
        Assert.Equal(DecimalFloat.Zero, second.Calculator.Registers[3]);
    }

    [Fact]
    public void SavedStateThatCannotBeReadIsNoCalculator()
    {
        Assert.Null(CalculatorStore.Load("not a calculator"));
        Assert.Null(CalculatorStore.Load("{\"Registers\":[]}"));
        Assert.Null(CalculatorStore.Load("{\"X\":\"12e400\"}"));
    }

    [Fact]
    public void OffIsKeptToo()
    {
        var first = new Machine();
        first.Press("4 ENTER ON");
        Assert.False(first.Calculator.IsOn);

        var second = new Machine { Calculator = Relaunch(first) };
        Assert.False(second.Calculator.IsOn);
        second.Press("ON");
        Assert.True(second.Calculator.IsOn);
        Assert.Equal(DecimalFloat.FromInt(4), second.Calculator.X);
    }

    [Fact]
    public void AMemoryFullOfProgramIsKept()
    {
        var first = new Machine();
        first.Press("f R/S f Rdn");
        for (var line = 0; line < 30; line++) first.Press("STO + 1");
        first.Press("f R/S 1.5 EEX 20 CHS STO 5");

        var second = Relaunch(first);
        Assert.Equal(first.Calculator.Program, second.Program);
        Assert.Equal(first.Calculator.Registers, second.Registers);
        Assert.Equal(first.Calculator.X, second.X);
    }
}
