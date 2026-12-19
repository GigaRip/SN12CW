// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SN12C.Engine;

/// <summary>Continuous memory: the calculator's state as text, to keep between launches.</summary>
public static class CalculatorStore
{
    /// <summary>A number as its sign, ten digits and exponent, such as <c>-1234567890e-12</c>.</summary>
    private sealed class DecimalFloatConverter : JsonConverter<DecimalFloat>
    {
        public override DecimalFloat Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            var text = reader.GetString() ?? throw new JsonException();
            var negative = text.StartsWith('-');
            var parts = (negative ? text[1..] : text).Split('e');
            if (parts.Length != 2) throw new JsonException();
            var mantissa = ulong.Parse(parts[0], CultureInfo.InvariantCulture);
            var exponent = int.Parse(parts[1], CultureInfo.InvariantCulture);
            var inRange = mantissa == 0 || (mantissa is >= 1_000_000_000 and <= 9_999_999_999 && exponent is >= -99 and <= 99);
            if (!inRange) throw new JsonException();
            return mantissa == 0 ? DecimalFloat.Zero : new DecimalFloat(negative, mantissa, exponent);
        }

        public override void Write(Utf8JsonWriter writer, DecimalFloat value, JsonSerializerOptions options) =>
            writer.WriteStringValue(
                (value.Negative ? "-" : "") + value.Mantissa.ToString(CultureInfo.InvariantCulture) + "e"
                + value.Exponent.ToString(CultureInfo.InvariantCulture));
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        IncludeFields = true,
        IgnoreReadOnlyProperties = true,
        Converters = { new DecimalFloatConverter(), new JsonStringEnumConverter() },
    };

    public static string Save(Calculator calculator) => JsonSerializer.Serialize(calculator, Options);

    /// <summary>
    /// The calculator as it was saved, woken up as the real machine wakes: in Run mode,
    /// with nothing running and no key half pressed. Null if the text can't be read.
    /// </summary>
    public static Calculator? Load(string? saved)
    {
        if (string.IsNullOrWhiteSpace(saved)) return null;
        Calculator? calculator;
        try
        {
            calculator = JsonSerializer.Deserialize<Calculator>(saved, Options);
        }
        catch (Exception failure) when (failure is JsonException or FormatException or OverflowException
            or NotSupportedException or ArgumentException)
        {
            return null;
        }
        if (calculator == null || !IsSound(calculator)) return null;
        calculator.Transient = null;
        calculator.HeldAction = null;
        calculator.ProgramMode = false;
        calculator.Running = false;
        calculator.Pausing = false;
        calculator.WakingWithOn = null;
        calculator.SelfTest = null;
        calculator.EntryKeys = [];
        return calculator;
    }

    /// <summary>Whether saved state has the shape the engine relies on.</summary>
    private static bool IsSound(Calculator calculator)
    {
        if (calculator.Registers is not { Length: 20 } || calculator.Financial is not { Length: 5 }
            || calculator.FlowCounts is not { Length: 21 } || calculator.Program == null
            || calculator.Entry?.Mantissa == null || calculator.EntryKeys == null)
        {
            return false;
        }
        var lines = calculator.Program.Count;
        if (lines < Calculator.InitialLines || lines > Calculator.MaximumLines
            || (lines - Calculator.InitialLines) % Calculator.LinesPerRegister != 0)
        {
            return false;
        }
        if (calculator.Pc < 0 || calculator.Pc > lines || calculator.Places is < 0 or > 9) return false;
        if (calculator.Entry.Mantissa.Any(c => !char.IsAsciiDigit(c) && c != '.')) return false;
        if (calculator.Entry.Exponent is { } exponent && (exponent.Length != 2 || !exponent.All(char.IsAsciiDigit)))
        {
            return false;
        }
        return calculator.Program.All(op =>
            Enum.IsDefined(op.Kind) && Enum.IsDefined(op.Fn) && op.Arg is >= 0 and <= 99
            && (op.Arith == null || Enum.IsDefined(op.Arith.Value)));
    }
}
