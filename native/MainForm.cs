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
        readonly RampView tint = new RampView("Tint", "tint_sub", Color.White);
        readonly RampView tone = new RampView("Tone", "tone_sub", Color.FromArgb(128, 128, 128));
        readonly RampView shade = new RampView("Shade", "shade_sub", Color.Black);
        readonly SwatchGrid grid = new SwatchGrid();
        readonly ButtonRow actions = new ButtonRow();
        readonly AboutView about = new AboutView();
        readonly Toast toast = new Toast();
        readonly FooterView footer = new FooterView();
        Color cur;

        public MainForm()
        {
            Theme.Load();
            Store.Load();
            Loc.Init();
            if (Store.ThemePref == "light") Theme.Set(false);
            else if (Store.ThemePref == "dark") Theme.Set(true);

            Text = "Pipet Warna";
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            ForeColor = Theme.Fg;
            ClientSize = new Size(400, 640);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (Exception) { }

            pages[0].AddItem(hex);
            pages[0].AddItem(fmt);
            pages[1].AddItem(tint);
            pages[1].AddItem(tone);
            pages[1].AddItem(shade);
            pages[2].TopPad = 2;
            pages[2].AddItem(actions);
            pages[2].AddItem(grid);
            pages[3].AddItem(about);

            foreach (Page p in pages) Controls.Add(p);
            Controls.Add(tabs);
            Controls.Add(header);
            Controls.Add(toast);

            header.PickClicked += DoPick;
            header.PinClicked += TogglePin;
            header.ThemeClicked += ToggleTheme;
            header.LangClicked += ToggleLang;
            actions.Save.Clicked += SaveAllZip;
            actions.Clear.Clicked += ClearHistory;
            fmt.Copied += (k, v) => CopyToast(v);
            hex.Submitted += c => SetColor(c, true);
            tint.ColorClicked += c => CopyToast(Util.Hex(c));
            tone.ColorClicked += c => CopyToast(Util.Hex(c));
            shade.ColorClicked += c => CopyToast(Util.Hex(c));
            grid.Selected += c => { SetColor(c, false); ShowPage(0); };
            grid.Deleted += h =>
            {
                Store.History.Remove(h);
                RefreshHistory();
                Store.Save();
            };
            tabs.Changed += ShowPage;
            grid.SaveRequested += SaveColorJpg;

            ApplyTheme();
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
            tint.Cur = cur;
            tone.Cur = cur;
            shade.Cur = cur;
            tabs.Accent = cur;
            about.Accent = acc;
            actions.Save.Accent = acc;
            grid.Accent = acc;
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

        void SaveColorJpg(string hexCode)
        {
            Color c;
            if (!Util.TryParseHex(hexCode, out c)) return;
            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "Gambar JPG|*.jpg";
                dlg.FileName = "Warna-" + Util.Hex(c).Substring(1) + ".jpg";
                dlg.DefaultExt = "jpg";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    using (Bitmap bmp = Exporter.RenderFlat(c))
                        Exporter.SaveJpg(bmp, dlg.FileName);
                    toast.ShowText(Loc.T("saved_jpg"), this);
                }
                catch (Exception)
                {
                    toast.ShowText(Loc.T("save_fail"), this);
                }
            }
        }

        void ClearHistory()
        {
            if (Store.History.Count == 0)
            {
                toast.ShowText(Loc.T("hist_empty"), this);
                return;
            }
            if (MessageBox.Show(this, Loc.T("clear_confirm"), "Pipet Warna",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Store.History.Clear();
            RefreshHistory();
            Store.Save();
            toast.ShowText(Loc.T("cleared"), this);
        }

        void ToggleLang()
        {
            Loc.En = !Loc.En;
            Invalidate(true);
        }

        void SaveAllZip()
        {
            if (Store.History.Count == 0)
            {
                toast.ShowText(Loc.T("hist_empty"), this);
                return;
            }
            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "ZIP|*.zip";
                dlg.FileName = "Pipet-Warna-Palet.zip";
                dlg.DefaultExt = "zip";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Exporter.SaveZip(Store.History, dlg.FileName);
                    toast.ShowText(Loc.T("saved_zip") + " (" + Store.History.Count + ")", this);
                }
                catch (Exception)
                {
                    toast.ShowText(Loc.T("save_fail"), this);
                }
            }
        }

        readonly Timer fadeTimer = new Timer { Interval = 10 };
        readonly System.Diagnostics.Stopwatch fadeClock = new System.Diagnostics.Stopwatch();
        ThemeCurtain curtain;
        bool curtainToDark, curtainSwapped;
        float curtainMaxR;
        PointF curtainC;
        const int InMs = 300, OutMs = 180;

        void EndCurtain()
        {
            fadeTimer.Stop();
            if (curtain != null)
            {
                curtain.Close();
                curtain.Dispose();
                curtain = null;
            }
        }

        void SwapTheme()
        {
            Theme.Set(curtainToDark);
            Store.ThemePref = Theme.Dark ? "dark" : "light";
            ApplyTheme();
            SetColor(cur, false);
            Invalidate(true);
            Update();
        }

        void SetCurtainRadius(float r)
        {
            using (var gp = new System.Drawing.Drawing2D.GraphicsPath())
            {
                gp.AddEllipse(curtainC.X - r, curtainC.Y - r, r * 2, r * 2);
                Region old = curtain.Region;
                curtain.Region = new Region(gp);
                if (old != null) old.Dispose();
            }
        }

        // Animasi tema: lingkaran warna tema baru melebar dari tombol, lalu memudar.
        void ToggleTheme()
        {
            if (curtain != null)
            {
                if (!curtainSwapped) SwapTheme();
                EndCurtain();
            }
            curtainToDark = !Theme.Dark;
            curtainSwapped = false;
            try
            {
                Point tc = header.ThemeCenterPx();
                curtainC = new PointF(header.Left + tc.X, header.Top + tc.Y);
                int w = ClientSize.Width, h = ClientSize.Height;
                float dx = Math.Max(curtainC.X, w - curtainC.X), dy = Math.Max(curtainC.Y, h - curtainC.Y);
                curtainMaxR = (float)Math.Sqrt(dx * dx + dy * dy) + 4;
                curtain = new ThemeCurtain(curtainToDark ? Color.FromArgb(14, 16, 18) : Color.FromArgb(241, 243, 245));
                curtain.Bounds = RectangleToScreen(ClientRectangle);
                SetCurtainRadius(2);
                curtain.Show(this);
            }
            catch (Exception)
            {
                EndCurtain();
                SwapTheme();
                return;
            }
            fadeClock.Restart();
            fadeTimer.Tick -= FadeTick;
            fadeTimer.Tick += FadeTick;
            fadeTimer.Start();
        }

        void FadeTick(object sender, EventArgs e)
        {
            long t = fadeClock.ElapsedMilliseconds;
            if (curtain == null) { fadeTimer.Stop(); return; }
            if (!curtainSwapped)
            {
                double x = Math.Min(1.0, t / (double)InMs);
                double ease = 1 - Math.Pow(1 - x, 3);
                SetCurtainRadius((float)(curtainMaxR * ease) + 2);
                if (x >= 1)
                {
                    SwapTheme();
                    curtainSwapped = true;
                    fadeClock.Restart();
                }
                return;
            }
            double y = Math.Min(1.0, t / (double)OutMs);
            curtain.Opacity = Math.Max(0, 0.995 * (1 - y * y * (3 - 2 * y)));
            if (y >= 1) EndCurtain();
        }

        void ApplyTheme()
        {
            BackColor = Theme.Bg;
            ForeColor = Theme.Fg;
            foreach (Page p in pages)
            {
                p.BackColor = Theme.Bg;
                if (p.IsHandleCreated) Native.ScrollbarTheme(p.Handle, Theme.Dark);
            }
            hex.ApplyTheme();
            if (IsHandleCreated) Native.DarkTitleBar(Handle, Theme.Dark);
        }

        void RefreshHistory()
        {
            grid.Items = new System.Collections.Generic.List<string>(Store.History);
            tabs.Badge = Store.History.Count;
            actions.Save.Danger = Store.History.Count == 0;
            pages[2].Relayout();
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
            toast.ShowText(Loc.T("copied") + "  " + text, this);
        }

        void TogglePin()
        {
            TopMost = !TopMost;
            header.Pinned = TopMost;
            toast.ShowText(Loc.T(TopMost ? "pin_on" : "pin_off"), this);
        }

        void DoPick()
        {
            header.ResetAnim();
            header.Refresh();
            Application.DoEvents();
            System.Threading.Thread.Sleep(24);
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
                MessageBox.Show(this, Loc.T("pick_fail") + "\n\n" + ex.Message, "Pipet Warna");
            }
            finally
            {
                if (bmp != null) bmp.Dispose();
            }
        }

        bool Paste()
        {
            try
            {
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
            if (header == null || pages[2] == null) return;
            float s = DeviceDpi / 96f;
            int w = ClientSize.Width, hh = (int)Math.Round(header.LogicalHeight * s);
            int th = (int)Math.Round(tabs.LogicalHeight * s);
            header.SetBounds(0, 0, w, hh);
            tabs.SetBounds(0, hh, w, th);
            int fh = 0;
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
    }
}
