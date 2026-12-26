using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using PdfSharp.Pdf;

namespace PdfGlyphFix.Core
{
    public sealed class Mapping
    {
        public string Font { get; set; }
        public int GlyphId { get; set; }
        public string Fingerprint { get; set; }
        public string[] Candidates { get; set; }
        public string Selected { get; set; }

        internal bool Matches(Mapping other) => Font == other.Font && GlyphId == other.GlyphId &&
            Fingerprint == other.Fingerprint && Candidates.SequenceEqual(other.Candidates);

        internal static string Code(int c) => $"U+{c:X4}";
        internal static int Parse(string value)
        {
            if (value == null || value.Length != 6 || !value.StartsWith("U+") ||
                !ushort.TryParse(value.Substring(2), System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture, out ushort c) ||
                char.IsControl((char)c) || char.IsSurrogate((char)c) || c >= 0xfffe)
                throw new InvalidDataException("Укажите один символ или код вида U+003B.");
            return c;
        }
    }

    internal sealed class MappingStore
    {
        internal static readonly string PathName = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
            "PdfGlyphFix.mappings.json");
        internal readonly List<Mapping> Items;
        private string original;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();

        internal MappingStore()
        {
            original = File.Exists(PathName) ? File.ReadAllText(PathName) : null;
            Items = original == null ? new List<Mapping>() : json.Deserialize<List<Mapping>>(original);
            if (Items == null || Items.Any(m => m == null || m.Candidates == null ||
                string.IsNullOrEmpty(m.Fingerprint) || string.IsNullOrEmpty(m.Font)))
                throw new InvalidDataException("Повреждён файл " + PathName);
            foreach (var m in Items)
            {
                Mapping.Parse(m.Selected);
                foreach (var c in m.Candidates) Mapping.Parse(c);
            }
        }

        internal void Save()
        {
            string text = json.Serialize(Items);
            string temp = PathName + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, text, Encoding.UTF8);
                if (original == null) File.Move(temp, PathName);
                else
                {
                    if (File.ReadAllText(PathName) != original)
                        throw new IOException("Соответствия изменены другим процессом. Откройте их заново.");
                    File.Replace(temp, PathName, null);
                }
                original = text;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    internal sealed class ChoiceRequired : Exception
    {
        internal ChoiceRequired(string message) : base(message) { }
    }

    internal sealed class Resolver
    {
        internal Func<Mapping, PdfDictionary, int, bool> Prompt;
        internal Action<string> Report;

        private readonly List<Mapping> session = new List<Mapping>();

        internal int Resolve(PdfDictionary font, byte[] data, int cid, int gid, List<int> values)
        {
            if (values.Count == 1) return values[0];
            string name = System.Text.RegularExpressions.Regex.Replace(
                font.Elements.GetName("/BaseFont").TrimStart('/'), "^[A-Z]{6}\\+", "");
            string[] codes = values.Select(Mapping.Code).ToArray();
            string info = $"{name}, CID {cid}, Glyph ID {gid}: {string.Join(", ", codes)}";
            var normalized = values.Select(c => ((char)c).ToString().Normalize(NormalizationForm.FormC))
                .Distinct().ToArray();
            if (normalized.Length == 1 && normalized[0].Length == 1)
            {
                Report?.Invoke(info + " -> NFC " + Mapping.Code(normalized[0][0]));
                return normalized[0][0];
            }
            if (values.SequenceEqual(new[] { 32, 160 }) || values.SequenceEqual(new[] { 45, 173 }) ||
                values.SequenceEqual(new[] { 59, 894 }))
            {
                Report?.Invoke(info + " -> rule " + codes[0]);
                return values[0];
            }

            var key = new Mapping { Font = name, GlyphId = gid, Candidates = codes,
                Fingerprint = GlyphMapper.Fingerprint(data, gid) };
            var store = new MappingStore();
            var known = session.Concat(store.Items).FirstOrDefault(key.Matches);
            if (known != null)
            {
                Report?.Invoke(info + " -> saved " + known.Selected);
                return Mapping.Parse(known.Selected);
            }
            if (Report != null)
            {
                Report(info + " -> unresolved");
                return values[0]; // Analysis never writes a PDF.
            }
            if (Prompt == null) throw new ChoiceRequired(info + ". Use --interactive.");
            bool remember = Prompt(key, font, cid);
            if (key.Selected == null) throw new OperationCanceledException();
            session.Add(key);
            if (remember)
            {
                try
                {
                    store = new MappingStore();
                    store.Items.RemoveAll(key.Matches);
                    store.Items.Add(key);
                    store.Save();
                }
                catch (Exception ex)
                {

                    System.Windows.Forms.MessageBox.Show("Выбор применён только к этому документу. " +
                        ex.Message, "PdfGlyphFix");
                }
            }
            return Mapping.Parse(key.Selected);
        }
    }
}
