// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN12C.Engine;

/// <summary>The 39 physical keys, named by their primary legend.</summary>
public enum Key
{
    N, I, Pv, Pmt, Fv, Chs, D7, D8, D9, Divide,
    Yx, Inv, PercentT, DeltaPercent, Percent, Eex, D4, D5, D6, Multiply,
    Rs, Sst, RollDown, Swap, Clx, Enter, D1, D2, D3, Subtract,
    On, ShiftF, ShiftG, Sto, Rcl, D0, Dot, SigmaPlus, Add,
}

public static class KeyExtensions
{
    /// <summary>
    /// The key with a name as the Swift original and the recorded fixtures write it,
    /// such as <c>shiftF</c> or <c>d7</c>.
    /// </summary>
    public static Key? Parse(string name)
    {
        if (name.Length == 0 || !char.IsAsciiLetter(name[0])) return null;
        return Enum.TryParse<Key>(name, ignoreCase: true, out var key) && Enum.IsDefined(key) ? key : null;
    }

    /// <summary>Keycode shown in Program mode: the digit for digit keys, otherwise row then column.</summary>
    public static string Keycode(this Key key)
    {
        if (key.Digit() is { } digit) return digit.ToString();
        return key switch
        {
            Key.N => "11",
            Key.I => "12",
            Key.Pv => "13",
            Key.Pmt => "14",
            Key.Fv => "15",
            Key.Chs => "16",
            Key.Divide => "10",
            Key.Yx => "21",
            Key.Inv => "22",
            Key.PercentT => "23",
            Key.DeltaPercent => "24",
            Key.Percent => "25",
            Key.Eex => "26",
            Key.Multiply => "20",
            Key.Rs => "31",
            Key.Sst => "32",
            Key.RollDown => "33",
            Key.Swap => "34",
            Key.Clx => "35",
            Key.Enter => "36",
            Key.Subtract => "30",
            Key.On => "41",
            Key.ShiftF => "42",
            Key.ShiftG => "43",
            Key.Sto => "44",
            Key.Rcl => "45",
            Key.Dot => "48",
            Key.SigmaPlus => "49",
            _ => "40",
        };
    }

    /// <summary>Value of the key when used as a digit.</summary>
    public static int? Digit(this Key key) => key switch
    {
        Key.D0 => 0,
        Key.D1 => 1,
        Key.D2 => 2,
        Key.D3 => 3,
        Key.D4 => 4,
        Key.D5 => 5,
        Key.D6 => 6,
        Key.D7 => 7,
        Key.D8 => 8,
        Key.D9 => 9,
        _ => null,
    };

    /// <summary>0 to 4 for the five financial keys: n, i, PV, PMT and FV.</summary>
    public static int? Financial(this Key key) => key switch
    {
        Key.N => 0,
        Key.I => 1,
        Key.Pv => 2,
        Key.Pmt => 3,
        Key.Fv => 4,
        _ => null,
    };
}
