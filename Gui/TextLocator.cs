using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Numerics;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Content;
using PdfSharp.Pdf.Content.Objects;

namespace PdfGlyphFix.Gui
{
    internal sealed class Occurrence
    {
        internal int Page;
        internal RectangleF Box;
    }

    // Follow PDF text positioning in user space, then convert to fractions of the crop box.
    internal static class TextLocator
    {
        private struct State
        {
            internal Matrix3x2 Transform;
            internal PdfDictionary Font;
            internal float Size, Scale, Leading, Spacing, Rise;
        }

        private static float Number(CObject item) =>
            float.Parse(item.ToString(), CultureInfo.InvariantCulture);

        private static Matrix3x2 Matrix(CSequence args) =>
            new Matrix3x2(Number(args[0]), Number(args[1]), Number(args[2]),
                Number(args[3]), Number(args[4]), Number(args[5]));

        internal static List<Occurrence> Find(PdfDictionary target, int code)
        {
            var hits = new List<Occurrence>();
            var pages = target.Owner.Pages;
            var widths = new Dictionary<int, float>();
            var cid = target.Elements.GetArray("/DescendantFonts").Elements.GetDictionary(0);
            var w = cid.Elements.GetArray("/W").Elements;
            for (int i = 0; i < w.Count;)
            {
                int start = w.GetInteger(i++);
                if (w[i] is PdfArray list)
                {
                    for (int j = 0; j < list.Elements.Count; j++)
                        widths[start + j] = (float)list.Elements.GetReal(j);
                    i++;
                }
                else
                {
                    int end = w.GetInteger(i++);
                    float width = (float)w.GetReal(i++);
                    for (int j = start; j <= end; j++) widths[j] = width;
                }
            }

            for (int index = 0; index < pages.Count; index++)
            {
                var page = pages[index];
                var box = page.CropBox;
                if (box.Width <= 0 || box.Height <= 0) box = page.MediaBox;
                var state = new State { Transform = Matrix3x2.Identity, Scale = 1 };
                var stack = new Stack<State>();
                var text = Matrix3x2.Identity;
                var line = text;
                var fonts = page.Elements.GetDictionary("/Resources")?.Elements.GetDictionary("/Font");
                foreach (COperator op in ContentReader.ReadContent(page))
                {
                    var a = op.Operands;
                    switch (op.Name)
                    {
                        case "q": stack.Push(state); break;
                        case "Q": if (stack.Count > 0) state = stack.Pop(); break;
                        case "cm": state.Transform = Matrix(a) * state.Transform; break;
                        case "BT": text = line = Matrix3x2.Identity; break;
                        case "Tf":
                            state.Font = fonts?.Elements.GetDictionary(a[0].ToString());
                            state.Size = Number(a[1]); break;
                        case "Tm": text = line = Matrix(a); break;
                        case "Tz": state.Scale = Number(a[0]) / 100; break;
                        case "Tc": state.Spacing = Number(a[0]); break;
                        case "Ts": state.Rise = Number(a[0]); break;
                        case "TL": state.Leading = Number(a[0]); break;
                        case "TD":
                        case "Td":
                            if (op.Name == "TD") state.Leading = -Number(a[1]);
                            text = line = Matrix3x2.CreateTranslation(Number(a[0]), Number(a[1])) * line;
                            break;
                        case "T*":
                        case "'":
                        case "\"":
                            text = line = Matrix3x2.CreateTranslation(0, -state.Leading) * line;
                            break;
                    }
                    if (state.Font != target || (op.Name != "Tj" && op.Name != "TJ" &&
                        op.Name != "'" && op.Name != "\"")) continue;

                    var parts = a[0] as CArray;
                    for (int part = 0; part < (parts?.Count ?? 1); part++)
                    {
                        var item = parts == null ? a[a.Count - 1] : parts[part];
                        if (!(item is CString str))
                        {
                            text = Matrix3x2.CreateTranslation(-Number(item) * state.Size * state.Scale / 1000, 0) * text;
                            continue;
                        }
                        string bytes = str.Value;
                        for (int k = 0; k + 1 < bytes.Length; k += 2)
                        {
                            int current = (bytes[k] << 8) | bytes[k + 1];
                            float advance = ((widths.TryGetValue(current, out float value) ? value : 1000) *
                                state.Size / 1000 + state.Spacing) * state.Scale;
                            if (current == code)
                            {
                                var matrix = text * state.Transform;
                                var p = Vector2.Transform(new Vector2(0, state.Rise - state.Size * .22f), matrix);
                                var q = Vector2.Transform(new Vector2(advance, state.Rise + state.Size * .85f), matrix);
                                float x = (float)((Math.Min(p.X, q.X) - box.X1) / box.Width);
                                float y = (float)((box.Y2 - Math.Max(p.Y, q.Y)) / box.Height);
                                float dx = (float)(Math.Abs(q.X - p.X) / box.Width);
                                float dy = (float)(Math.Abs(q.Y - p.Y) / box.Height);
                                for (int r = 0; r < (page.Rotate % 360 + 360) % 360; r += 90)
                                {
                                    float old = x, span = dx;
                                    x = 1 - y - dy; y = old; dx = dy; dy = span;
                                }
                                hits.Add(new Occurrence { Page = index, Box = new RectangleF(x, y, dx, dy) });
                            }
                            text = Matrix3x2.CreateTranslation(advance, 0) * text;
                        }
                    }
                }
            }
            return hits;
        }
    }
}
