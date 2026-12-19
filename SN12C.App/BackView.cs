// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace SN12C.App;

/// <summary>
/// The underside of the calculator: the quick-reference label on the real machine's back,
/// on the moulded case. It has worked examples for dates, simple interest, amortization,
/// bonds and depreciation, each with the keys to press, and where the statistics are kept.
/// </summary>
internal sealed class BackView : FrameworkElement
{
    /// <summary>The label is printed in gold.</summary>
    private static readonly Brush Ink = Paint.Solid(Paint.Rgb(0.89, 0.87, 0.76));
    private const double LineWidth = 1.4;

    private double pixelsPerDip = 1;

    public BackView()
    {
        Width = Metrics.CaseWidth;
        Height = Metrics.CaseHeight;
    }

    protected override HitTestResult HitTestCore(PointHitTestParameters parameters) =>
        new PointHitTestResult(this, parameters.HitPoint);

    protected override void OnRender(DrawingContext context)
    {
        pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        DrawCase(context);
        DrawBatteryDiagram(context);
        DrawSumsTable(context);
        DrawExamples(context);
        DrawCredit(context);
    }

    // ---- Helpers ----

    /// <summary>The baseline of text whose line box is centred on <paramref name="y"/>.</summary>
    private static double Baseline(Face face, double size, double y) =>
        y - (face.Ascent + face.Descent) * size / 2 + face.Ascent * size;

    private static void Stroke(DrawingContext context, Geometry path, double width = LineWidth) =>
        context.DrawGeometry(null, Paint.Stroke(Ink, width), path);

    private static void Line(DrawingContext context, Brush brush, double width, Point from, Point to) =>
        context.DrawLine(Paint.Stroke(brush, width), from, to);

    // ---- Case ----

    /// <summary>
    /// The label's outline: one sticker, notched at the corners to clear the feet
    /// and stepped at the top left to clear the battery door.
    /// </summary>
    private static readonly Geometry Sticker = MakeSticker();

    private static Geometry MakeSticker()
    {
        // Outer edges line up with the feet's outer edges; each notch clears its foot by 4 points.
        Point[] corners =
        [
            new(10, 110), new(210, 110), new(210, 54), new(714, 54),
            new(714, 110), new(792, 110), new(792, 448), new(714, 448),
            new(714, 522), new(88, 522), new(88, 448), new(10, 448),
        ];
        // Round every corner a little, as a die-cut label has.
        const double radius = 5;
        var geometry = new StreamGeometry();
        using (var sink = geometry.Open())
        {
            var count = corners.Length;
            for (var index = 0; index < count; index++)
            {
                var before = corners[(index + count - 1) % count];
                var corner = corners[index];
                var after = corners[(index + 1) % count];
                var into = corner - before;
                var out_ = after - corner;
                into.Normalize();
                out_.Normalize();
                var start = corner - into * radius;
                var end = corner + out_ * radius;
                if (index == 0) sink.BeginFigure(start, true, true);
                else sink.LineTo(start, true, true);
                var clockwise = into.X * out_.Y - into.Y * out_.X > 0;
                sink.ArcTo(
                    end, new Size(radius, radius), 0, false,
                    clockwise ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, true);
            }
        }
        geometry.Freeze();
        return geometry;
    }

    private static void DrawCase(DrawingContext context)
    {
        var size = new Size(Metrics.CaseWidth, Metrics.CaseHeight);
        var body = new Rect(size);
        context.DrawRoundedRectangle(
            Paint.Vertical(Paint.White(0.135), Paint.White(0.115), Paint.White(0.085)), null, body,
            Metrics.CaseRadius, Metrics.CaseRadius);
        Paint.Border(context, Paint.Solid(Paint.White(0.27)), 1, body, Metrics.CaseRadius);

        // The lip along the front edge.
        Line(context, Paint.Solid(Paint.White(0.05)), 1.5, new Point(10, 544), new Point(size.Width - 10, 544));

        // Battery door: it runs up to the top edge, with three grip ridges near the top.
        var door = Paint.Lines(
            false, new Point(89, 0), new Point(89, 16), new Point(94, 16), new Point(94, 106),
            new Point(206, 106), new Point(206, 0));
        context.DrawGeometry(Paint.Solid(Paint.White(0.145)), Paint.Stroke(Paint.Solid(Paint.White(0.04)), 1.5), door);
        for (var index = 0; index < 3; index++)
        {
            var y = 41 + index * 7.0;
            Line(context, Paint.Solid(Paint.White(0.06)), 2.5, new Point(99, y), new Point(201, y));
            Line(context, Paint.Solid(Paint.White(0.22)), 0.7, new Point(99, y + 2), new Point(201, y + 2));
        }

        // Along the top the case slopes away to a thinner edge. The slope catches the
        // light, and ends in a crease that runs the full width, door included, just
        // above the grips.
        const double crease = 33;
        context.PushClip(Paint.Rounded(body, Metrics.CaseRadius));
        context.DrawRectangle(
            Paint.Vertical(Paint.White(1, 0.075), Paint.White(1, 0.03)), null, new Rect(0, 0, size.Width, crease));
        context.Pop();
        Line(context, Paint.Solid(Paint.White(0.05)), 1.5, new Point(1, crease), new Point(size.Width - 1, crease));
        Line(
            context, Paint.Solid(Paint.White(0.2)), 0.7, new Point(1, crease + 1.5),
            new Point(size.Width - 1, crease + 1.5));

        // Rubber feet, one in each corner.
        var rubber = Paint.Vertical(Paint.Rgb(0.20, 0.21, 0.24), Paint.Rgb(0.15, 0.16, 0.18));
        foreach (var foot in new[]
        {
            new Rect(10, 58, 74, 48), new Rect(718, 58, 74, 48), new Rect(10, 452, 74, 48),
            new Rect(718, 452, 74, 48),
        })
        {
            context.DrawRoundedRectangle(rubber, Paint.Stroke(Paint.Solid(Paint.White(0.05)), 1), foot, 4, 4);
        }

        // The printed label: a matte black sticker, darker than the case it is stuck to.
        context.DrawGeometry(Paint.Solid(Paint.White(0.045)), Paint.Stroke(Paint.Solid(Paint.White(0.17)), 0.8), Sticker);
    }

    // ---- Drawing pieces ----

    /// <summary>
    /// One piece of a line of mixed lettering: its font and size, and how far it is
    /// dropped below the line, for subscripts, or raised above it.
    /// </summary>
    private readonly record struct Piece(string Text, Face Face, double Size, double Drop = 0)
    {
        public static Piece Plain(string text, double size = 10) => new(text, Face.LabelBold, size);
        public static Piece Variable(string text, double size = 10) => new(text, Face.LabelBoldOblique, size);
        public static Piece Serif(string text, double size = 12.5) => new(text, Face.LabelSerif, size);
        public static Piece Low(string text, double size = 7) => new(text, Face.LabelBold, size, 3);
        public static Piece High(string text, double size = 7) => new(text, Face.LabelBold, size, -3.5);

        public Span Span => new(Text, Face, Size);
    }

    private static double WidthOf(IEnumerable<Piece> pieces) => pieces.Sum(piece => piece.Span.Width);

    /// <summary>
    /// Draws the pieces one after another along a line. <paramref name="anchor"/> 0 starts
    /// them at the point, 0.5 centres them on it and 1 ends them there. Returns where they ended.
    /// </summary>
    private double Run(DrawingContext context, Piece[] pieces, Point point, double anchor = 0)
    {
        var x = point.X - WidthOf(pieces) * anchor;
        foreach (var piece in pieces)
        {
            x = piece.Span.Draw(
                context, x, Baseline(piece.Face, piece.Size, point.Y + piece.Drop), Ink, pixelsPerDip);
        }
        return x;
    }

    /// <summary>A line with an arrowhead at its far end.</summary>
    private static void Arrow(DrawingContext context, Point start, Point end, double head = 5, double width = 1.2)
    {
        var angle = Math.Atan2(end.Y - start.Y, end.X - start.X);
        var based = new Point(end.X - Math.Cos(angle) * head, end.Y - Math.Sin(angle) * head);
        Stroke(context, Paint.Lines(false, start, based), width);
        context.DrawGeometry(
            Ink, null,
            Paint.Lines(
                true, end,
                new Point(based.X - Math.Sin(angle) * head * 0.5, based.Y + Math.Cos(angle) * head * 0.5),
                new Point(based.X + Math.Sin(angle) * head * 0.5, based.Y - Math.Cos(angle) * head * 0.5)));
    }

    /// <summary>
    /// A line of the label's lettering with keys and arrows in it. In the markup a key
    /// is written in square brackets, a subscript in braces, and → is drawn as an arrow.
    /// </summary>
    private double TextLine(DrawingContext context, string markup, Point point, double size = 9.2)
    {
        var x = point.X;
        var plain = new StringBuilder();
        void Flush()
        {
            if (plain.Length == 0) return;
            x = Run(context, [Piece.Plain(plain.ToString(), size)], new Point(x, point.Y));
            plain.Clear();
        }
        for (var index = 0; index < markup.Length; index++)
        {
            var character = markup[index];
            switch (character)
            {
                case '[':
                {
                    Flush();
                    var end = markup.IndexOf(']', index);
                    if (end < 0) end = markup.Length;
                    Piece[] legend = [Piece.Plain(markup[(index + 1)..end], size - 1.2)];
                    index = end;
                    var box = new Rect(x + 0.8, point.Y - size * 0.62, WidthOf(legend) + 4.6, size * 1.24);
                    Stroke(context, new RectangleGeometry(box), 0.9);
                    Run(context, legend, new Point(box.X + box.Width / 2, point.Y + 0.2), 0.5);
                    x = box.Right + 1.4;
                    break;
                }
                case '{':
                {
                    Flush();
                    var end = markup.IndexOf('}', index);
                    if (end < 0) end = markup.Length;
                    x = Run(context, [Piece.Low(markup[(index + 1)..end], size * 0.66)], new Point(x + 0.4, point.Y));
                    index = end;
                    break;
                }
                case '→':
                    Flush();
                    Arrow(context, new Point(x + 1, point.Y), new Point(x + 13, point.Y), 4.6, 1.2);
                    x += 14;
                    break;
                default:
                    plain.Append(character);
                    break;
            }
        }
        Flush();
        return x;
    }

    // ---- Battery ----

    private void DrawBatteryDiagram(DrawingContext context)
    {
        // The mark beside the cells, with its number.
        var mark = new Rect(36, 150, 25, 25);
        var middle = new Point(mark.X + mark.Width / 2, mark.Y + mark.Height / 2);
        Stroke(context, new EllipseGeometry(mark), 1.3);
        Stroke(context, new EllipseGeometry(new Rect(mark.X + 4, mark.Y + 4, mark.Width - 8, mark.Height - 8)), 1);
        Point OnHook(double degrees) => new(
            middle.X + 4.5 * Math.Cos(degrees * Math.PI / 180), middle.Y + 4.5 * Math.Sin(degrees * Math.PI / 180));
        var hook = new StreamGeometry();
        using (var sink = hook.Open())
        {
            sink.BeginFigure(OnHook(200), false, false);
            sink.ArcTo(OnHook(20), new Size(4.5, 4.5), 0, false, SweepDirection.Clockwise, true, true);
        }
        Stroke(context, hook, 1);
        Run(context, [Piece.Plain("871B", 7.5)], new Point(mark.Right + 1, mark.Bottom - 1));

        // Three cells side by side, each with a rounded end and its terminal cap.
        for (var index = 0; index < 3; index++)
        {
            var x = 104 + index * 39.0;
            const double top = 130, bottom = 198;
            var cell = new StreamGeometry();
            using (var sink = cell.Open())
            {
                sink.BeginFigure(new Point(x, top), false, true);
                sink.LineTo(new Point(x + 17, top), true, true);
                sink.QuadraticBezierTo(new Point(x + 26, top), new Point(x + 26, top + 10), true, true);
                sink.LineTo(new Point(x + 26, bottom - 10), true, true);
                sink.QuadraticBezierTo(new Point(x + 26, bottom), new Point(x + 17, bottom), true, true);
                sink.LineTo(new Point(x, bottom), true, true);
            }
            Stroke(context, cell, 1.4);
            var cap = new StreamGeometry();
            using (var sink = cap.Open())
            {
                sink.BeginFigure(new Point(x + 26, top + 10), false, false);
                sink.QuadraticBezierTo(new Point(x + 31, top + 10), new Point(x + 31, top + 16), true, true);
                sink.LineTo(new Point(x + 31, bottom - 16), true, true);
                sink.QuadraticBezierTo(new Point(x + 31, bottom - 10), new Point(x + 26, bottom - 10), true, true);
            }
            Stroke(context, cap, 1.1);
        }
        Run(context, [Piece.Plain("#1", 9.5)], new Point(195, 165), 0.5);
    }

    // ---- Statistics registers ----

    private void DrawSumsTable(DrawingContext context)
    {
        const double header = 24;
        var box = new Rect(122, 251, 72, 171);
        Stroke(context, new RectangleGeometry(box), 1.6);
        Stroke(context, Paint.Lines(false, new Point(box.Left, box.Top + header), new Point(box.Right, box.Top + header)));
        Run(context, [Piece.Serif("Σ", 14)], new Point(box.X + box.Width / 2, box.Top + header / 2), 0.5);
        const double size = 10;
        Piece[][] sums =
        [
            [Piece.Variable("n", size)], [Piece.Serif("Σ", size + 1), Piece.Variable("x", size)],
            [Piece.Serif("Σ", size + 1), Piece.Variable("x", size), Piece.High("2", 6.5)],
            [Piece.Serif("Σ", size + 1), Piece.Variable("y", size)],
            [Piece.Serif("Σ", size + 1), Piece.Variable("y", size), Piece.High("2", 6.5)],
            [Piece.Serif("Σ", size + 1), Piece.Variable("xy", size)],
        ];
        var row = (box.Height - header - 8) / sums.Length;
        for (var index = 0; index < sums.Length; index++)
        {
            var y = box.Top + header + 4 + row * (index + 0.5);
            Run(context, sums[index], new Point(box.Left + 30, y), 1);
            Arrow(context, new Point(box.Left + 33, y), new Point(box.Left + 48, y), 5, 1.3);
            Run(context, [Piece.Plain("R", size), Piece.Low((index + 1).ToString(), 7)], new Point(box.Left + 51, y));
        }
    }

    // ---- Worked examples ----

    /// <summary>One example: what is given, and the numbered steps that work it out.</summary>
    private sealed record Example(double Height, string[] Given, (string Number, string Keys)[] Steps);

    /// <summary>The label's sections, each with its examples and the height each is given.</summary>
    private static readonly (string Name, Example[] Examples)[] Sections =
    [
        ("DATE",
        [
            new(46, ["5/31/81 + 120 = ? *", "(31/5/81 + 120 = ?)†"],
                [("1)", "5.311981 [ENTER] 120"), ("", "(31.051981 [ENTER] 120)"), ("2)", "[g][DATE]")]),
            new(59, ["6/3/83 → 10/15/84 *", "(3/6/83 → 15/10/84)†", "= ? ΔDYS"],
            [
                ("1)", "6.031983 [ENTER] 10.151984"), ("", "(3.061983 [ENTER] 15.101984)"),
                ("2)", "[g][ΔDYS] → ΔDYS (365)"), ("(3)", "[x≷y] → ΔDYS (360)"),
            ]),
        ]),
        ("INT",
        [
            new(72, ["N = 60 DYS", "I = 7%", "PV = 450"],
            [
                ("1)", "60 [n] 7 [i] 450 [CHS][PV]"), ("2)", "[f][INT] → INT (360)"), ("(3A)", "[+] → PV + INT (360)"),
                ("(3B)", "[R↓][x≷y] → INT (365)"), ("(3C)", "[R↓][+] → PV + INT (365)"),
            ]),
        ]),
        ("AMORT",
        [
            new(57, ["N = 30", "I = 13¾ %", "PV = 50 000", "# PMT\u2019S = 12"],
            [
                ("1)", "30 [g][12×] 13.75 [g][12÷] 50000 [PV]"), ("2)", "[PMT] 0 [n]"),
                ("3)", "12 [f][AMORT] → PMT{INT}"), ("4)", "[x≷y] → PMT{PV}"),
            ]),
        ]),
        ("BOND",
        [
            new(58, ["YTM = 8¼ %", "COUPON = 6¾ %", "4/28/82 → 6/4/96 *", "(28/4/82 → 4/6/96)†"],
            [
                ("1)", "8.25 [i] 6.75 [PMT]"), ("2)", "4.281982 [ENTER] 6.041996"),
                ("", "(28.041982 [ENTER] 4.061996)"), ("3)", "[f][PRICE]"),
            ]),
            new(57, ["PRICE = 88½ %", "COUPON = 6¾ %", "4/28/82 → 6/4/96 *", "(28/4/82 → 4/6/96)†"],
            [
                ("1)", "88.5 [PV] 6.75 [PMT]"), ("2)", "4.281982 [ENTER] 6.041996"),
                ("", "(28.041982 [ENTER] 4.061996)"), ("3)", "[f][YTM]"),
            ]),
        ]),
        ("DEPR",
        [
            new(70, ["COST = 10 000", "SALV = 500", "LIFE = 5 YRS", "% DB = 125", "YR # = 1"],
            [
                ("1)", "10000 [PV] 500 [FV] 5 [n]"), ("(2A)", "1 [f][SL] → DEP{1} (SL)"),
                ("(2B)", "1 [f][SOYD] → DEP{1} (SOYD)"), ("(2C)", "125 [i] 1 [f][DB] → DEP{1} (DB)"),
                ("(3)", "[x≷y] → RDV{1}"),
            ]),
        ]),
    ];

    private void DrawExamples(DrawingContext context)
    {
        const double left = 290, right = 650, top = 76;
        const double names = left + 21, given = names + 8, numbers = left + 160, keys = left + 190;
        const double pitch = 11.9;
        var y = top;
        foreach (var section in Sections)
        {
            var sectionTop = y;
            for (var index = 0; index < section.Examples.Length; index++)
            {
                var example = section.Examples[index];
                if (index > 0) Stroke(context, Paint.Lines(false, new Point(names, y), new Point(right, y)));
                var count = Math.Max(example.Given.Length, example.Steps.Length);
                var first = y + (example.Height - pitch * count) / 2 + pitch / 2 + 0.3;
                for (var row = 0; row < example.Given.Length; row++)
                {
                    TextLine(context, example.Given[row], new Point(given, first + pitch * row));
                }
                for (var row = 0; row < example.Steps.Length; row++)
                {
                    var step = example.Steps[row];
                    var at = first + pitch * row;
                    // A step in brackets starts a little to the left, so the digits line up.
                    TextLine(context, step.Number, new Point(step.Number.StartsWith('(') ? numbers - 6 : numbers, at));
                    TextLine(context, step.Keys, new Point(keys, at));
                }
                y += example.Height;
            }
            if (sectionTop > top) Stroke(context, Paint.Lines(false, new Point(left, sectionTop), new Point(right, sectionTop)));
            // The section's name reads up the side.
            context.PushTransform(new TranslateTransform((left + names) / 2 + 0.3, (sectionTop + y) / 2));
            context.PushTransform(new RotateTransform(-90));
            Run(context, [Piece.Plain(section.Name, 9.2)], new Point(0, 0), 0.5);
            context.Pop();
            context.Pop();
        }
        Stroke(context, new RectangleGeometry(new Rect(left, top, right - left, y - top)), 1.6);
        Stroke(context, Paint.Lines(false, new Point(names, top), new Point(names, y)));

        // Which date format each mark stands for.
        TextLine(context, "*  [g][M.DY]", new Point(left + 16, y + 10.5), 8.4);
        TextLine(context, "†  [g][D.MY]", new Point(left + 88, y + 10.5), 8.4);
    }

    // ---- Credit ----

    /// <summary>Where the real label has its notice of compliance, up the right-hand side.</summary>
    private void DrawCredit(DrawingContext context)
    {
        string[] lines = ["\u201CBuilt with admiration and care", "by softwarenerd using AI.\u201D"];
        context.PushTransform(new TranslateTransform(684, 396));
        context.PushTransform(new RotateTransform(-90));
        for (var index = 0; index < lines.Length; index++)
        {
            var span = new Span(lines[index], Face.LabelBold, 9.5, Tracking: 0.7);
            span.Draw(context, index == 0 ? 0 : 5, index * 13.5 + span.Ascent, Ink, pixelsPerDip);
        }
        context.Pop();
        context.Pop();
    }
}
