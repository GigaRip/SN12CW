// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN12C.Engine;

/// <summary>HP-12C calculator engine.</summary>
public sealed partial class Calculator
{
    /// <summary>What the display shows only while a key is down.</summary>
    /// <param name="Text">A message, or null when a program line is shown.</param>
    /// <param name="Line">A program line shown in Run mode while SST, BST or R/S is held.</param>
    public readonly record struct TransientDisplay(string? Text, int Line)
    {
        public static TransientDisplay OfText(string text) => new(text, 0);
        public static TransientDisplay OfLine(int line) => new(null, line);
        public bool IsLine => Text == null;
    }

    /// <summary>What a key held in Run mode will do when it is released.</summary>
    public enum HeldKey
    {
        /// <summary>SST: execute the line on display.</summary>
        Step,
        /// <summary>R/S: start the program.</summary>
        Run,
    }

    /// <summary>A date as DATE leaves it on the display, with the day of the week, until the next key.</summary>
    public readonly record struct DateShown(int First, int Second, int Year, int Weekday);

    /// <summary>An Error display raised by the calculator's own checks.</summary>
    public sealed class CalcError(int code) : EngineException($"Error {code}")
    {
        public int Code { get; } = code;
    }

    /// <summary>The lines of program memory a 12C starts with, and the most it can have.</summary>
    public const int InitialLines = 8;
    public const int MaximumLines = 99;
    /// <summary>Each seven more lines take one storage register, from R.9 down.</summary>
    public const int LinesPerRegister = 7;

    public DecimalFloat X = DecimalFloat.Zero;
    public DecimalFloat Y = DecimalFloat.Zero;
    public DecimalFloat Z = DecimalFloat.Zero;
    public DecimalFloat T = DecimalFloat.Zero;
    public DecimalFloat LastX = DecimalFloat.Zero;

    /// <summary>R0 to R9, and R.0 to R.9 as 10 to 19. Only the first <see cref="RegisterCount"/> exist.</summary>
    public DecimalFloat[] Registers = new DecimalFloat[20];
    /// <summary>The financial registers: n, i, PV, PMT and FV.</summary>
    public DecimalFloat[] Financial = new DecimalFloat[5];
    /// <summary>N0 to N20: how many times in a row each cash flow occurs.</summary>
    public DecimalFloat[] FlowCounts = Enumerable.Repeat(DecimalFloat.One, 21).ToArray();

    /// <summary>Payments fall at the beginning of each period.</summary>
    public bool Begin;
    /// <summary>Dates are keyed and shown day first.</summary>
    public bool DayMonthYear;
    /// <summary>The C annunciator: interest for an odd period is compounded.</summary>
    public bool Compound;
    public int Places = 2;
    public bool Scientific;

    /// <summary>
    /// Program memory. Line n holds <c>Program[n - 1]</c>; line 00 is the top of memory.
    /// Every line not yet keyed in holds GTO 00.
    /// </summary>
    public List<Op> Program = FreshProgram();
    /// <summary>The current line: shown in Program mode, and the next to execute in Run mode.</summary>
    public int Pc;
    public bool ProgramMode;
    public bool Running;
    /// <summary>Set by PSE so the app can hold the display for a moment before continuing.</summary>
    public bool Pausing;

    /// <summary>Keys pressed so far towards the instruction being keyed in.</summary>
    public List<Key> EntryKeys = [];
    public bool Entering;
    public NumberEntry Entry = new();
    public bool LiftEnabled = true;
    /// <summary>Set by a financial key that stored or calculated: the next financial key calculates.</summary>
    public bool FinancialPending;

    public int? Error;
    /// <summary>Continuous Memory has just been reset.</summary>
    public bool PowerError;
    /// <summary>What the display shows only while a key is down.</summary>
    public TransientDisplay? Transient;
    public DateShown? ShownDate;
    public HeldKey? HeldAction;
    public bool IsOn = true;
    /// <summary>Set by ON <c>.</c>: the decimal point shows as a comma and the digit separators as points.</summary>
    public bool MarksSwapped;
    /// <summary>
    /// Set while the ON press that switched the calculator on is still down: true until
    /// another key has been pressed with it, false after.
    /// </summary>
    public bool? WakingWithOn;
    /// <summary>Set by ON <c>×</c>, the self-test: every segment and annunciator shows until a key is pressed.</summary>
    public bool? SelfTest;

    private static List<Op> FreshProgram() => Enumerable.Repeat(Op.Gto(0), InitialLines).ToList();

    /// <summary>How many of R0 to R.9 exist: program lines past the first eight take them.</summary>
    public int RegisterCount => 20 - (Program.Count - InitialLines) / LinesPerRegister;

    /// <summary>A separate calculator in the same state.</summary>
    public Calculator Clone()
    {
        var copy = new Calculator();
        copy.CopyFrom(this);
        return copy;
    }

    /// <summary>Takes on every part of another calculator's state.</summary>
    public void CopyFrom(Calculator other)
    {
        X = other.X;
        Y = other.Y;
        Z = other.Z;
        T = other.T;
        LastX = other.LastX;
        Registers = (DecimalFloat[])other.Registers.Clone();
        Financial = (DecimalFloat[])other.Financial.Clone();
        FlowCounts = (DecimalFloat[])other.FlowCounts.Clone();
        Begin = other.Begin;
        DayMonthYear = other.DayMonthYear;
        Compound = other.Compound;
        Places = other.Places;
        Scientific = other.Scientific;
        Program = [.. other.Program];
        Pc = other.Pc;
        ProgramMode = other.ProgramMode;
        Running = other.Running;
        Pausing = other.Pausing;
        EntryKeys = [.. other.EntryKeys];
        Entering = other.Entering;
        Entry = other.Entry.Clone();
        LiftEnabled = other.LiftEnabled;
        FinancialPending = other.FinancialPending;
        Error = other.Error;
        PowerError = other.PowerError;
        Transient = other.Transient;
        ShownDate = other.ShownDate;
        HeldAction = other.HeldAction;
        IsOn = other.IsOn;
        MarksSwapped = other.MarksSwapped;
        WakingWithOn = other.WakingWithOn;
        SelfTest = other.SelfTest;
    }

    // ---- Key handling ----

    /// <summary>
    /// A key pressed and released at once. Displays that exist only while a key is held
    /// are gone afterwards; use <see cref="KeyDown"/> and <see cref="KeyUp"/> to see them.
    /// </summary>
    public bool Press(Key key)
    {
        var handled = KeyDown(key);
        KeyUp();
        return handled;
    }

    /// <summary>The key is released: held displays go away, and SST and R/S now act.</summary>
    public void KeyUp()
    {
        WakingWithOn = null;
        Transient = null;
        switch (HeldAction)
        {
            case HeldKey.Step:
                Step();
                // SST takes one line and stops, and a PSE that was stepped is over with it.
                Running = false;
                Pausing = false;
                break;
            case HeldKey.Run:
                Running = true;
                break;
        }
        HeldAction = null;
    }

    /// <summary>The key goes down. Returns false if the key did nothing.</summary>
    public bool KeyDown(Key key)
    {
        Transient = null;
        HeldAction = null;
        Pausing = false;
        if (key == Key.On)
        {
            ShownDate = null;
            IsOn = !IsOn;
            EntryKeys = [];
            Error = null;
            PowerError = false;
            Entering = false;
            ProgramMode = false;
            Running = false;
            WakingWithOn = IsOn;
            SelfTest = null;
            return true;
        }
        if (!IsOn) return true;
        if (WakingWithOn != null)
        {
            if (WakingWithOn == true)
            {
                // ON `.` swaps the point and the comma, ON `×` shows the self-test's
                // display, and ON `−` resets Continuous Memory.
                if (key == Key.Dot) MarksSwapped = !MarksSwapped;
                if (key == Key.Multiply) SelfTest = true;
                if (key == Key.Subtract)
                {
                    CopyFrom(new Calculator());
                    PowerError = true;
                }
            }
            WakingWithOn = false;
            return true;
        }
        if (SelfTest == true)
        {
            // The key that ends the self-test's display does nothing else.
            SelfTest = null;
            return true;
        }
        if (PowerError)
        {
            PowerError = false;
            return true;
        }
        if (Error != null)
        {
            Error = null;
            EntryKeys = [];
            return true;
        }
        if (Running)
        {
            // Any key halts a running program.
            Running = false;
            return true;
        }
        return Handle(key);
    }

    /// <summary>Adds a key to the sequence being keyed in, and acts once it makes a whole instruction.</summary>
    private bool Handle(Key key)
    {
        if (key is Key.ShiftF or Key.ShiftG)
        {
            // RCL g waits for CFj or Nj. Anywhere else a shift key starts afresh.
            if (key == Key.ShiftG && EntryKeys is [Key.Rcl]) EntryKeys.Add(Key.ShiftG);
            else EntryKeys = [key];
            return true;
        }
        // A date stays on the display through a shift key, until a key acts.
        ShownDate = null;
        EntryKeys.Add(key);
        var (kind, op) = Op.Classify(EntryKeys);
        switch (kind)
        {
            case ParseKind.Incomplete:
                return true;
            case ParseKind.Invalid:
                // A key that doesn't belong to the sequence ends it and acts on its own.
                var hadPrefix = EntryKeys.Count > 1;
                EntryKeys = [];
                return hadPrefix && Handle(key);
            default:
                EntryKeys = [];
                if (ProgramMode) return ProgramEntry(op);
                Keyboard(op);
                return true;
        }
    }

    /// <summary>Executes an instruction keyed in Run mode.</summary>
    public void Keyboard(Op op)
    {
        try
        {
            switch (op.Kind)
            {
                case OpKind.GotoLine:
                case OpKind.Gto:
                    FinancialPending = false;
                    EndEntry();
                    if (op.Arg > Program.Count) throw new CalcError(4);
                    Pc = op.Arg;
                    break;
                case OpKind.Sst:
                    // A financial key left ready to calculate stays ready for the stepped line.
                    Transient = TransientDisplay.OfLine(NextLine);
                    HeldAction = HeldKey.Step;
                    break;
                case OpKind.Bst:
                    FinancialPending = false;
                    EndEntry();
                    Pc = Pc == 0 ? Program.Count : Pc - 1;
                    Transient = TransientDisplay.OfLine(Pc);
                    break;
                case OpKind.ProgramMode:
                    FinancialPending = false;
                    EndEntry();
                    ProgramMode = true;
                    break;
                case OpKind.ClearProgram:
                    // In Run mode this only goes to line 00.
                    FinancialPending = false;
                    EndEntry();
                    Pc = 0;
                    break;
                case OpKind.ClearPrefix:
                    FinancialPending = false;
                    EndEntry();
                    Transient = TransientDisplay.OfText(DecimalFloat.Padded(X.Mantissa, 10));
                    break;
                case OpKind.Memory:
                    FinancialPending = false;
                    EndEntry();
                    Transient = TransientDisplay.OfText(MemoryText);
                    break;
                case OpKind.Compound:
                    FinancialPending = false;
                    EndEntry();
                    Compound = !Compound;
                    break;
                case OpKind.Fn when op.Fn == Fn.RunStop:
                    // As with SST, a financial key left ready to calculate stays ready for the
                    // line the program starts on.
                    EndEntry();
                    Transient = TransientDisplay.OfLine(NextLine);
                    HeldAction = HeldKey.Run;
                    break;
                default:
                    Perform(op);
                    break;
            }
        }
        catch (CalcError failure)
        {
            Error = failure.Code;
            Entering = false;
        }
        catch (EngineException)
        {
            // As in the original, a failure deep in the firmware's arithmetic that no
            // check turned into an Error ends the instruction without one.
        }
    }

    // ---- Stack ----

    /// <summary>The line that will execute next: from line 00, line 01.</summary>
    public int NextLine => Pc == 0 ? 1 : Pc;

    public void EndEntry() => Entering = false;

    public void Lift()
    {
        T = Z;
        Z = Y;
        Y = X;
    }

    /// <summary>A number keyed in or recalled: the stack lifts unless the last operation disabled it.</summary>
    public void Push(DecimalFloat value)
    {
        if (LiftEnabled) Lift();
        X = value;
        LiftEnabled = true;
    }

    /// <summary>The result of a one-number function replaces X.</summary>
    private void Unary(DecimalFloat result)
    {
        LastX = X;
        X = result;
    }

    /// <summary>The result of a two-number function replaces X and Y, and the stack drops.</summary>
    private void Binary(DecimalFloat result)
    {
        LastX = X;
        X = result;
        Y = Z;
        Z = T;
    }

    /// <summary>A result rounded to ten digits. Past either end of the range it is held there.</summary>
    private static DecimalFloat Rounded(DD value) => DecimalFloat.Rounded(value).Value;

    // ---- Digit entry ----

    private void BeginEntry()
    {
        if (Entering) return;
        Push(DecimalFloat.Zero);
        Entry = new NumberEntry();
        Entering = true;
    }

    private void UpdateEntry()
    {
        var result = Entry.Evaluated;
        // A zero has no sign, however it was arrived at.
        if (result.Value.IsZero) Entry.Negative = false;
        X = result.Value;
        LiftEnabled = true;
        // A number keyed past either end of the range ends digit entry there, as the
        // largest number or as zero.
        var underflowed = result.Value.IsZero && Entry.Exponent != null
            && Entry.Mantissa.Any(digit => digit is > '0' and <= '9');
        if (result.Overflow || underflowed) Entering = false;
    }

    private void EnterDigit(int digit)
    {
        if (Entering && Entry.Exponent == null && Entry.DigitCount >= 10) return;
        BeginEntry();
        if (Entry.Exponent is { } exponent)
        {
            var text = exponent + digit;
            Entry.Exponent = text[^2..];
        }
        else
        {
            Entry.Mantissa += digit.ToString();
        }
        UpdateEntry();
    }

    private void EnterPoint()
    {
        BeginEntry();
        if (Entry.Exponent != null || Entry.Mantissa.Contains('.')) return;
        Entry.Mantissa += Entry.Mantissa.Length == 0 ? "0." : ".";
        UpdateEntry();
    }

    /// <summary>
    /// EEX. With no number keyed in, the mantissa is taken to be 1. It is ignored when the
    /// mantissa has more than seven digits before the point.
    /// </summary>
    private void EnterExponent()
    {
        if (Entering)
        {
            if (Entry.Exponent != null) return;
            if (Entry.Value.IsZero)
            {
                // An exponent with no mantissa, or a mantissa of zero, is taken to be of 1.
                Entry.Mantissa = "1";
            }
            else if (Entry.IntegerDigitCount > 7)
            {
                return;
            }
        }
        else
        {
            BeginEntry();
            Entry.Mantissa = "1";
        }
        Entry.Exponent = "00";
        UpdateEntry();
    }

    private void ClearX()
    {
        X = DecimalFloat.Zero;
        Entering = false;
        LiftEnabled = false;
    }

    // ---- Display ----

    /// <summary>Numbers and program lines with the point and the comma exchanged, after ON <c>.</c>.</summary>
    private LcdCell[] Marked(LcdCell[] cells)
    {
        if (!MarksSwapped) return cells;
        return cells.Select(cell => new LcdCell(cell.Char, cell.Comma, cell.Dot)).ToArray();
    }

    /// <summary>The number with an exponent: seven digits of the mantissa, cut off and not rounded.</summary>
    private static LcdCell[] ScientificCells(DecimalFloat value)
    {
        var digits = DecimalFloat.Padded(value.Mantissa, 10);
        return DecimalFloat.Layout(
            value.Negative, digits[..1], digits.Substring(1, 6),
            (value.Exponent < 0, DecimalFloat.Padded((ulong)Math.Abs(value.Exponent), 2)));
    }

    /// <summary>
    /// The number as the display format shows it. A number that the format would round
    /// to zero is shown with as many more places as it takes not to, and one too small
    /// even for nine places with an exponent.
    /// </summary>
    public LcdCell[] CellsFor(DecimalFloat value)
    {
        if (Scientific || value.Exponent > 9) return ScientificCells(value);
        if (value.IsZero) return value.FixCells(Places);
        for (var shown = Places; shown <= 9; shown++)
        {
            if (!value.RoundedToDecimalPlaces(shown).IsZero) return value.FixCells(shown);
        }
        return ScientificCells(value);
    }

    /// <summary>The MEM display: the lines of program memory and the storage registers there are.</summary>
    public string MemoryText =>
        "P-" + DecimalFloat.Padded((ulong)Program.Count, 2) + "  r-" + DecimalFloat.Padded((ulong)RegisterCount, 2);

    /// <summary>A date with its day of the week, as DATE shows it: 1 is Monday.</summary>
    private static LcdCell[] CellsFor(DateShown date)
    {
        var cells = Lcd.BlankCells();
        cells[10].Char = (char)('0' + date.Weekday);
        var year = DecimalFloat.Padded((ulong)date.Year, 4);
        for (var offset = 0; offset < year.Length; offset++) cells[5 + offset].Char = year[offset];
        var second = DecimalFloat.Padded((ulong)date.Second, 2);
        for (var offset = 0; offset < second.Length; offset++) cells[3 + offset].Char = second[offset];
        cells[4].Comma = true;
        var first = date.First.ToString();
        for (var offset = 0; offset < first.Length; offset++) cells[3 - first.Length + offset].Char = first[offset];
        cells[2].Comma = true;
        return cells;
    }

    /// <summary>True while the display should blink: the 12C's "running" does.</summary>
    public bool Blinking => IsOn && Running && Transient == null;

    /// <summary>What the LCD shows now.</summary>
    public Lcd Display
    {
        get
        {
            var display = new Lcd();
            // Switched on, the display stays blank until ON is let go.
            if (!IsOn || WakingWithOn != null) return display;
            if (SelfTest == true) return Lcd.EverythingLit();
            int? shownLine = Transient is { IsLine: true } held ? held.Line : null;
            display.F = EntryKeys.Count > 0 && EntryKeys[^1] == Key.ShiftF;
            display.G = EntryKeys.Count > 0 && EntryKeys[^1] == Key.ShiftG;
            display.Begin = Begin;
            display.Dmy = DayMonthYear;
            display.Complex = Compound;
            // A line shown in Run mode, by SST or by R/S, does not light PRGM.
            display.Prgm = ProgramMode;

            string? text = null;
            if (PowerError) text = " Pr Error";
            else if (Error is { } code) text = $" Error {code}";
            else if (Transient is { Text: { } message }) text = message;
            // "R" is the raised r of "running", a different shape from the r in "Error".
            if (text == null && Running && shownLine == null) text = " Running";
            if (text != null)
            {
                for (var i = 0; i < text.Length && i < Lcd.CellCount - 1; i++) display.Cells[i + 1].Char = text[i];
            }
            else if (ProgramMode || shownLine != null)
            {
                display.Cells = Marked(LineCells(shownLine ?? Pc));
            }
            else if (ShownDate is { } date)
            {
                display.Cells = Marked(CellsFor(date));
            }
            else if (Entering)
            {
                display.Cells = Marked(Entry.Cells);
            }
            else
            {
                display.Cells = Marked(CellsFor(X));
            }
            return display;
        }
    }
}
