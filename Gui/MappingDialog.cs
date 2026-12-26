using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using PdfGlyphFix.Core;
using PdfSharp.Pdf;

namespace PdfGlyphFix.Gui
{
    internal sealed class MappingDialog : Form
    {
        private readonly ListBox choices = new ListBox { IntegralHeight = false };
        private readonly TextBox custom = new TextBox { Enabled = false };
        private readonly CheckBox remember = new CheckBox { Text = "Запомнить выбор для следующих документов", Checked = true };
        private readonly PictureBox image = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White };
        private readonly Label location = new Label { TextAlign = ContentAlignment.MiddleCenter };
        private readonly Button previous = new Button { Text = "Назад" };
        private readonly Button next = new Button { Text = "Далее" };
        private readonly Mapping entry;
        private readonly List<Occurrence> hits = new List<Occurrence>();
        private readonly string input;
        private int index;

        internal static bool Ask(string input, Mapping entry, PdfDictionary font, int cid)
        {
            using (var dialog = new MappingDialog(entry, input, font, cid))
            {
                if (dialog.ShowDialog() != DialogResult.OK) throw new OperationCanceledException();
                return dialog.remember.Checked;
            }
        }

        private void Place(Control control, int x, int y, int width, int height)
        {
            control.SetBounds(x, y, width, height);
            Controls.Add(control);
        }

        internal MappingDialog(Mapping value, string path = null, PdfDictionary font = null, int cid = 0)
        {
            input = path;
            entry = value;
            Text = "PdfGlyphFix  •  Выбор символа";
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            int y = input == null ? 87 : 335;
            ClientSize = new Size(704, y + 192);
            Place(new Label { Text = "Один рисунок соответствует нескольким символам. Выберите нужный вариант.",
                Font = new Font(Font, FontStyle.Bold) }, 20, 17, 665, 25);
            Place(new Label { Text = $"Шрифт  {entry.Font}     •     Glyph ID  {entry.GlyphId}" }, 20, 48, 664, 25);

            if (input != null)
            {
                Place(image, 20, 78, 664, 166);
                Place(previous, 20, 252, 88, 30);
                Place(location, 112, 249, 480, 38);
                Place(next, 596, 252, 88, 30);
                previous.Click += (s, e) => Display(index - 1);
                next.Click += (s, e) => Display(index + 1);
                previous.Enabled = next.Enabled = false;
                Place(remember, 20, 293, 650, 30);
                Shown += (s, e) =>
                {
                    try { hits.AddRange(TextLocator.Find(font, cid)); }
                    catch (Exception ex) { location.Text = "Нет координат. " + ex.Message; return; }
                    if (hits.Count > 0) Display(0);
                    else location.Text = "Координаты не найдены. Проверьте символ по документу.";
                };
            }

            foreach (var code in entry.Candidates)
                choices.Items.Add(Describe(code));
            choices.Items.Add("Другой символ или код Unicode");
            choices.SelectedIndexChanged += (s, e) => custom.Enabled = choices.SelectedIndex == entry.Candidates.Length;
            if (entry.Selected != null)
            {
                int selected = Array.IndexOf(entry.Candidates, entry.Selected);
                choices.SelectedIndex = selected < 0 ? entry.Candidates.Length : selected;
                if (selected < 0) custom.Text = entry.Selected;
            }
            Place(new Label { Text = "Варианты из шрифта" }, 20, y, 400, 24);
            Place(new Label { Text = "Свой символ или U+XXXX" }, 480, y, 205, 24);
            choices.Font = new Font(Font.FontFamily, 12);
            custom.Font = choices.Font;
            Place(choices, 20, y + 25, 445, 92);
            Place(custom, 480, y + 25, 204, 34);
            var apply = new Button { Text = "Применить" };
            var cancel = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel };
            Place(cancel, 430, y + 136, 114, 38);
            Place(apply, 554, y + 136, 130, 38);
            if (input != null)
            {
                var manage = new Button { Text = "Управление соответствиями…" };
                Place(manage, 20, y + 136, 255, 38);
                manage.Click += (s, e) => MappingManager.Open();
            }
            AcceptButton = apply;
            CancelButton = cancel;
            apply.Click += (s, e) =>
            {
                if (choices.SelectedIndex < 0) { choices.Focus(); MessageBox.Show(this, "Выберите один из вариантов.", Text); return; }
                try
                {
                    string code = custom.Enabled ? custom.Text : entry.Candidates[choices.SelectedIndex];
                    if (code.Length == 1) code = Mapping.Code(code[0]);
                    entry.Selected = Mapping.Code(Mapping.Parse(code.ToUpperInvariant()));
                    DialogResult = DialogResult.OK;
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); }
            };
        }

        internal static string Describe(string code)
        {
            char c = (char)Mapping.Parse(code);
            string name;
            switch (c)
            {
                case 'ə': name = "Латинская шва"; break;
                case 'ә': name = "Кириллическая ә"; break;
                case 'Ə': name = "Латинская заглавная шва"; break;
                case 'Ә': name = "Кириллическая заглавная Ә"; break;
                default:
                    if (c >= 0x0400 && c <= 0x052f) name = "Кириллица";
                    else if (c >= 0x0370 && c <= 0x03ff) name = "Греческий алфавит";
                    else if (c < 0x0300 && char.IsLetter(c)) name = "Латиница";
                    else name = char.GetUnicodeCategory(c).ToString();
                    break;
            }
            return $"{c}     {code}     {name}";
        }

        private async void Display(int number)
        {
            previous.Enabled = next.Enabled = false;
            index = number;
            var hit = hits[index];
            image.Image?.Dispose();
            image.Image = null;
            location.Text = "Подготовка фрагмента…";
            try
            {
                var bitmap = await Preview.Render(input, hit);
                if (IsDisposed) { bitmap.Dispose(); return; }
                image.Image = bitmap;
                location.Text = $"Страница {hit.Page + 1}     •     Вхождение {index + 1} из {hits.Count}";
            }
            catch (Exception ex)
            {
                if (!IsDisposed) location.Text = "Просмотр недоступен. " + ex.Message;
            }
            if (IsDisposed) return;
            previous.Enabled = index > 0;
            next.Enabled = index + 1 < hits.Count;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) image.Image?.Dispose();
            base.Dispose(disposing);
        }
    }
}
