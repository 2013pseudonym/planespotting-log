using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("My Planespotting Log")]
[assembly: System.Reflection.AssemblyProduct("My Planespotting Log")]
[assembly: System.Reflection.AssemblyCompany("2013pseudonym")]
[assembly: System.Reflection.AssemblyCopyright("Copyright 2026 2013pseudonym")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

namespace SpotterLog
{
    class Entry
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string Photo = "";
        public string Aircraft = "";
        public string Airline = "";
        public string Registration = "";
        public DateTime Date = DateTime.Today;
        public string Location = "";
        public string Notes = "";
        public bool Favourite = false;
    }

    static class Store
    {
        public static string Root
        {
            get
            {
                string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                string root = Path.Combine(docs, "Planespotter Log");
                Directory.CreateDirectory(Path.Combine(root, "photos"));
                return root;
            }
        }
        static string CsvPath { get { return Path.Combine(Root, "log.csv"); } }
        public static string PhotoDir { get { return Path.Combine(Root, "photos"); } }

        static readonly string[] Header = { "Id", "Photo", "Aircraft", "Airline", "Registration", "Date", "Location", "Notes", "Favourite" };

        public static List<Entry> Load()
        {
            var list = new List<Entry>();
            if (!File.Exists(CsvPath)) return list;
            var rows = ParseCsv(File.ReadAllText(CsvPath, Encoding.UTF8));
            foreach (var r in rows.Skip(1))
            {
                if (r.Count < 8) continue;
                var e = new Entry();
                e.Id = r[0]; e.Photo = r[1]; e.Aircraft = r[2]; e.Airline = r[3];
                e.Registration = r[4];
                DateTime d;
                e.Date = DateTime.TryParse(r[5], System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out d) ? d : DateTime.Today;
                e.Location = r[6]; e.Notes = r[7];
                e.Favourite = r.Count > 8 && r[8].Trim().ToLowerInvariant() == "yes";
                list.Add(e);
            }
            return list;
        }

        public static void Save(List<Entry> list)
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", Header));
            foreach (var e in list)
            {
                sb.AppendLine(string.Join(",", new[] {
                    e.Id, e.Photo, e.Aircraft, e.Airline, e.Registration,
                    e.Date.ToString("yyyy-MM-dd"), e.Location, e.Notes, e.Favourite ? "yes" : "no" }.Select(Esc)));
            }
            string tmp = CsvPath + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(true));
            if (File.Exists(CsvPath)) File.Delete(CsvPath);
            File.Move(tmp, CsvPath);
        }

        static string Esc(string s)
        {
            s = s ?? "";
            if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0)
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var cur = new StringBuilder();
            bool q = false;
            if (text.Length > 0 && text[0] == '﻿') text = text.Substring(1);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (q)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cur.Append('"'); i++; }
                        else q = false;
                    }
                    else cur.Append(c);
                }
                else if (c == '"') q = true;
                else if (c == ',') { row.Add(cur.ToString()); cur.Clear(); }
                else if (c == '\r') { }
                else if (c == '\n') { row.Add(cur.ToString()); cur.Clear(); rows.Add(row); row = new List<string>(); }
                else cur.Append(c);
            }
            if (cur.Length > 0 || row.Count > 0) { row.Add(cur.ToString()); rows.Add(row); }
            return rows;
        }

        // copy photo into the photos folder
        public static string ImportPhoto(string source, string reg)
        {
            string ext = Path.GetExtension(source);
            string safeReg = new string((reg ?? "").Where(ch => char.IsLetterOrDigit(ch) || ch == '-').ToArray());
            if (safeReg.Length == 0) safeReg = "photo";
            string name = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "_" + safeReg + ext;
            File.Copy(source, Path.Combine(PhotoDir, name), true);
            return name;
        }
    }

    class MainForm : Form
    {
        List<Entry> entries;
        Entry current; // null = new spot
        string pendingPhoto;
        bool loadingFilters;

        TextBox txtSearch = new TextBox();
        ComboBox cboAirline = new ComboBox(), cboAircraft = new ComboBox(), cboLocation = new ComboBox();
        DateTimePicker dtFrom = new DateTimePicker(), dtTo = new DateTimePicker();
        CheckBox chkFavOnly = new CheckBox(), chkHasPhoto = new CheckBox();
        Button btnClear = new Button();

        ListView list = new ListView();

        PictureBox pic = new PictureBox();
        Button btnBrowse = new Button(), btnView = new Button();
        TextBox txtAircraft = new TextBox(), txtAirline = new TextBox(), txtReg = new TextBox(),
                txtLocation = new TextBox(), txtNotes = new TextBox();
        DateTimePicker dtDate = new DateTimePicker();
        CheckBox chkFav = new CheckBox();
        Button btnSave = new Button(), btnNew = new Button(), btnDelete = new Button();
        Panel grpDetails = new Panel();
        Label lblDetails = new Label();

        ToolStripStatusLabel status = new ToolStripStatusLabel();

        public MainForm()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "My Planespotting Log";
            ClientSize = new Size(1140, 720);
            MinimumSize = new Size(1000, 680);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9.75f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // menu
            var menu = new MenuStrip { BackColor = Color.White, RenderMode = ToolStripRenderMode.System };
            var mFile = new ToolStripMenuItem("&File");
            mFile.DropDownItems.Add("&New spot", null, (s, e) => NewEntry());
            mFile.DropDownItems.Add("Open log &folder", null, (s, e) => { try { System.Diagnostics.Process.Start(Store.Root); } catch { } });
            mFile.DropDownItems.Add(new ToolStripSeparator());
            mFile.DropDownItems.Add("E&xit", null, (s, e) => Close());
            var mHelp = new ToolStripMenuItem("&Help");
            mHelp.DropDownItems.Add("&About", null, (s, e) => MessageBox.Show(this,
                "My Planespotting Log v1.0\nMade by 2013pseudonym\n\nYour spots are saved in:\n" + Store.Root, "About"));
            menu.Items.Add(mFile); menu.Items.Add(mHelp);

            var statusStrip = new StatusStrip { BackColor = Color.FromArgb(243, 243, 243), SizingGrip = false };
            statusStrip.Items.Add(status);

            // filters
            var filterBar = new Panel { Dock = DockStyle.Top, Height = 84, BackColor = Color.FromArgb(243, 243, 243) };
            int y1 = 14, y2 = 48;
            AddLabel(filterBar, "Search", 14, y1 + 3);
            txtSearch.SetBounds(70, y1, 230, 25);
            txtSearch.BorderStyle = BorderStyle.FixedSingle;
            filterBar.Controls.Add(txtSearch);
            AddLabel(filterBar, "Airline", 318, y1 + 3);
            SetupCombo(cboAirline, 372, y1, 150); filterBar.Controls.Add(cboAirline);
            AddLabel(filterBar, "Aircraft", 538, y1 + 3);
            SetupCombo(cboAircraft, 598, y1, 150); filterBar.Controls.Add(cboAircraft);
            AddLabel(filterBar, "Location", 764, y1 + 3);
            SetupCombo(cboLocation, 828, y1, 170); filterBar.Controls.Add(cboLocation);

            AddLabel(filterBar, "From", 14, y2 + 3);
            SetupDateFilter(dtFrom, 70, y2); filterBar.Controls.Add(dtFrom);
            AddLabel(filterBar, "To", 228, y2 + 3);
            SetupDateFilter(dtTo, 254, y2); filterBar.Controls.Add(dtTo);
            dtTo.Value = DateTime.Today;
            chkFavOnly.Text = "Favourites only"; chkFavOnly.AutoSize = true; chkFavOnly.Location = new Point(420, y2 + 2);
            chkHasPhoto.Text = "Has a photo"; chkHasPhoto.AutoSize = true; chkHasPhoto.Location = new Point(550, y2 + 2);
            filterBar.Controls.Add(chkFavOnly); filterBar.Controls.Add(chkHasPhoto);
            btnClear.Text = "Clear filters"; btnClear.SetBounds(668, y2 - 1, 100, 28);
            StyleButton(btnClear, false);
            btnClear.Click += (s, e) => ClearFilters();
            filterBar.Controls.Add(btnClear);

            txtSearch.TextChanged += (s, e) => RefreshList();
            chkFavOnly.CheckedChanged += (s, e) => RefreshList();
            chkHasPhoto.CheckedChanged += (s, e) => RefreshList();

            // list
            float scale = 1f;
            using (var g = CreateGraphics()) scale = g.DpiX / 96f;
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.FullRowSelect = true;
            list.MultiSelect = false;
            list.HideSelection = false;
            list.BorderStyle = BorderStyle.FixedSingle;
            list.SmallImageList = new ImageList { ImageSize = new Size(1, (int)(26 * scale)) };  // taller rows
            list.Columns.Add("Fav", (int)(38 * scale), HorizontalAlignment.Center);
            list.Columns.Add("Date", (int)(92 * scale));
            list.Columns.Add("Rego", (int)(78 * scale));
            list.Columns.Add("Aircraft", (int)(125 * scale));
            list.Columns.Add("Airline", (int)(120 * scale));
            list.Columns.Add("Location", (int)(150 * scale));
            list.SelectedIndexChanged += (s, e) => { if (list.SelectedItems.Count == 1) LoadEntry((Entry)list.SelectedItems[0].Tag); };
            list.ColumnClick += OnColumnClick;
            var ctx = new ContextMenuStrip();
            var miFav = new ToolStripMenuItem("Favourite", null, (s, e) => ToggleFavourite());
            ctx.Items.Add(miFav);
            ctx.Items.Add("Delete", null, (s, e) => DeleteEntry());
            ctx.Opening += (s, e) =>
            {
                if (list.SelectedItems.Count != 1) { e.Cancel = true; return; }
                miFav.Checked = ((Entry)list.SelectedItems[0].Tag).Favourite;
            };
            list.ContextMenuStrip = ctx;

            // right side
            var right = new Panel { Dock = DockStyle.Right, Width = 470, Padding = new Padding(14, 0, 0, 0) };

            var photoPanel = new Panel { Dock = DockStyle.Fill };
            var lblPhoto = new Label { Text = "Photo", Dock = DockStyle.Top, Height = 28, Font = new Font("Segoe UI", 11f, FontStyle.Bold) };
            pic.Dock = DockStyle.Fill;
            pic.BorderStyle = BorderStyle.FixedSingle;
            pic.SizeMode = PictureBoxSizeMode.Zoom;
            pic.BackColor = Color.FromArgb(245, 245, 245);
            pic.Paint += OnPicPaint;
            pic.DoubleClick += (s, e) => OpenPhoto();
            var photoBtns = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(0, 6, 0, 0) };
            btnBrowse.Text = "Browse..."; btnBrowse.Size = new Size(95, 28); StyleButton(btnBrowse, false);
            btnBrowse.Click += (s, e) => ChoosePhoto();
            btnView.Text = "View full size"; btnView.Size = new Size(110, 28); StyleButton(btnView, false);
            btnView.Click += (s, e) => OpenPhoto();
            photoBtns.Controls.Add(btnBrowse); photoBtns.Controls.Add(btnView);
            photoPanel.Controls.Add(pic);
            photoPanel.Controls.Add(photoBtns);
            photoPanel.Controls.Add(lblPhoto);

            grpDetails.Dock = DockStyle.Bottom;
            grpDetails.Height = 345;
            lblDetails.Text = "Details"; lblDetails.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            lblDetails.AutoSize = true; lblDetails.Location = new Point(0, 10);
            grpDetails.Controls.Add(lblDetails);
            int lx = 0, tx = 95, tw = 360, y = 44, gap = 32;
            AddLabel(grpDetails, "Aircraft", lx, y + 3); txtAircraft.SetBounds(tx, y, tw, 25); y += gap;
            AddLabel(grpDetails, "Airline", lx, y + 3); txtAirline.SetBounds(tx, y, tw, 25); y += gap;
            AddLabel(grpDetails, "Registration", lx, y + 3); txtReg.SetBounds(tx, y, 150, 25); y += gap;
            AddLabel(grpDetails, "Date", lx, y + 3); dtDate.SetBounds(tx, y, 150, 25); y += gap;
            AddLabel(grpDetails, "Location", lx, y + 3); txtLocation.SetBounds(tx, y, tw, 25); y += gap;
            AddLabel(grpDetails, "Notes", lx, y + 3); txtNotes.SetBounds(tx, y, tw, 52); y += 60;
            foreach (var t in new[] { txtAircraft, txtAirline, txtReg, txtLocation, txtNotes }) t.BorderStyle = BorderStyle.FixedSingle;
            chkFav.Text = "★ Favourite"; chkFav.AutoSize = true; chkFav.Location = new Point(tx, y); y += 32;
            txtNotes.Multiline = true; txtNotes.ScrollBars = ScrollBars.Vertical;
            txtReg.CharacterCasing = CharacterCasing.Upper;
            dtDate.Format = DateTimePickerFormat.Short;
            btnSave.Text = "Save"; btnSave.SetBounds(tx, y, 85, 30); StyleButton(btnSave, true);
            btnNew.Text = "New"; btnNew.SetBounds(tx + 92, y, 85, 30); StyleButton(btnNew, false);
            btnDelete.Text = "Delete"; btnDelete.SetBounds(tx + 184, y, 85, 30); StyleButton(btnDelete, false);
            btnSave.Click += (s, e) => SaveEntry();
            btnNew.Click += (s, e) => NewEntry();
            btnDelete.Click += (s, e) => DeleteEntry();
            grpDetails.Controls.AddRange(new Control[] { txtAircraft, txtAirline, txtReg, dtDate, txtLocation, txtNotes, chkFav, btnSave, btnNew, btnDelete });

            right.Controls.Add(photoPanel);
            right.Controls.Add(grpDetails);

            var middle = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 12, 14, 12) };
            var leftPanel = new Panel { Dock = DockStyle.Fill };
            leftPanel.Controls.Add(list);
            middle.Controls.Add(leftPanel);
            middle.Controls.Add(right);

            Controls.Add(middle);
            Controls.Add(filterBar);
            Controls.Add(statusStrip);
            Controls.Add(menu);
            MainMenuStrip = menu;
            ResumeLayout(false);
            PerformLayout();

            KeyPreview = true;
            KeyDown += (s, e) => { if (e.Control && e.KeyCode == Keys.S) { SaveEntry(); e.SuppressKeyPress = true; } };

            try { entries = Store.Load(); }
            catch (Exception ex) { entries = new List<Entry>(); MessageBox.Show("Couldn't read the log file:\n" + ex.Message); }
            FillFilterLists();
            RefreshList();
            NewEntry();
        }

        static void StyleButton(Button b, bool main)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            if (main)
            {
                b.BackColor = Color.FromArgb(0, 103, 192);
                b.ForeColor = Color.White;
                b.FlatAppearance.BorderSize = 0;
            }
            else
            {
                b.BackColor = Color.FromArgb(251, 251, 251);
                b.FlatAppearance.BorderColor = Color.FromArgb(200, 200, 200);
            }
        }

        static void AddLabel(Control parent, string text, int x, int y)
        {
            parent.Controls.Add(new Label { Text = text, AutoSize = true, Location = new Point(x, y) });
        }

        void SetupCombo(ComboBox c, int x, int y, int w)
        {
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.FlatStyle = FlatStyle.Flat;
            c.SetBounds(x, y, w, 23);
            c.SelectedIndexChanged += (s, e) => { if (!loadingFilters) RefreshList(); };
        }

        void SetupDateFilter(DateTimePicker d, int x, int y)
        {
            d.Format = DateTimePickerFormat.Short;
            d.ShowCheckBox = true;
            d.Checked = false;
            d.SetBounds(x, y, 140, 25);
            d.ValueChanged += (s, e) => RefreshList();
        }

        void FillFilterLists()
        {
            loadingFilters = true;
            Fill(cboAirline, "All airlines", entries.Select(e => e.Airline));
            Fill(cboAircraft, "All aircraft", entries.Select(e => e.Aircraft));
            Fill(cboLocation, "All locations", entries.Select(e => e.Location));
            loadingFilters = false;
        }

        static void Fill(ComboBox c, string all, IEnumerable<string> values)
        {
            string keep = c.SelectedIndex > 0 ? (string)c.SelectedItem : null;
            c.Items.Clear();
            c.Items.Add(all);
            foreach (var v in values.Where(v => v != "").Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(v => v))
                c.Items.Add(v);
            int i = keep != null ? c.Items.IndexOf(keep) : 0;
            c.SelectedIndex = i < 0 ? 0 : i;
        }

        bool AnyFilterOn()
        {
            return cboAirline.SelectedIndex > 0 || cboAircraft.SelectedIndex > 0 || cboLocation.SelectedIndex > 0
                || dtFrom.Checked || dtTo.Checked || chkFavOnly.Checked || chkHasPhoto.Checked;
        }

        void ClearFilters()
        {
            loadingFilters = true;
            cboAirline.SelectedIndex = 0; cboAircraft.SelectedIndex = 0; cboLocation.SelectedIndex = 0;
            dtFrom.Checked = false; dtTo.Checked = false;
            chkFavOnly.Checked = false; chkHasPhoto.Checked = false;
            txtSearch.Text = "";
            loadingFilters = false;
            RefreshList();
        }

        bool cantPreview;

        void OnPicPaint(object sender, PaintEventArgs e)
        {
            if (pic.Image != null) return;
            string msg = cantPreview ? "Can't show a preview of this file type\n(the photo is still attached and will be saved)" : "No Photo Uploaded";
            TextRenderer.DrawText(e.Graphics, msg, new Font("Segoe UI", 12f), pic.ClientRectangle,
                Color.Gray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }

        // raw files
        static readonly string[] RawTypes = { ".dng", ".cr2", ".cr3", ".crw", ".nef", ".nrw", ".arw", ".srf", ".sr2", ".orf",
            ".rw2", ".raf", ".pef", ".srw", ".x3f", ".3fr", ".erf", ".kdc", ".mrw", ".mos", ".iiq", ".rwl", ".raw", ".dcr", ".mef" };

        static Image LoadAnyImage(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            bool isRaw = RawTypes.Contains(Path.GetExtension(path).ToLowerInvariant());
            Image img = null;
            if (!isRaw) img = TryGdi(bytes);
            if (img == null && isRaw) img = TryEmbeddedJpeg(bytes);
            if (img == null) img = TryWindowsCodecs(bytes); // webp, heic etc
            if (img == null) img = TryEmbeddedJpeg(bytes);
            return img;
        }

        static Image TryGdi(byte[] bytes)
        {
            try
            {
                using (var ms = new MemoryStream(bytes))
                using (var img = Image.FromStream(ms))
                {
                    var bmp = new Bitmap(img);
                    FixRotation(img, bmp);
                    return bmp;
                }
            }
            catch { return null; }
        }

        // fix sideways photos
        static void FixRotation(Image src, Image dst)
        {
            try
            {
                if (!src.PropertyIdList.Contains(0x0112)) return;
                byte[] v = src.GetPropertyItem(0x0112).Value;
                int o = v[0] != 0 ? v[0] : (v.Length > 1 ? v[1] : 1);
                if (o == 3) dst.RotateFlip(RotateFlipType.Rotate180FlipNone);
                else if (o == 6) dst.RotateFlip(RotateFlipType.Rotate90FlipNone);
                else if (o == 8) dst.RotateFlip(RotateFlipType.Rotate270FlipNone);
            }
            catch { }
        }

        // uses the windows photo codecs
        static Image TryWindowsCodecs(byte[] bytes)
        {
            try
            {
                var asm = System.Reflection.Assembly.Load("PresentationCore, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35");
                var tDecoder = asm.GetType("System.Windows.Media.Imaging.BitmapDecoder");
                var tOptions = asm.GetType("System.Windows.Media.Imaging.BitmapCreateOptions");
                var tCache = asm.GetType("System.Windows.Media.Imaging.BitmapCacheOption");
                var tFrame = asm.GetType("System.Windows.Media.Imaging.BitmapFrame");
                var tSource = asm.GetType("System.Windows.Media.Imaging.BitmapSource");
                var tEncoder = asm.GetType("System.Windows.Media.Imaging.PngBitmapEncoder");
                using (var ms = new MemoryStream(bytes))
                {
                    var create = tDecoder.GetMethod("Create", new[] { typeof(Stream), tOptions, tCache });
                    var decoder = create.Invoke(null, new object[] { ms, Enum.Parse(tOptions, "None"), Enum.Parse(tCache, "OnLoad") });
                    var frames = (System.Collections.IList)tDecoder.GetProperty("Frames").GetValue(decoder, null);
                    if (frames.Count == 0) return null;
                    var frame = tFrame.GetMethod("Create", new[] { tSource }).Invoke(null, new[] { frames[0] });
                    var encoder = Activator.CreateInstance(tEncoder);
                    ((System.Collections.IList)tEncoder.GetProperty("Frames").GetValue(encoder, null)).Add(frame);
                    using (var outMs = new MemoryStream())
                    {
                        tEncoder.GetMethod("Save", new[] { typeof(Stream) }).Invoke(encoder, new object[] { outMs });
                        outMs.Position = 0;
                        using (var img = Image.FromStream(outMs)) return new Bitmap(img);
                    }
                }
            }
            catch { return null; }
        }

        // raw files have a jpeg preview inside them, find the biggest one
        static Image TryEmbeddedJpeg(byte[] bytes)
        {
            int bestStart = -1, bestArea = 0, tries = 0;
            for (int i = 0; i < bytes.Length - 3 && tries < 60; i++)
            {
                if (bytes[i] != 0xFF || bytes[i + 1] != 0xD8 || bytes[i + 2] != 0xFF) continue;
                tries++;
                try
                {
                    using (var ms = new MemoryStream(bytes, i, bytes.Length - i))
                    using (var img = Image.FromStream(ms, false, false))
                    {
                        int area = img.Width * img.Height;
                        if (area > bestArea) { bestArea = area; bestStart = i; }
                    }
                }
                catch { }
            }
            if (bestStart < 0) return null;
            try
            {
                using (var ms = new MemoryStream(bytes, bestStart, bytes.Length - bestStart))
                using (var img = Image.FromStream(ms))
                {
                    var bmp = new Bitmap(img);
                    FixRotation(img, bmp);
                    return bmp;
                }
            }
            catch { return null; }
        }

        void ShowPhoto(string path)
        {
            if (pic.Image != null) { var old = pic.Image; pic.Image = null; old.Dispose(); }
            cantPreview = false;
            bool exists = !string.IsNullOrEmpty(path) && File.Exists(path);
            if (exists)
            {
                Cursor = Cursors.WaitCursor;
                try { pic.Image = LoadAnyImage(path); } catch { }
                Cursor = Cursors.Default;
                cantPreview = pic.Image == null;
            }
            btnView.Enabled = exists;
            pic.Invalidate();
        }

        string CurrentPhotoPath()
        {
            if (pendingPhoto != null) return pendingPhoto;
            if (current != null && current.Photo != "") return Path.Combine(Store.PhotoDir, current.Photo);
            return null;
        }

        static string AllPhotoTypes
        {
            get
            {
                var types = new List<string> { ".jpg", ".jpeg", ".jpe", ".jfif", ".png", ".bmp", ".gif", ".tif", ".tiff", ".ico",
                    ".webp", ".heic", ".heif", ".avif", ".jxr", ".wdp", ".hdp" };
                types.AddRange(RawTypes);
                return string.Join(";", types.Select(x => "*" + x).ToArray());
            }
        }

        void ChoosePhoto()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Choose a photo";
                dlg.Filter = "All photos|" + AllPhotoTypes + "|JPEG|*.jpg;*.jpeg;*.jpe;*.jfif|PNG|*.png|RAW camera files|" + string.Join(";", RawTypes.Select(x => "*" + x).ToArray()) + "|All files|*.*";
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    pendingPhoto = dlg.FileName;
                    ShowPhoto(pendingPhoto);
                }
            }
        }

        void OpenPhoto()
        {
            string p = CurrentPhotoPath();
            if (p != null && File.Exists(p)) { try { System.Diagnostics.Process.Start(p); } catch { } }
        }

        void NewEntry()
        {
            current = null; pendingPhoto = null;
            txtAircraft.Text = txtAirline.Text = txtReg.Text = txtLocation.Text = txtNotes.Text = "";
            dtDate.Value = DateTime.Today;
            chkFav.Checked = false;
            ShowPhoto(null);
            list.SelectedItems.Clear();
            lblDetails.Text = "Details (new spot)";
            btnDelete.Enabled = false;
            txtAircraft.Focus();
        }

        void LoadEntry(Entry e)
        {
            current = e; pendingPhoto = null;
            txtAircraft.Text = e.Aircraft; txtAirline.Text = e.Airline; txtReg.Text = e.Registration;
            txtLocation.Text = e.Location; txtNotes.Text = e.Notes;
            dtDate.Value = e.Date < dtDate.MinDate ? DateTime.Today : e.Date;
            chkFav.Checked = e.Favourite;
            ShowPhoto(CurrentPhotoPath());
            lblDetails.Text = "Details";
            btnDelete.Enabled = true;
        }

        void SaveEntry()
        {
            if (txtAircraft.Text.Trim() == "" && txtReg.Text.Trim() == "")
            {
                MessageBox.Show(this, "Please enter at least the aircraft or the rego.", "Can't save");
                return;
            }
            bool isNew = current == null;
            var e = current ?? new Entry();
            try
            {
                if (pendingPhoto != null)
                {
                    e.Photo = Store.ImportPhoto(pendingPhoto, txtReg.Text.Trim());
                    pendingPhoto = null;
                }
                e.Aircraft = txtAircraft.Text.Trim();
                e.Airline = txtAirline.Text.Trim();
                e.Registration = txtReg.Text.Trim();
                e.Date = dtDate.Value.Date;
                e.Location = txtLocation.Text.Trim();
                e.Notes = txtNotes.Text.Trim();
                e.Favourite = chkFav.Checked;
                if (isNew) entries.Add(e);
                Store.Save(entries);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Couldn't save:\n" + ex.Message, "Error");
                return;
            }
            FillFilterLists();
            RefreshList();
            SelectEntry(e);
            status.Text += "  |  Saved " + (e.Registration != "" ? e.Registration : e.Aircraft);
        }

        void ToggleFavourite()
        {
            if (list.SelectedItems.Count != 1) return;
            var e = (Entry)list.SelectedItems[0].Tag;
            e.Favourite = !e.Favourite;
            Store.Save(entries);
            if (current == e) chkFav.Checked = e.Favourite;
            RefreshList();
            SelectEntry(e);
        }

        void DeleteEntry()
        {
            if (current == null) return;
            if (MessageBox.Show(this, "Are you sure you want to delete " + (current.Registration != "" ? current.Registration : "this spot") + "?",
                "Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            entries.Remove(current);
            Store.Save(entries);
            FillFilterLists();
            RefreshList();
            NewEntry();
        }

        int sortCol = 1; bool sortDesc = true;
        void OnColumnClick(object sender, ColumnClickEventArgs e)
        {
            if (e.Column == sortCol) sortDesc = !sortDesc; else { sortCol = e.Column; sortDesc = e.Column <= 1; }
            RefreshList();
        }

        void RefreshList()
        {
            if (loadingFilters || entries == null) return;
            string q = txtSearch.Text.Trim().ToLowerInvariant();
            string airline = cboAirline.SelectedIndex > 0 ? (string)cboAirline.SelectedItem : null;
            string aircraft = cboAircraft.SelectedIndex > 0 ? (string)cboAircraft.SelectedItem : null;
            string location = cboLocation.SelectedIndex > 0 ? (string)cboLocation.SelectedItem : null;

            var rows = entries.Where(e =>
                (q == "" || (e.Aircraft + " " + e.Airline + " " + e.Registration + " " + e.Location + " " + e.Notes)
                    .ToLowerInvariant().Contains(q))
                && (airline == null || string.Equals(e.Airline, airline, StringComparison.OrdinalIgnoreCase))
                && (aircraft == null || string.Equals(e.Aircraft, aircraft, StringComparison.OrdinalIgnoreCase))
                && (location == null || string.Equals(e.Location, location, StringComparison.OrdinalIgnoreCase))
                && (!dtFrom.Checked || e.Date >= dtFrom.Value.Date)
                && (!dtTo.Checked || e.Date <= dtTo.Value.Date)
                && (!chkFavOnly.Checked || e.Favourite)
                && (!chkHasPhoto.Checked || e.Photo != ""));

            Func<Entry, string> key;
            switch (sortCol)
            {
                case 0: key = e => e.Favourite ? "1" : "0"; break;
                case 2: key = e => e.Registration; break;
                case 3: key = e => e.Aircraft; break;
                case 4: key = e => e.Airline; break;
                case 5: key = e => e.Location; break;
                default: key = e => e.Date.ToString("yyyyMMdd"); break;
            }

            // favourites at the top if no filters
            IOrderedEnumerable<Entry> sorted;
            if (!AnyFilterOn())
                sorted = sortDesc ? rows.OrderByDescending(e => e.Favourite).ThenByDescending(key)
                                  : rows.OrderByDescending(e => e.Favourite).ThenBy(key);
            else
                sorted = sortDesc ? rows.OrderByDescending(key) : rows.OrderBy(key);

            list.BeginUpdate();
            list.Items.Clear();
            foreach (var e in sorted)
            {
                var it = new ListViewItem(new[] { e.Favourite ? "★" : "", e.Date.ToShortDateString(), e.Registration, e.Aircraft, e.Airline, e.Location });
                it.Tag = e;
                if (e.Favourite) it.BackColor = Color.FromArgb(255, 248, 214);
                list.Items.Add(it);
            }
            list.EndUpdate();

            int shown = list.Items.Count;
            status.Text = shown == entries.Count ? entries.Count + " spots in your log" : "Showing " + shown + " of " + entries.Count + " spots";
        }

        void SelectEntry(Entry e)
        {
            foreach (ListViewItem it in list.Items)
                if (it.Tag == e) { it.Selected = true; it.EnsureVisible(); break; }
        }

        [STAThread]
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        static void Main()
        {
            try { if (Environment.OSVersion.Version.Major >= 6) SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
