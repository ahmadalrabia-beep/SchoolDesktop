using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public partial class MainForm : Form
    {
        private const string AppVersion = "v5.0";
        private ListView lvRooms;
        private TextBox txtLiveUrl, txtMsg;
        private ComboBox cmbTarget, cmbMode, cmbVoice;
        private Label lblFile, lblStats, lblDynamic, lblVoice, lblTotalCount, lblOnlineCount, lblOfflineCount;
        private FlowLayoutPanel filePanel;
        private string selectedFile = "";

        public MainForm()
        {
            Text = $"الأمثل للبث المدرسي الذكي — ثانوية دار الحكمة ({AppVersion})";
            Size = new Size(1160, 760); MinimumSize = new Size(980, 640); StartPosition = FormStartPosition.CenterScreen;
            RightToLeft = RightToLeft.Yes; RightToLeftLayout = true; Font = new Font("Segoe UI", 10f); BackColor = Color.FromArgb(241, 245, 249);
            if (File.Exists("app.ico")) Icon = new Icon("app.ico");

            Color darkTeal = Color.FromArgb(14, 58, 64); Color emerald = Color.FromArgb(13, 148, 136);
            var sideBar = new Panel { Dock = DockStyle.Left, Width = 235, BackColor = darkTeal, Padding = new Padding(14, 20, 14, 20) };
            var lblBrand = new Label { Text = "الأمثل للبث الذكي\nثانوية دار الحكمة", Dock = DockStyle.Top, Height = 65, ForeColor = Color.White, Font = new Font("Segoe UI", 13f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter };
            var sep = new Panel { Dock = DockStyle.Top, Height = 2, BackColor = Color.FromArgb(30, 80, 88), Margin = new Padding(0, 8, 0, 16) };

            var btnAdd = UIHelper.MakeSideBtn("➕  إضافة شاشة جديدة", emerald);
            btnAdd.Click += (s, e) => { using var dlg = new AddScreenDialog(Store.Rooms.Keys.DefaultIfEmpty(0).Max() + 1); if (dlg.ShowDialog() == DialogResult.OK) RefreshList(); };
            var btnUsers = UIHelper.MakeSideBtn("👥  إدارة المستخدمين", Color.FromArgb(20, 83, 92));
            btnUsers.Click += (s, e) => { using var dlg = new UsersDialog(); dlg.ShowDialog(); };
            var btnEdit = UIHelper.MakeSideBtn("✏  تعديل اسم الشاشة", Color.FromArgb(20, 83, 92));
            btnEdit.Click += (s, e) => RenameSelected();
            var btnDel = UIHelper.MakeSideBtn("🗑  حذف وفك ارتباط", Color.FromArgb(185, 28, 28));
            btnDel.Click += (s, e) => DeleteChecked();
            var lblVer = new Label { Text = $"الإصدار {AppVersion}\nالمنفذ النشط: 8090", Dock = DockStyle.Bottom, Height = 45, ForeColor = Color.FromArgb(148, 163, 184), Font = new Font("Segoe UI", 9f), TextAlign = ContentAlignment.MiddleCenter };
            sideBar.Controls.AddRange(new Control[] { lblVer, btnDel, btnEdit, btnUsers, btnAdd, sep, lblBrand });

            var topBar = new Panel { Dock = DockStyle.Top, Height = 62, BackColor = Color.White, Padding = new Padding(20, 10, 20, 10) };
            lblStats = new Label { Text = $"السيرفر المركزي نشط: http://{Store.LocalIP}:8090", Dock = DockStyle.Fill, ForeColor = darkTeal, Font = new Font("Segoe UI", 11f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
            topBar.Controls.Add(lblStats);

            var mainBox = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Padding = new Padding(18, 14, 18, 14) };
            mainBox.RowStyles.Add(new RowStyle(SizeType.Absolute, 92f)); mainBox.RowStyles.Add(new RowStyle(SizeType.Absolute, 185f)); mainBox.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var statsRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, 0, 0, 10) };
            for (int i = 0; i < 3; i++) statsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
            statsRow.Controls.Add(UIHelper.MakeStatCard("إجمالي الشاشات المضافة", out lblTotalCount, darkTeal), 0, 0);
            statsRow.Controls.Add(UIHelper.MakeStatCard("الشاشات المتصلة الآن", out lblOnlineCount, emerald), 1, 0);
            statsRow.Controls.Add(UIHelper.MakeStatCard("الشاشات غير المتصلة", out lblOfflineCount, Color.FromArgb(220, 38, 38)), 2, 0);
            mainBox.Controls.Add(statsRow, 0, 0);

            var cardSend = new ModernCard { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12) };
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 6 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120f)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95f)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 85f)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28f));
            for (int i = 0; i < 3; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));

            var lblSec = new Label { Text = "مركز البث المباشر وإرسال التنبيهات (اضغط Enter للإرسال الفوري)", AutoSize = true, ForeColor = darkTeal, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold) };
            grid.Controls.Add(lblSec, 0, 0); grid.SetColumnSpan(lblSec, 6);
            grid.Controls.Add(MakeLbl("الشاشة المستهدفة:"), 0, 1); cmbTarget = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList }; grid.Controls.Add(cmbTarget, 1, 1);
            grid.Controls.Add(MakeLbl("نوع العرض:"), 2, 1); cmbMode = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbMode.Items.AddRange(new object[] { "بث مباشر (يوتيوب أو محلي)", "ملف صورة أو فيديو أو صوت", "إعلان نصي + نطق صوتي", "إنهاء العرض (شاشة الساعة)" });
            cmbMode.SelectedIndexChanged += (s, e) => UpdateModeUI(); grid.Controls.Add(cmbMode, 3, 1);

            lblVoice = MakeLbl("نوع الصوت:"); grid.Controls.Add(lblVoice, 4, 1);
            cmbVoice = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbVoice.Items.AddRange(new object[] { "صوت عربي (طبيعي)", "صوت عربي (هادئ وواضح)", "صوت محلي (بدون إنترنت)" });
            cmbVoice.SelectedIndex = 0; grid.Controls.Add(cmbVoice, 5, 1);

            lblDynamic = MakeLbl("رابط البث المباشر:"); grid.Controls.Add(lblDynamic, 0, 2);
            var holder = new Panel { Dock = DockStyle.Fill };
            txtLiveUrl = new TextBox { Dock = DockStyle.Fill, Text = "http://" + Store.LocalIP + "/live_stream", RightToLeft = RightToLeft.No };
            txtLiveUrl.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SendCommand(); } };
            txtMsg = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "اكتب نص الإعلان هنا ثم اضغط Enter للإرسال الفوري...", Visible = false };
            txtMsg.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SendCommand(); } };

            filePanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Visible = false };
            var btnPick = UIHelper.MakeBtn("اختيار ملف (صورة/فيديو/صوت)...", Color.FromArgb(71, 85, 105), Point.Empty, new Size(210, 30));
            lblFile = new Label { Text = "لم يتم اختيار ملف", AutoSize = true, ForeColor = Color.Gray, Margin = new Padding(10, 6, 10, 0) };
            btnPick.Click += (s, e) => { using var ofd = new OpenFileDialog { Filter = "Media|*.jpg;*.jpeg;*.png;*.mp4;*.mp3;*.wav" }; if (ofd.ShowDialog() == DialogResult.OK) { selectedFile = ofd.FileName; lblFile.Text = Path.GetFileName(selectedFile); } };
            filePanel.Controls.AddRange(new Control[] { btnPick, lblFile });
            holder.Controls.AddRange(new Control[] { txtLiveUrl, txtMsg, filePanel });
            grid.Controls.Add(holder, 1, 2); grid.SetColumnSpan(holder, 4);

            var btnSend = UIHelper.MakeBtn("🚀 تنفيذ الإرسال الآن", emerald, Point.Empty, new Size(190, 36));
            btnSend.Dock = DockStyle.Fill; btnSend.Click += (s, e) => SendCommand(); grid.Controls.Add(btnSend, 5, 2);

            cmbMode.SelectedIndex = 2; cardSend.Controls.Add(grid); mainBox.Controls.Add(cardSend, 0, 1);

            var cardList = new ModernCard { Dock = DockStyle.Fill };
            lvRooms = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, CheckBoxes = true, GridLines = true, BorderStyle = BorderStyle.None, BackColor = Color.White, Font = new Font("Segoe UI", 10f), RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
            lvRooms.Columns.Add("الرقم", 80); lvRooms.Columns.Add("اسم الفصل / الشاشة", 230); lvRooms.Columns.Add("عنوان IP", 150); lvRooms.Columns.Add("حالة الاتصال", 145); lvRooms.Columns.Add("الوضع الحالي", 145); lvRooms.Columns.Add("آخر مرسل", 190);
            cardList.Controls.Add(lvRooms); mainBox.Controls.Add(cardList, 0, 2);

            Controls.Add(mainBox); Controls.Add(topBar); Controls.Add(sideBar); RefreshList();
            var timer = new System.Windows.Forms.Timer { Interval = 2000 }; timer.Tick += (s, e) => RefreshList(); timer.Start();
        }

        private void UpdateModeUI()
        {
            int idx = cmbMode.SelectedIndex;
            txtLiveUrl.Visible = (idx == 0); filePanel.Visible = (idx == 1); txtMsg.Visible = (idx == 2);
            lblVoice.Visible = (idx == 2); cmbVoice.Visible = (idx == 2);
            lblDynamic.Text = idx switch { 0 => "رابط البث المباشر:", 1 => "ملف العرض:", 2 => "نص الإعلان:", _ => "" };
            if (idx == 2) txtMsg.Focus();
        }

        private Label MakeLbl(string txt) => new Label { Text = txt, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };

        [STAThread]
        static void Main() { Store.Init(); WebServer.Start(); ApplicationConfiguration.Initialize(); Application.Run(new MainForm()); }
    }
}
