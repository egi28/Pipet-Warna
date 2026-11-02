using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace PipetWarna
{
    class MainForm : Form
    {
        readonly HeaderView header = new HeaderView();
        readonly TabBar tabs = new TabBar();
        readonly Page[] pages = { new Page(), new Page(), new Page(), new Page() };
        readonly HexBox hex = new HexBox();
        readonly FormatList fmt = new FormatList();
        readonly ContrastStrip contrast = new ContrastStrip();
        readonly RampView tint = new RampView("Tint", "campur putih", Color.White);
        readonly RampView tone = new RampView("Tone", "campur abu-abu", Color.FromArgb(128, 128, 128));
        readonly RampView shade = new RampView("Shade", "campur hitam", Color.Black);
        readonly ImageCanvas canvas = new ImageCanvas();
        readonly SwatchGrid grid = new SwatchGrid();
        readonly Toast toast = new Toast();
        readonly FooterView footer = new FooterView();
        Color cur;

        public MainForm()
        {
            Theme.Load();
            Store.Load();

            Text = "Pipet Warna";
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            ForeColor = Theme.Fg;
            ClientSize = new Size(400, 640);
            AllowDrop = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (Exception) { }

            pages[0].AddItem(hex);
            pages[0].AddItem(fmt);
            pages[0].AddItem(contrast);
            pages[1].AddItem(tint);
            pages[1].AddItem(tone);
            pages[1].AddItem(shade);
            pages[2].AddItem(canvas);
            pages[3].AddItem(grid);

            foreach (Page p in pages) Controls.Add(p);
            Controls.Add(tabs);
            Controls.Add(header);
            Controls.Add(footer);
            Controls.Add(toast);

            header.PickClicked += DoPick;
            header.PinClicked += TogglePin;
            header.HexClicked += () => CopyToast(Util.Hex(cur));
            fmt.Copied += (k, v) => CopyToast(v);
            hex.Submitted += c => SetColor(c, true);
            tint.ColorClicked += c => CopyToast(Util.Hex(c));
            tone.ColorClicked += c => CopyToast(Util.Hex(c));
            shade.ColorClicked += c => CopyToast(Util.Hex(c));
            canvas.OpenRequested += OpenImage;
            canvas.ColorPicked += c => { SetColor(c, true); CopyToast(Util.Hex(c)); };
            grid.Selected += c => { SetColor(c, false); ShowPage(0); };
            grid.Deleted += h =>
            {
                Store.History.Remove(h);
                RefreshHistory();
                Store.Save();
            };
            tabs.Changed += ShowPage;

            RefreshHistory();
            SetColor(Store.Current, false);
            ShowPage(0);
            LayoutAll();
        }

        void SetColor(Color c, bool addHistory)
        {
            cur = Color.FromArgb(255, c.R, c.G, c.B);
            Store.Current = cur;
            Color acc = Theme.Accent(cur);
            header.Cur = cur;
            fmt.Cur = cur;
            fmt.Accent = acc;
            contrast.Cur = cur;
            tint.Cur = cur;
            tone.Cur = cur;
            shade.Cur = cur;
            tabs.Accent = acc;
            hex.Accent = acc;
            hex.SetColor(cur);
            grid.CurrentHex = Util.Hex(cur);
            if (addHistory)
            {
                string h = Util.Hex(cur);
                Store.History.Remove(h);
                Store.History.Insert(0, h);
                if (Store.History.Count > 60) Store.History.RemoveRange(60, Store.History.Count - 60);
                RefreshHistory();
            }
            Store.Save();
        }

        void RefreshHistory()
        {
            grid.Items = new System.Collections.Generic.List<string>(Store.History);
            tabs.Badge = Store.History.Count;
            pages[3].Relayout();
        }

        void ShowPage(int i)
        {
            tabs.Index = i;
            for (int j = 0; j < pages.Length; j++) pages[j].Visible = j == i;
            pages[i].Relayout();
        }

        void CopyToast(string text)
        {
            Util.CopyText(text);
            toast.ShowText("Disalin  " + text, this);
        }

        void TogglePin()
        {
            TopMost = !TopMost;
            header.Pinned = TopMost;
            toast.ShowText(TopMost ? "Selalu di atas: aktif" : "Selalu di atas: mati", this);
        }

        void DoPick()
        {
            Rectangle vs = SystemInformation.VirtualScreen;
            Bitmap bmp = null;
            try
            {
                bmp = new Bitmap(vs.Width, vs.Height, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    try
                    {
                        g.CopyFromScreen(vs.X, vs.Y, 0, 0, vs.Size,
                            CopyPixelOperation.SourceCopy | CopyPixelOperation.CaptureBlt);
                    }
                    catch (Exception)
                    {
                        g.CopyFromScreen(vs.X, vs.Y, 0, 0, vs.Size, CopyPixelOperation.SourceCopy);
                    }
                }
                using (var pf = new PickerForm(bmp, vs))
                {
                    pf.ShowDialog(this);
                    if (pf.Picked)
                    {
                        SetColor(pf.Result, true);
                        CopyToast(Util.Hex(pf.Result));
                    }
                }
            }
            catch (Exception ex)
            {
                try
                {
                    string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PipetWarna");
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(Path.Combine(dir, "error.txt"), ex.ToString());
                }
                catch (Exception) { }
                MessageBox.Show(this, "Pipet layar gagal:\n\n" + ex.Message, "Pipet Warna");
            }
            finally
            {
                if (bmp != null) bmp.Dispose();
            }
        }

        void OpenImage()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Filter = "Gambar|*.png;*.jpg;*.jpeg;*.bmp;*.gif|Semua file|*.*";
                if (dlg.ShowDialog(this) == DialogResult.OK) LoadImage(dlg.FileName);
            }
        }

        void LoadImage(string path)
        {
            try
            {
                using (Image t = Image.FromFile(path))
                    canvas.SetImage(new Bitmap(t));
                ShowPage(2);
            }
            catch (Exception)
            {
                toast.ShowText("Gambar tidak bisa dibuka", this);
            }
        }

        bool Paste()
        {
            try
            {
                if (Clipboard.ContainsImage())
                {
                    Image im = Clipboard.GetImage();
                    if (im != null)
                    {
                        canvas.SetImage(new Bitmap(im));
                        im.Dispose();
                        ShowPage(2);
                        return true;
                    }
                }
                if (Clipboard.ContainsText())
                {
                    Color c;
                    if (Util.TryParseHex(Clipboard.GetText(), out c))
                    {
                        SetColor(c, true);
                        return true;
                    }
                }
            }
            catch (Exception) { }
            return false;
        }

        void LayoutAll()
        {
            if (header == null || pages[3] == null) return;
            float s = DeviceDpi / 96f;
            int w = ClientSize.Width, hh = (int)Math.Round(header.LogicalHeight * s);
            int th = (int)Math.Round(tabs.LogicalHeight * s);
            header.SetBounds(0, 0, w, hh);
            tabs.SetBounds(0, hh, w, th);
            int fh = (int)Math.Round(footer.LogicalHeight * s);
            footer.SetBounds(0, ClientSize.Height - fh, w, fh);
            int ph = Math.Max(10, ClientSize.Height - hh - th - fh);
            foreach (Page p in pages)
            {
                p.SetBounds(0, hh + th, w, ph);
                if (p.Visible) p.Relayout();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutAll();
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            LayoutAll();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.DarkTitleBar(Handle, Theme.Dark);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            Store.Save();
            base.OnFormClosing(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            foreach (Page p in pages)
            {
                if (!p.Visible) continue;
                p.AutoScrollPosition = new Point(0, -p.AutoScrollPosition.Y - e.Delta);
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((keyData & Keys.Control) != 0)
            {
                Keys k = keyData & Keys.KeyCode;
                if (k >= Keys.D1 && k <= Keys.D4)
                {
                    ShowPage((int)k - (int)Keys.D1);
                    return true;
                }
                if (k == Keys.E)
                {
                    DoPick();
                    return true;
                }
                if (k == Keys.V && !hex.HasFocus && Paste()) return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnDragEnter(DragEventArgs drgevent)
        {
            base.OnDragEnter(drgevent);
            drgevent.Effect = drgevent.Data.GetDataPresent(DataFormats.FileDrop)
                ? DragDropEffects.Copy : DragDropEffects.None;
        }

        protected override void OnDragDrop(DragEventArgs drgevent)
        {
            base.OnDragDrop(drgevent);
            var files = drgevent.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length > 0 && File.Exists(files[0])) LoadImage(files[0]);
        }
    }
}
