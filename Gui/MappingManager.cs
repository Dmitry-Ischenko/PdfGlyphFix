using System;
using System.Drawing;
using System.Windows.Forms;
using PdfGlyphFix.Core;

namespace PdfGlyphFix.Gui
{
    internal static class MappingManager
    {
        internal static ExitCode Open()
        {
            try
            {
                var store = new MappingStore();
                using (var form = new Form { Text = "PdfGlyphFix  •  Управление сохранёнными соответствиями",
                    StartPosition = FormStartPosition.CenterScreen, MinimumSize = new Size(680, 360),
                    ClientSize = new Size(780, 410), Font = SystemFonts.MessageBoxFont })
                {
                    var list = new ListView { View = View.Details, FullRowSelect = true,
                        MultiSelect = false, Dock = DockStyle.Fill, HideSelection = false };
                    list.Columns.Add("Шрифт", 180);
                    list.Columns.Add("Glyph ID", 80);
                    list.Columns.Add("Варианты", 260);
                    list.Columns.Add("Выбрано", 230);
                    var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 50, Padding = new Padding(6) };
                    var edit = new Button { Text = "Изменить", Width = 120, Height = 30 };
                    var remove = new Button { Text = "Удалить", Width = 120, Height = 30 };
                    var close = new Button { Text = "Закрыть", Width = 120, Height = 30, DialogResult = DialogResult.Cancel };
                    buttons.Controls.AddRange(new Control[] { edit, remove, close });
                    form.Controls.Add(list);
                    form.Controls.Add(buttons);
                    form.Controls.Add(new Label { Text = MappingStore.PathName, Dock = DockStyle.Top,
                        Height = 42, Padding = new Padding(8) });
                    form.CancelButton = close;
                    Action refresh = () =>
                    {
                        list.Items.Clear();
                        edit.Enabled = remove.Enabled = false;
                        foreach (var m in store.Items)
                            list.Items.Add(new ListViewItem(new[] { m.Font, m.GlyphId.ToString(),
                                string.Join(", ", m.Candidates), MappingDialog.Describe(m.Selected) }));
                        if (store.Items.Count == 0) list.Items.Add("Нет сохранённых правил");
                    };
                    list.SelectedIndexChanged += (s, e) =>
                        edit.Enabled = remove.Enabled = list.SelectedIndices.Count == 1 && store.Items.Count > 0;
                    Action<bool> change = deleting =>
                    {
                        if (!edit.Enabled) return;
                        int index = list.SelectedIndices[0];
                        var item = store.Items[index];
                        string old = item.Selected;
                        if (deleting)
                        {
                            if (MessageBox.Show(form, "Удалить выбранное соответствие?", form.Text,
                                MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                            store.Items.RemoveAt(index);
                        }
                        else using (var dialog = new MappingDialog(item))
                            if (dialog.ShowDialog(form) != DialogResult.OK) return;
                        try { store.Save(); }
                        catch (Exception ex)
                        {
                            if (deleting) store.Items.Insert(index, item);
                            item.Selected = old;
                            MessageBox.Show(form, ex.Message, form.Text);
                        }
                        refresh();
                    };
                    edit.Click += (s, e) => change(false);
                    list.DoubleClick += (s, e) => change(false);
                    remove.Click += (s, e) => change(true);
                    refresh();
                    form.ShowDialog();
                }
                return ExitCode.Success;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "PdfGlyphFix");
                return ExitCode.Error;
            }
        }
    }
}
