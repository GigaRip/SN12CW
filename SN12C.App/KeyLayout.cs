// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

using CalcKey = SN12C.Engine.Key;

namespace SN12C.App;

/// <summary>
/// Legends and grid position for one key on the 4 × 10 keyboard.
///
/// Legend strings use a little markup: <c>{x}</c> is an italic serif variable,
/// <c>|I|</c> an upright serif letter, <c>[n]</c> a subscript,
/// <c>‹x›</c> an italic serif variable as tall as the capitals beside it,
/// <c>«x»</c> a heavier, sturdier italic variable for a key face,
/// a thin space (U+2009) or hair space (U+200A) a small fixed gap,
/// and <c>&lt;x&gt;</c> a heavy italic superscript for a key face.
/// </summary>
internal sealed record KeySpec(CalcKey Key, string Label, string? F, string? G, int Row, int Col);

/// <summary>A gold bracket grouping several f-shifted legends: BOND, DEPRECIATION and CLEAR.</summary>
internal sealed record KeyGroup(string Title, int Row, int FirstCol, int LastCol);

internal static class KeyLayout
{
    private static KeySpec Spec(CalcKey key, string label, int row, int col, string? f = null, string? g = null) =>
        new(key, label, f, g, row, col);

    public static readonly KeySpec[] Keys =
    [
        Spec(CalcKey.N, "n", 0, 0, f: "AMORT", g: "12×"),
        Spec(CalcKey.I, "i", 0, 1, f: "INT", g: "12÷"),
        Spec(CalcKey.Pv, "PV", 0, 2, f: "NPV", g: "CFo"),
        Spec(CalcKey.Pmt, "PMT", 0, 3, f: "RND", g: "CFj"),
        Spec(CalcKey.Fv, "FV", 0, 4, f: "IRR", g: "Nj"),
        Spec(CalcKey.Chs, "CHS", 0, 5, g: "DATE"),
        Spec(CalcKey.D7, "7", 0, 6, g: "BEG"),
        Spec(CalcKey.D8, "8", 0, 7, g: "END"),
        Spec(CalcKey.D9, "9", 0, 8, g: "MEM"),
        Spec(CalcKey.Divide, "÷", 0, 9),

        Spec(CalcKey.Yx, "«y»<x>", 1, 0, f: "PRICE", g: "√{x}"),
        Spec(CalcKey.Inv, "1/«x»", 1, 1, f: "YTM", g: "{e}<x>"),
        Spec(CalcKey.PercentT, "%T", 1, 2, f: "SL", g: "LN"),
        Spec(CalcKey.DeltaPercent, "Δ%", 1, 3, f: "SOYD", g: "FRAC"),
        Spec(CalcKey.Percent, "%", 1, 4, f: "DB", g: "INTG"),
        Spec(CalcKey.Eex, "EEX", 1, 5, g: "ΔDYS"),
        Spec(CalcKey.D4, "4", 1, 6, g: "D.MY"),
        Spec(CalcKey.D5, "5", 1, 7, g: "M.DY"),
        Spec(CalcKey.D6, "6", 1, 8, g: "{x\u0304}\u2009w"),
        Spec(CalcKey.Multiply, "×", 1, 9),

        Spec(CalcKey.Rs, "R/S", 2, 0, f: "P/R", g: "PSE"),
        Spec(CalcKey.Sst, "SST", 2, 1, f: "Σ", g: "BST"),
        Spec(CalcKey.RollDown, "R↓", 2, 2, f: "PRGM", g: "GTO"),
        Spec(CalcKey.Swap, "«x»≷«y»", 2, 3, f: "FIN", g: "‹x›≤‹y›"),
        Spec(CalcKey.Clx, "CL\u200A‹x›", 2, 4, f: "REG", g: "‹x›=0"),
        Spec(CalcKey.Enter, "ENTER", 2, 5, f: "PREFIX", g: "LST\u200A‹x›"),
        Spec(CalcKey.D1, "1", 2, 6, g: "{x\u0302}\u2009,\u2009{r}"),
        Spec(CalcKey.D2, "2", 2, 7, g: "{ŷ}\u2009,\u2009{r}"),
        Spec(CalcKey.D3, "3", 2, 8, g: "~n!~"),
        Spec(CalcKey.Subtract, "−", 2, 9),

        Spec(CalcKey.On, "ON", 3, 0),
        Spec(CalcKey.ShiftF, "f", 3, 1),
        Spec(CalcKey.ShiftG, "g", 3, 2),
        Spec(CalcKey.Sto, "STO", 3, 3),
        Spec(CalcKey.Rcl, "RCL", 3, 4),
        Spec(CalcKey.D0, "0", 3, 6, g: "{x\u0304}"),
        Spec(CalcKey.Dot, "•", 3, 7, g: "s"),
        Spec(CalcKey.SigmaPlus, "Σ+", 3, 8, g: "Σ−"),
        Spec(CalcKey.Add, "+", 3, 9),
    ];

    public static readonly KeyGroup[] Groups =
    [
        new("BOND", 1, 0, 1),
        new("DEPRECIATION", 1, 2, 4),
        new("CLEAR", 2, 1, 5),
    ];
}
