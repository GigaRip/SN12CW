// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN12C.Engine;

/// <summary>Keystroke programming: memory, editing, and execution.</summary>
public sealed partial class Calculator
{
    // ---- Program mode: keying in and editing ----

    /// <summary>Records an instruction, or carries out one of the functions that edit the program.</summary>
    private bool ProgramEntry(Op op)
    {
        switch (op.Kind)
        {
            case OpKind.ProgramMode:
                // Leaving Program mode goes back to line 00.
                ProgramMode = false;
                Pc = 0;
                break;
            case OpKind.Sst:
                Pc = Pc >= Program.Count ? 0 : Pc + 1;
                break;
            case OpKind.Bst:
                Pc = Pc == 0 ? Program.Count : Pc - 1;
                break;
            case OpKind.GotoLine:
                if (op.Arg > Program.Count)
                {
                    Error = 4;
                    return true;
                }
                Pc = op.Arg;
                break;
            case OpKind.ClearProgram:
                Program = FreshProgram();
                Pc = 0;
                break;
            case OpKind.ClearPrefix:
                break;
            case OpKind.Memory:
                Transient = TransientDisplay.OfText(MemoryText);
                break;
            case OpKind.Compound:
                Compound = !Compound;
                break;
            case OpKind.Fn when op.Fn == Fn.DayMonthYear:
                DayMonthYear = true;
                break;
            case OpKind.Fn when op.Fn == Fn.MonthDayYear:
                DayMonthYear = false;
                break;
            case OpKind.Fn when op.Fn == Fn.ClearRegisters:
                // CLEAR REG does nothing in Program mode, and is not a line either.
                break;
            case OpKind.Sto when op.Arith != null && op.Arg > 4:
                // Storage arithmetic on a register that cannot take it is refused as it is keyed.
                Error = 4;
                break;
            default:
                if (Pc >= Program.Count)
                {
                    // The next seven lines take the highest storage register there still is.
                    if (Program.Count >= MaximumLines)
                    {
                        Error = 4;
                        return true;
                    }
                    Registers[RegisterCount - 1] = DecimalFloat.Zero;
                    Program.AddRange(Enumerable.Repeat(Op.Gto(0), LinesPerRegister));
                }
                Pc += 1;
                Program[Pc - 1] = op;
                break;
        }
        return true;
    }

    // ---- Running ----

    /// <summary>Runs the program until it stops, for the tools that play key sequences.</summary>
    public void Run(int maxSteps = 5_000_000)
    {
        var steps = 0;
        while (Running && steps < maxSteps)
        {
            Step();
            steps += 1;
        }
    }

    /// <summary>Executes the next line.</summary>
    public void Step()
    {
        Pausing = false;
        var line = NextLine;
        if (line > Program.Count)
        {
            Pc = 0;
            Running = false;
            return;
        }
        Pc = line + 1;
        try
        {
            var op = Program[line - 1];
            if (op.Kind == OpKind.Gto)
            {
                var target = op.Arg;
                FinancialPending = false;
                EndEntry();
                // A running program sent to the line after the last one has reached the
                // end of memory. Any other line that is not there is an error.
                if (!(target <= Program.Count || (Running && target == Program.Count + 1))) throw new CalcError(4);
                Pc = target;
                // GTO 00 is how a program ends.
                if (target == 0) Running = false;
            }
            else if (op.IsFn(Fn.RunStop))
            {
                FinancialPending = false;
                EndEntry();
                Running = false;
            }
            else if (Perform(op, inProgram: true) && Running)
            {
                // A running program stops on a line whose answer is past the largest number,
                // with that number on the display.
                Pc = line;
                Running = false;
            }
        }
        catch (CalcError failure)
        {
            Error = failure.Code;
        }
        catch (EngineException)
        {
        }
        if (Error != null)
        {
            // A running program stops on the line that failed. A line stepped by hand is passed.
            if (Running) Pc = line;
            Running = false;
            Entering = false;
        }
        // Past the last line is the top of memory, where a program stops.
        if (Pc > Program.Count)
        {
            // A program that runs off the end stops with its number finished. A line
            // stepped by hand leaves a number open.
            if (Running) EndEntry();
            Pc = 0;
            Running = false;
        }
    }

    /// <summary>
    /// Passes over the next line, as a conditional test that fails does. Skipping from
    /// the last line passes over line 00, where a program would stop, and goes on at 01.
    /// </summary>
    private void SkipLine()
    {
        Pc = Pc == Program.Count + 1 ? 1 : Pc + 1;
    }

    /// <summary>
    /// A test that fails when keyed in Run mode passes over a line too: the program moves
    /// on by one, from the last line to line 00 and from line 00 to line 01.
    /// </summary>
    private void SkipLineFromKeyboard()
    {
        Pc = Pc >= Program.Count ? 0 : Pc + 1;
    }

    // ---- Program lines ----

    /// <summary>A line as Program mode shows it: its number, a dash and its keycodes.</summary>
    public LcdCell[] LineCells(int line)
    {
        var cells = Lcd.BlankCells();
        var label = DecimalFloat.Padded((ulong)line, 2) + "-";
        for (var index = 0; index < label.Length; index++) cells[index + 1].Char = label[index];
        if (line <= 0 || line > Program.Count) return cells;
        var codes = Program[line - 1].Codes;
        if (codes.Length == 0) return cells;
        var first = codes[0];
        var text = string.Join(" ", codes);
        int? commaAt = null;
        if (text.Length > 7)
        {
            // Three two-digit codes have no room for both blanks: a comma joins the first two.
            text = first + string.Join(" ", codes.Skip(1));
            commaAt = Lcd.CellCount - text.Length + first.Length - 1;
        }
        for (var offset = 0; offset < text.Length; offset++)
        {
            cells[Lcd.CellCount - text.Length + offset].Char = text[offset];
        }
        if (commaAt is { } position) cells[position].Comma = true;
        return cells;
    }
}
