using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public partial class MainForm : Form
    {
        private const string AppVersion = "v4.2";
        private ListView lvRooms;
        private TextBox txtLiveUrl, txtMsg;
        private ComboBox cmbTarget, cmbMode;
        private Label lblFile, lblStats, lblDynamic;
        private FlowLayoutPanel filePanel;
        private string selectedFile = "";

        public MainForm()
        {
            Text = $"نظام البث والعرض المدرسي الذكي ({AppVersion})";
            Size = new Size(1060, 720);
            MinimumSize = new Size(920, 620);
            StartPosition = FormStartPosition.CenterScreen;
            RightToLeft = RightToLeft.Yes;
            RightToLeftLayout = true;
            Font = new Font("Segoe UI", 10f);
            BackColor = Color.FromArgb(243, 246, 250);
            if (File.Exists("app.ico")) Icon = new Icon("app.ico");

            var topBar = new TableLayoutPanel { Dock = DockStyle.Top, Height = 68, ColumnCount = 3, BackColor = Color.FromArgb(15, 23, 42), Padding = new Padding(18, 8, 18, 8) };
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var titleStack = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            titleStack.Controls.Add(new Label { Text = $"نظام البث والعرض المدرسي الذكي  ({AppVersion})", AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI", 13f, FontStyle.Bold) });
            lblStats = new Label { Text = "السيرفر: http://" + Store.LocalIP, AutoSize = true, ForeColor = Color.FromArgb(56, 189, 248), Font = new Font("Segoe UI", 9.5f) };
            titleStack.Controls.Add(lblStats);

            var btnUsers = UIHelper.MakeBtn("👥 إدارة المستخدمين", Color.FromArgb(14, 165, 233), Point.Empty, new Size(175, 38));
            btnUsers.Margin = new Padding(8, 6, 0, 0);
            btnUsers.Click += (s, e) => { using var dlg = new UsersDialog(); dlg.ShowDialog(); };

            var btnOpenAdd = UIHelper.MakeBtn("+ إضافة شاشة جديدة", Color.FromArgb(16, 185, 129), Point.Empty, new Size(185, 38));
            btnOpenAdd.Margin = new Padding(0, 6, 0, 0);
            btnOpenAdd.Click += (s, e) => { using var dlg = new AddScreenDialog(Store.Rooms.Keys.DefaultIfEmpty(0).Max() + 1); if (dlg.ShowDialog() == DialogResult.OK) RefreshList(); };
            topBar.Controls.Add(titleStack, 0, 0); topBar.Controls.Add(btnUsers, 1, 0); topBar.Controls.Add(btnOpenAdd, 2, 0);

            var mainBox = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Padding = new Padding(18, 14, 18, 14) };
            mainBox.RowStyles.Add(new RowStyle(SizeType.Absolute, 165f));
            mainBox.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            mainBox.RowStyles.Add(new RowStyle(SizeType.Absolute, 48f));

            var cardSend = new ModernCard { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12) };
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 4 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130f)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110f)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            for (int i = 0; i < 3; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));

            var lblSec = new Label { Text = "مركز البث المباشر وإرسال المحتوى", AutoSize = true, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold) };
            grid.Controls.Add(lblSec, 0, 0); grid.SetColumnSpan(lblSec, 4);

            grid.Controls.Add(MakeLbl("الشاشة المستهدفة:"), 0, 1);
            cmbTarget = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            grid.Controls.Add(cmbTarget, 1, 1);

            grid.Controls.Add(MakeLbl("نوع العرض:"), 2, 1);
            cmbMode = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbMode.Items.AddRange(new object[] { "بث مباشر (يوتيوب أو محلي)", "ملف صورة أو فيديو أو صوت (MP4/MP3)", "إعلان نصي + نطق صوتي عاجل", "إنهاء العرض (شاشة الساعة الهادئة)" });
            cmbMode.SelectedIndexChanged += (s, e) => UpdateModeUI();
            grid.Controls.Add(cmbMode, 3, 1);

            lblDynamic = MakeLbl("رابط البث المباشر:");
            grid.Controls.Add(lblDynamic, 0, 2);

            var inputHolder = new Panel { Dock = DockStyle.Fill };
            txtLiveUrl = new TextBox { Dock = DockStyle.Fill, Text = "http://" + Store.LocalIP + "/live_stream", RightToLeft = RightToLeft.No };
            txtMsg = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "اكتب نص التنبيه الذي سيظهر ويُقرأ صوتياً في الفصول...", Visible = false };
            filePanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Visible = false };
            var btnPick = UIHelper.MakeBtn("اختيار صورة / فيديو / صوت...", Color.FromArgb(71, 85, 105), Point.Empty, new Size(200, 30));
            lblFile = new Label { Text = "لم يتم اختيار ملف", AutoSize = true, ForeColor = Color.Gray, Margin = new Padding(10, 6, 10, 0) };
            btnPick.Click += (s, e) => { using var ofd = new OpenFileDialog { Filter = "Media|*.jpg;*.jpeg;*.png;*.mp4;*.mp3;*.wav" }; if (ofd.ShowDialog() == DialogResult.OK) { selectedFile = ofd.FileName; lblFile.Text = Path.GetFileName(selectedFile); } };
            filePanel.Controls.AddRange(new Control[] { btnPick, lblFile });

            inputHolder.Controls.AddRange(new Control[] { txtLiveUrl, txtMsg, filePanel });
            grid.Controls.Add(inputHolder, 1, 2); grid.SetColumnSpan(inputHolder, 2);

            var btnSend = UIHelper.MakeBtn("تنفيذ الإرسال الآن", Color.FromArgb(37, 99, 235), Point.Empty, new Size(190, 34));
            btnSend.Dock = DockStyle.Fill; btnSend.Click += (s, e) => SendCommand();
            grid.Controls.Add(btnSend, 3, 2);

            cmbMode.SelectedIndex = 0;
            cardSend.Controls.Add(grid); mainBox.Controls.Add(cardSend, 0, 0);

            var cardList = new ModernCard { Dock = DockStyle.Fill };
            lvRooms = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, CheckBoxes = true, GridLines = true, BorderStyle = BorderStyle.None, BackColor = Color.White, Font = new Font("Segoe UI", 10f), RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
            lvRooms.Columns.Add("الرقم", 80); lvRooms.Columns.Add("اسم الفصل / الشاشة", 230); lvRooms.Columns.Add("عنوان IP", 150); lvRooms.Columns.Add("حالة الاتصال", 140); lvRooms.Columns.Add("الوضع الحالي", 150); lvRooms.Columns.Add("آخر مرسل", 190);
            cardList.Controls.Add(lvRooms); mainBox.Controls.Add(cardList, 0, 1);

            var bottomBar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, 6, 0, 0) };
            var btnEdit = UIHelper.MakeBtn("✏ تعديل اسم الشاشة", Color.FromArgb(71, 85, 105), Point.Empty, new Size(190, 36));
            btnEdit.Click += (s, e) => RenameSelected();
            var btnDel = UIHelper.MakeBtn("🗑 حذف وفك ارتباط المحدد", Color.FromArgb(239, 68, 68), Point.Empty, new Size(235, 36));
            btnDel.Margin = new Padding(10, 0, 0, 0);
            btnDel.Click += (s, e) => DeleteChecked();
            bottomBar.Controls.AddRange(new Control[] { btnEdit, btnDel });
            mainBox.Controls.Add(bottomBar, 0, 2);

            Controls.Add(mainBox); Controls.Add(topBar);
            RefreshList();
            var timer = new System.Windows.Forms.Timer { Interval = 2000 };
            timer.Tick += (s, e) => RefreshList(); timer.Start();
        }

        private void UpdateModeUI()
        {
            int idx = cmbMode.SelectedIndex;
            txtLiveUrl.Visible = (idx == 0);
            filePanel.Visible = (idx == 1);
            txtMsg.Visible = (idx == 2);
            lblDynamic.Text = idx switch { 0 => "رابط البث المباشر:", 1 => "ملف العرض:", 2 => "نص الإعلان:", _ => "" };
        }

        private Label MakeLbl(string txt) => new Label { Text = txt, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };

        [STAThread]
        static void Main() { Store.Init(); WebServer.Start(); ApplicationConfiguration.Initialize(); Application.Run(new MainForm()); }
    }
}
