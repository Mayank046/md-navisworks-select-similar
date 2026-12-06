// MD Select Similar - docked panel UI
// Author: MD (Mayank Dholariya)
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using SelectSimilar.Core;
using Nw = Autodesk.Navisworks.Api;
using NavisApp = Autodesk.Navisworks.Api.Application;

namespace MDSelectSimilar
{
    internal static class Theme
    {
        internal static readonly Color Surface = Color.FromArgb(243, 244, 246);
        internal static readonly Color Card = Color.White;
        internal static readonly Color CardBorder = Color.FromArgb(222, 225, 230);
        internal static readonly Color Text = Color.FromArgb(32, 33, 36);
        internal static readonly Color Subtle = Color.FromArgb(96, 100, 108);
        internal static readonly Color Accent = Color.FromArgb(0, 100, 125);
        internal static Font Ui(float size, FontStyle style = FontStyle.Regular) { return new Font("Segoe UI", size, style); }
        internal static Font Semibold(float size)
        {
            try
            {
                using (var probe = new Font("Segoe UI Semibold", size))
                    if (string.Equals(probe.Name, "Segoe UI Semibold", StringComparison.OrdinalIgnoreCase))
                        return new Font("Segoe UI Semibold", size);
            }
            catch { }
            return new Font("Segoe UI", size, FontStyle.Bold);
        }
    }

    internal sealed class Card : Panel
    {
        private readonly string _title;
        private readonly Font _titleFont = Theme.Semibold(9.75F);
        internal Card(string title, Control content)
        {
            _title = title;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = Theme.Surface;
            Dock = DockStyle.Top;
            Margin = new Padding(0, 0, 0, 8);
            Padding = new Padding(12, 34, 12, 12);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            content.Dock = DockStyle.Top;
            content.BackColor = Theme.Card;
            Controls.Add(content);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Rounded(r, 6))
            using (var fill = new SolidBrush(Theme.Card))
            using (var pen = new Pen(Theme.CardBorder))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, _title, _titleFont, new Point(12, 10), Theme.Text, TextFormatFlags.NoPadding);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) _titleFont.Dispose();
            base.Dispose(disposing);
        }
        internal static GraphicsPath Rounded(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public sealed class SelectSimilarPaneControl : UserControl
    {
        private readonly TrackBar _tol = new TrackBar();
        private readonly Label _lblTol = new Label();
        private readonly CheckBox _chkWithin = new CheckBox();
        private readonly CheckBox _chkAdd = new CheckBox();
        private readonly CheckBox _chkSameClass = new CheckBox();
        private readonly TextBox _txtSetName = new TextBox();
        private readonly TextBox _txtFamily = new TextBox();
        private readonly RadioButton _rbSel = new RadioButton();
        private readonly RadioButton _rbAllTagged = new RadioButton();
        private readonly TextBox _txtStatus = new TextBox();
        private readonly Label _lblSig = new Label();
        private readonly ProgressBar _progress = new ProgressBar();

        public SelectSimilarPaneControl()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Surface;
            AutoScroll = true;
            Padding = new Padding(10);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                BackColor = Theme.Surface
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var header = new Panel { Height = 52, Dock = DockStyle.Top, BackColor = Theme.Accent };
            header.Controls.Add(new Label
            {
                Text = "MD Select Similar",
                ForeColor = Color.White,
                Font = Theme.Semibold(12F),
                AutoSize = true,
                Location = new Point(12, 8)
            });
            header.Controls.Add(new Label
            {
                Text = "Match geometry → tag supports → schedule Excel",
                ForeColor = Color.FromArgb(220, 240, 245),
                Font = Theme.Ui(8.25F),
                AutoSize = true,
                Location = new Point(12, 30)
            });
            root.Controls.Add(header);

            // --- Select Similar ---
            var selBody = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                Dock = DockStyle.Top
            };

            var tolRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false };
            tolRow.Controls.Add(new Label { Text = "Tolerance:", AutoSize = true, Padding = new Padding(0, 6, 4, 0) });
            _tol.Minimum = 5;   // 0.5%
            _tol.Maximum = 100; // 10%
            _tol.TickFrequency = 5;
            _tol.Value = 20;    // 2%
            _tol.Width = 160;
            _tol.Height = 36;
            _tol.ValueChanged += (s, e) => UpdateTolLabel();
            tolRow.Controls.Add(_tol);
            _lblTol.AutoSize = true;
            _lblTol.Padding = new Padding(4, 6, 0, 0);
            UpdateTolLabel();
            tolRow.Controls.Add(_lblTol);
            selBody.Controls.Add(tolRow);

            _chkWithin.Text = "Within current selection only";
            _chkWithin.AutoSize = true;
            _chkWithin.Checked = false;
            selBody.Controls.Add(_chkWithin);

            _chkAdd.Text = "Add to selection (else replace)";
            _chkAdd.AutoSize = true;
            _chkAdd.Checked = false;
            selBody.Controls.Add(_chkAdd);

            _chkSameClass.Text = "Prefer same ClassDisplayName (optional)";
            _chkSameClass.AutoSize = true;
            _chkSameClass.Checked = false;
            selBody.Controls.Add(_chkSameClass);

            selBody.Controls.Add(MakeButton("Select Similar", AccentBtn, OnSelectSimilar));

            var setRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false };
            setRow.Controls.Add(new Label { Text = "Set name:", AutoSize = true, Padding = new Padding(0, 4, 4, 0) });
            _txtSetName.Width = 180;
            _txtSetName.Text = "";
            _txtSetName.GotFocus += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(_txtSetName.Text))
                    _txtSetName.Text = Names.DefaultSetName(DateTime.Now);
            };
            setRow.Controls.Add(_txtSetName);
            selBody.Controls.Add(setRow);
            selBody.Controls.Add(MakeButton("Save Selection Set", SecondaryBtn, OnSaveSet));

            root.Controls.Add(new Card("Select Similar", selBody));

            // --- Support tag ---
            var tagBody = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                Dock = DockStyle.Top
            };
            var famRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false };
            famRow.Controls.Add(new Label { Text = "Family:", AutoSize = true, Padding = new Padding(0, 4, 4, 0) });
            _txtFamily.Width = 200;
            _txtFamily.Text = "Shoe";
            famRow.Controls.Add(_txtFamily);
            tagBody.Controls.Add(famRow);
            tagBody.Controls.Add(new Label
            {
                Text = "e.g. Shoe, Guide, Spring, Clamp",
                ForeColor = Theme.Subtle,
                Font = Theme.Ui(8F),
                AutoSize = true
            });

            var tagBtns = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = true };
            tagBtns.Controls.Add(MakeButton("Mark Primary", AccentBtn, OnMarkPrimary));
            tagBtns.Controls.Add(MakeButton("Mark Secondary", AccentBtn, OnMarkSecondary));
            tagBtns.Controls.Add(MakeButton("Clear tag", SecondaryBtn, OnClearTag));
            tagBody.Controls.Add(tagBtns);
            root.Controls.Add(new Card("Support tag", tagBody));

            // --- Schedule ---
            var schBody = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                Dock = DockStyle.Top
            };
            _rbSel.Text = "Current selection";
            _rbSel.AutoSize = true;
            _rbAllTagged.Text = "All MD-tagged supports in model";
            _rbAllTagged.AutoSize = true;
            _rbAllTagged.Checked = true;
            schBody.Controls.Add(_rbSel);
            schBody.Controls.Add(_rbAllTagged);
            schBody.Controls.Add(MakeButton("Export Support Schedule…", AccentBtn, OnExport));
            root.Controls.Add(new Card("Schedule", schBody));

            // Status
            var stBody = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                Dock = DockStyle.Top
            };
            _progress.Width = 300;
            _progress.Height = 14;
            _progress.Visible = false;
            stBody.Controls.Add(_progress);
            _txtStatus.Multiline = true;
            _txtStatus.ReadOnly = true;
            _txtStatus.BorderStyle = BorderStyle.FixedSingle;
            _txtStatus.Height = 72;
            _txtStatus.Width = 300;
            _txtStatus.Text = "Select one support geometry, then Select Similar.";
            stBody.Controls.Add(_txtStatus);
            _lblSig.Text = Names.Author + "  ·  v" + Names.Version;
            _lblSig.ForeColor = Theme.Subtle;
            _lblSig.Font = Theme.Ui(7.5F);
            _lblSig.AutoSize = true;
            stBody.Controls.Add(_lblSig);
            root.Controls.Add(new Card("Status", stBody));

            Controls.Add(root);
        }

        private void UpdateTolLabel()
        {
            double pct = _tol.Value / 10.0; // 5→0.5%, 20→2%, 100→10%
            _lblTol.Text = pct.ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }

        private double ToleranceFraction()
        {
            return (_tol.Value / 10.0) / 100.0;
        }

        private void OnSelectSimilar(object sender, EventArgs e)
        {
            Nw.Document doc = NavisApp.ActiveDocument;
            if (doc == null) { SetStatus("No active document."); return; }

            var opts = new MatchOptions
            {
                ToleranceFraction = ToleranceFraction(),
                PreferSameClass = _chkSameClass.Checked
            };

            if (!_chkWithin.Checked)
            {
                // Soft warn for huge models — count is expensive; rely on bridge threshold message
            }

            _progress.Visible = true;
            _progress.Value = 0;
            UseWaitCursor = true;
            try
            {
                var result = SelectSimilarBridge.SelectSimilar(doc, opts, _chkWithin.Checked, _chkAdd.Checked,
                    frac =>
                    {
                        int v = (int)Math.Max(0, Math.Min(100, frac * 100));
                        if (v != _progress.Value) _progress.Value = v;
                        System.Windows.Forms.Application.DoEvents();
                        return true;
                    });

                if (result.HugeWarned)
                {
                    MessageBox.Show(
                        "This model has many geometry items (>" + opts.HugeModelWarnThreshold.ToString(CultureInfo.InvariantCulture) + ").\r\n" +
                        "Matching can take a while. Prefer 'Within current selection' when possible.",
                        Names.Product, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                SetStatus(result.Note);
            }
            catch (Exception ex)
            {
                Diagnostics.Log("OnSelectSimilar: " + ex);
                SetStatus("Error: " + ex.Message);
            }
            finally
            {
                UseWaitCursor = false;
                _progress.Visible = false;
            }
        }

        private void OnSaveSet(object sender, EventArgs e)
        {
            Nw.Document doc = NavisApp.ActiveDocument;
            if (doc == null) { SetStatus("No active document."); return; }
            string msg = SelectSimilarBridge.SaveSelectionSet(doc, _txtSetName.Text);
            SetStatus(msg);
        }

        private void OnMarkPrimary(object sender, EventArgs e)
        {
            ApplySupportTag(Names.TypePrimary);
        }

        private void OnMarkSecondary(object sender, EventArgs e)
        {
            ApplySupportTag(Names.TypeSecondary);
        }

        private void OnClearTag(object sender, EventArgs e)
        {
            ApplySupportTag("");
        }

        private void ApplySupportTag(string type)
        {
            Nw.Document doc = NavisApp.ActiveDocument;
            if (doc == null) { SetStatus("No active document."); return; }
            if (doc.CurrentSelection.SelectedItems.Count == 0)
            {
                SetStatus("Select items to tag first (run Select Similar, or pick manually).");
                return;
            }
            UseWaitCursor = true;
            try
            {
                string msg = SelectSimilarBridge.TagSelection(doc, type, _txtFamily.Text);
                SetStatus(msg);
            }
            catch (Exception ex)
            {
                Diagnostics.Log("Tag: " + ex);
                SetStatus("Tag failed: " + ex.Message);
            }
            finally { UseWaitCursor = false; }
        }

        private void OnExport(object sender, EventArgs e)
        {
            Nw.Document doc = NavisApp.ActiveDocument;
            if (doc == null) { SetStatus("No active document."); return; }

            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "Excel workbook (*.xlsx)|*.xlsx";
                dlg.FileName = Names.DefaultScheduleFileName(DateTime.Now);
                dlg.Title = "Export Support Schedule";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                UseWaitCursor = true;
                try
                {
                    string msg = SelectSimilarBridge.ExportSchedule(doc, _rbSel.Checked, dlg.FileName);
                    SetStatus(msg);
                }
                catch (Exception ex)
                {
                    Diagnostics.Log("Export: " + ex);
                    SetStatus("Export failed: " + ex.Message);
                }
                finally { UseWaitCursor = false; }
            }
        }

        private void SetStatus(string msg)
        {
            _txtStatus.Text = msg ?? "";
        }

        private static Button MakeButton(string text, Action<Button> style, EventHandler click)
        {
            var b = new Button
            {
                Text = text,
                AutoSize = true,
                MinimumSize = new Size(140, 28),
                Margin = new Padding(0, 2, 6, 2),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 1;
            style(b);
            b.Click += click;
            return b;
        }

        private static void AccentBtn(Button b)
        {
            b.BackColor = Theme.Accent;
            b.ForeColor = Color.White;
            b.FlatAppearance.BorderColor = Theme.Accent;
        }

        private static void SecondaryBtn(Button b)
        {
            b.BackColor = Color.White;
            b.ForeColor = Theme.Text;
            b.FlatAppearance.BorderColor = Theme.CardBorder;
        }
    }
}
