using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public partial class MainForm : Form
    {
        private const string AppVersion = "v8.1";
        private ListView lvRooms, lvAdmins;
        private TextBox txtLiveUrl, txtMsg;
        private ComboBox cmbTarget, cmbMode, cmbVoice;
        private Label lblFile, lblStats, lblDynamic, lblVoice, lblTotalCount, lblOnlineCount, lblOfflineCount;
        private FlowLayoutPanel filePanel;
        private Panel livePanel;
        private Button btnSend, btnCamLive, btnMicLive;
        private NotifyIcon trayIcon;
        private bool allowExit = false;
        private string selectedFile = "";

        public MainForm()
        {
            Text = $"نظام البث المدرسي الذكي — ثانوية دار الحكمة ({AppVersion})";
            Size = new Size(1180, 780); MinimumSize = new Size(980, 660); StartPosition = FormStartPosition.CenterScreen;
            RightToLeft = RightToLeft.Yes; RightToLeftLayout = true; Font = new Font("Segoe UI", 10f); BackColor = UIHelper.SlateBg;
            if (File.Exists("app.ico")) Icon = new Icon("app.ico");

            SetupTrayIcon();

            var sideBar = new Panel { Dock = DockStyle.Left, Width = 240, BackColor = UIHelper.DarkTeal, Padding = new Padding(14, 12, 14, 12) };
            var lblBrand = new Label { Text = "البث المدرسي الذكي\nثانوية دار الحكمة", Dock = DockStyle.Top, Height = 55, ForeColor = Color.White, Font = new Font("Segoe UI", 13f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter };

            var btnEmergency = UIHelper.MakeSideBtn("🚨  تنبيه طوارئ عاجل", Color.FromArgb(185, 28, 28));
            btnEmergency.Click += async (s, e) =>
            {
                if (MessageBox.Show("هل تريد إرسال تنبيه طوارئ فوري لجميع الفصول الآن؟", "تأكيد الطوارئ", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                {
                    long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    string msg = "🚨 تنبيه طوارئ عاجل من إدارة المدرسة — يرجى اتباع تعليمات الأمن والسلامة فوراً";
                    string aud = await VoiceGenerator.CreateSpeechAsync(msg, now, 1);
                    foreach (var r in Store.Rooms.Values) { r.mode = "emergency"; r.content = msg; r.audio = aud; r.duration = 0; r.sender = "🚨 طوارئ الإدارة"; r.updated_at = now; }
                    Store.Save(); RefreshList();
                    _ = EpsonControl.SwitchAllForAnnouncementAsync(0);
                }
            };

            btnCamLive = UIHelper.MakeSideBtn("🎥  استوديو البث المباشر", Color.FromArgb(220, 38, 38));
            btnCamLive.Click += (s, e) => OpenLiveStudio(false);
            btnMicLive = UIHelper.MakeSideBtn("🎙  إذاعة صوتية حية", Color.FromArgb(217, 119, 6));
            btnMicLive.Click += (s, e) => OpenLiveStudio(true);

            var btnProjectors = UIHelper.MakeSideBtn("📽  بروجكترات إبسون (شبكي)", Color.FromArgb(2, 132, 199));
            btnProjectors.Click += (s, e) => { using var dlg = new ProjectorsDialog(); dlg.ShowDialog(); };
            var btnCameras = UIHelper.MakeSideBtn("📹  كاميرات المدرسة (59)", Color.FromArgb(3, 105, 161));
            btnCameras.Click += (s, e) => { using var dlg = new CamerasDialog(); dlg.ShowDialog(); };
            var btnSched = UIHelper.MakeSideBtn("⏰  جدولة المهام التلقائية", Color.FromArgb(15, 118, 110));
            btnSched.Click += (s, e) => { using var dlg = new SchedulesDialog(); dlg.ShowDialog(); };
            var btnAdd = UIHelper.MakeSideBtn("➕  إضافة شاشة جديدة", UIHelper.Emerald);
            btnAdd.Click += (s, e) => { using var dlg = new AddScreenDialog(Store.Rooms.Keys.DefaultIfEmpty(0).Max() + 1); if (dlg.ShowDialog() == DialogResult.OK) RefreshList(); };
            var btnUsers = UIHelper.MakeSideBtn("👥  إدارة المستخدمين", Color.FromArgb(20, 83, 92));
            btnUsers.Click += (s, e) => { using var dlg = new UsersDialog(); dlg.ShowDialog(); };
            var btnEdit = UIHelper.MakeSideBtn("✏  تعديل اسم الشاشة", Color.FromArgb(20, 83, 92));
            btnEdit.Click += (s, e) => RenameSelected();
            var btnDel = UIHelper.MakeSideBtn("🗑  حذف وفك ارتباط", Color.FromArgb(127, 29, 29));
            btnDel.Click += (s, e) => DeleteChecked();

            var lblVer = new Label { Text = $"الإصدار {AppVersion} | المنفذ 8090", Dock = DockStyle.Bottom, Height = 28, ForeColor = Color.LightGray, Font = new Font("Segoe UI", 9f), TextAlign = ContentAlignment.MiddleCenter };
            sideBar.Controls.AddRange(new Control[] { lblVer, btnDel, btnEdit, btnUsers, btnAdd, btnSched, btnCameras, btnProjectors, btnMicLive, btnCamLive, btnEmergency, lblBrand });

            var topBar = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Color.White, Padding = new Padding(20, 10, 20, 10) };
            lblStats = new Label { Text = $"السيرفر نشط: http://{Store.LocalIP}:8090", Dock = DockStyle.Fill, ForeColor = UIHelper.DarkTeal, Font = new Font("Segoe UI", 11f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
            topBar.Controls.Add(lblStats);

            var mainBox = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Padding = new Padding(18, 12, 18, 12) };
            mainBox.RowStyles.Add(new RowStyle(SizeType.Absolute, 82f)); mainBox.RowStyles.Add(new RowStyle(SizeType.Absolute, 175f)); mainBox.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var statsRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, 0, 0, 8) };
            for (int i = 0; i < 3; i++) statsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
            statsRow.Controls.Add(UIHelper.MakeStatCard("إجمالي الشاشات المضافة", "🖥", out lblTotalCount, UIHelper.DarkTeal), 0, 0);
            statsRow.Controls.Add(UIHelper.MakeStatCard("الشاشات المتصلة الآن", "✅", out lblOnlineCount, UIHelper.Emerald), 1, 0);
            statsRow.Controls.Add(UIHelper.MakeStatCard("الشاشات غير المتصلة", "⚠", out lblOfflineCount, Color.FromArgb(220, 38, 38)), 2, 0);
            mainBox.Controls.Add(statsRow, 0, 0);

            BuildSendCard(mainBox); BuildRoomsList(mainBox);
            Controls.Add(mainBox); Controls.Add(topBar); Controls.Add(sideBar); RefreshList();

            FormClosing += (s, e) =>
            {
                if (!allowExit && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true; Hide();
                    trayIcon.ShowBalloonTip(2500, "السيرفر يعمل في الخلفية", "تم تصغير السيرفر بجانب الساعة لضمان استمرار اتصال الفصول.", ToolTipIcon.Info);
                }
                else
                {
                    WebcamStreamer.StopPreview(); WebcamStreamer.StopLive();
                    trayIcon.Visible = false; trayIcon.Dispose();
                }
            };

            var timer = new System.Windows.Forms.Timer { Interval = 2000 }; timer.Tick += (s, e) => RefreshList(); timer.Start();
        }

        private void SetupTrayIcon()
        {
            var menu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
            menu.Items.Add("🖥  فتح لوحة تحكم السيرفر", null, (s, e) => { Show(); WindowState = FormWindowState.Normal; Activate(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("❌  إغلاق السيرفر نهائياً", null, (s, e) => { allowExit = true; Application.Exit(); });

            trayIcon = new NotifyIcon { Icon = Icon ?? SystemIcons.Application, Text = "السيرفر المركزي للبث المدرسي", ContextMenuStrip = menu, Visible = true };
            trayIcon.DoubleClick += (s, e) => { Show(); WindowState = FormWindowState.Normal; Activate(); };
        }

        [STAThread]
        static void Main()
        {
            Store.Init();
            TaskSchedulerEngine.Init();
            EpsonControl.StartBackgroundScanner();
            EzvizControl.StartBackgroundScanner();
            WebServer.Start();
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
    }
}

