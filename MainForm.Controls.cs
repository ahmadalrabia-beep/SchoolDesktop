using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public partial class MainForm : Form
    {
        private Panel durPanel, holder;
        private ComboBox cmbDur, cmbRepeat;
        private Label lblDurTitle;
        private TableLayoutPanel grid;
        private string[] selectedFiles = Array.Empty<string>();

        private void BuildSendCard(TableLayoutPanel mainBox)
        {
            var cardSend = new ModernCard { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 10) };
            grid = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 6 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 85f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28f));
            for (int i = 0; i < 3; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));

            var lblSec = new Label { Text = "مركز البث وإرسال التنبيهات للفصول (اضغط Enter للإرسال الفوري)", AutoSize = true, ForeColor = UIHelper.DarkTeal, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold) };
            grid.Controls.Add(lblSec, 0, 0); grid.SetColumnSpan(lblSec, 6);

            grid.Controls.Add(MakeLbl("الشاشة المستهدفة:"), 0, 1);
            cmbTarget = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList }; grid.Controls.Add(cmbTarget, 1, 1);

            grid.Controls.Add(MakeLbl("نوع العرض:"), 2, 1);
            cmbMode = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbMode.Items.AddRange(new object[]
            {
                "رابط فيديو / بث (يوتيوب، تيك توك، ريلز)",
                "صورة / ألبوم صور / فيديو / صوت",
                "إعلان نصي + نطق صوتي",
                "إعلان نصي فقط + نغمة تنبيه",
                "إنهاء العرض (شاشة الساعة)",
                "📲 تحديث تطبيق البوكس عن بُعد (APK)"
            });
            cmbMode.SelectedIndexChanged += (s, e) => UpdateModeUI(); grid.Controls.Add(cmbMode, 3, 1);

            lblVoice = MakeLbl("نوع الصوت:"); grid.Controls.Add(lblVoice, 4, 1);
            cmbVoice = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbVoice.Items.AddRange(new object[] { "الصوت الطبيعي (القياسي)" });
            cmbVoice.SelectedIndex = 0; grid.Controls.Add(cmbVoice, 5, 1);

            lblDynamic = MakeLbl("رابط الفيديو / البث:"); grid.Controls.Add(lblDynamic, 0, 2);
            holder = new Panel { Dock = DockStyle.Fill };

            livePanel = new Panel { Dock = DockStyle.Fill };
            txtLiveUrl = new TextBox { Dock = DockStyle.Fill, RightToLeft = RightToLeft.No, PlaceholderText = "ألصق رابط الفيديو هنا..." };
            txtLiveUrl.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SendCommand(); } };
            var btnPaste = UIHelper.MakeBtn("📋 لصق", UIHelper.DarkTeal, Point.Empty, new Size(85, 30)); btnPaste.Dock = DockStyle.Left;
            btnPaste.Click += (s, e) => { if (Clipboard.ContainsText()) { txtLiveUrl.Clear(); txtLiveUrl.Text = Clipboard.GetText().Trim(); txtLiveUrl.Focus(); } };
            livePanel.Controls.Add(txtLiveUrl); livePanel.Controls.Add(btnPaste);

            txtMsg = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "اكتب نص الإعلان هنا ثم اضغط Enter للإرسال...", Visible = false };
            txtMsg.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SendCommand(); } };

            filePanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Visible = false };
            var btnPick = UIHelper.MakeBtn("اختيار ملف / صور...", Color.FromArgb(71, 85, 105), Point.Empty, new Size(165, 30));
            lblFile = new Label { Text = "لم يتم اختيار ملف (يمكنك تحديد عدة صور للألبوم)", AutoSize = true, ForeColor = Color.Gray, Margin = new Padding(10, 6, 10, 0) };
            btnPick.Click += (s, e) =>
            {
                bool isApkMode = (cmbMode.SelectedIndex == 5);
                using var ofd = new OpenFileDialog
                {
                    Multiselect = !isApkMode,
                    Filter = isApkMode ? "Android APK|*.apk" : "Media & Images|*.jpg;*.jpeg;*.png;*.mp4;*.mp3;*.wav"
                };
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    selectedFiles = ofd.FileNames;
                    selectedFile = ofd.FileName;
                    lblFile.Text = selectedFiles.Length > 1 ? $"تم تحديد ألبوم من ({selectedFiles.Length}) صور" : Path.GetFileName(selectedFile);
                    UpdateMediaDurationUI();
                }
            };
            filePanel.Controls.AddRange(new Control[] { btnPick, lblFile });

            holder.Controls.AddRange(new Control[] { livePanel, txtMsg, filePanel });
            grid.Controls.Add(holder, 1, 2); grid.SetColumnSpan(holder, 4);

            durPanel = new Panel { Dock = DockStyle.Fill, Visible = false, Padding = new Padding(6, 0, 0, 0) };
            cmbDur = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbDur.Items.AddRange(new object[] { "30 ثانية", "دقيقة واحدة (60 ثانية)", "دقيقتان (120 ثانية)", "5 دقائق (300 ثانية)", "مفتوح (بدون مؤقت)" });
            cmbDur.SelectedIndex = 1;

            cmbRepeat = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Visible = false };
            cmbRepeat.Items.AddRange(new object[] { "مرة واحدة (بحسب طول المقطع)", "تكرار مرتين (2)", "تكرار 3 مرات (3)", "تكرار 5 مرات (5)" });
            cmbRepeat.SelectedIndex = 0;

            lblDurTitle = new Label { Text = "مدة العرض:", Dock = DockStyle.Left, Width = 82, TextAlign = ContentAlignment.MiddleLeft };
            durPanel.Controls.Add(cmbDur);
            durPanel.Controls.Add(cmbRepeat);
            durPanel.Controls.Add(lblDurTitle);
            grid.Controls.Add(durPanel, 3, 2); grid.SetColumnSpan(durPanel, 2);

            btnSend = UIHelper.MakeBtn("🚀 تنفيذ الإرسال الآن", UIHelper.Emerald, Point.Empty, new Size(190, 36));
            btnSend.Dock = DockStyle.Fill; btnSend.Click += (s, e) => SendCommand(); grid.Controls.Add(btnSend, 5, 2);

            cmbMode.SelectedIndex = 2;
            cardSend.Controls.Add(grid); mainBox.Controls.Add(cardSend, 0, 1);
        }

        private void UpdateMediaDurationUI()
        {
            bool isSingleVideoOrAudio = selectedFiles.Length == 1 &&
                (selectedFile.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ||
                 selectedFile.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) ||
                 selectedFile.EndsWith(".wav", StringComparison.OrdinalIgnoreCase));

            if (cmbMode.SelectedIndex == 1 && isSingleVideoOrAudio)
            {
                lblDurTitle.Text = "التكرار:";
                cmbDur.Visible = false;
                cmbRepeat.Visible = true;
            }
            else
            {
                lblDurTitle.Text = "مدة العرض:";
                cmbRepeat.Visible = false;
                cmbDur.Visible = true;
            }
        }

        private void UpdateModeUI()
        {
            int idx = cmbMode.SelectedIndex;
            bool showDur = (idx == 1 || idx == 2 || idx == 3);
            livePanel.Visible = (idx == 0);
            filePanel.Visible = (idx == 1 || idx == 5);
            txtMsg.Visible = (idx == 2 || idx == 3);
            lblVoice.Visible = (idx == 2);
            cmbVoice.Visible = (idx == 2);
            durPanel.Visible = showDur;
            grid.SetColumnSpan(holder, showDur ? 2 : 4);
            lblDynamic.Text = idx switch
            {
                0 => "رابط الفيديو / البث:",
                1 => "ملف / ألبوم:",
                2 or 3 => "نص الإعلان:",
                5 => "ملف التحديث (APK):",
                _ => ""
            };
            if (idx == 1) UpdateMediaDurationUI();
            else { lblDurTitle.Text = "مدة العرض:"; cmbRepeat.Visible = false; cmbDur.Visible = true; }
            if (idx == 0) { txtLiveUrl.Clear(); txtLiveUrl.Focus(); }
            if (idx == 2 || idx == 3) txtMsg.Focus();
        }

        private int GetDurationSeconds() => cmbDur.SelectedIndex switch { 0 => 30, 1 => 60, 2 => 120, 3 => 300, _ => 0 };
        private int GetRepeatCount() => cmbRepeat.SelectedIndex switch { 1 => 2, 2 => 3, 3 => 5, _ => 1 };

        private void BuildRoomsList(TableLayoutPanel mainBox)
        {
            var splitTables = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Margin = new Padding(0) };
            splitTables.RowStyles.Add(new RowStyle(SizeType.Percent, 58f));
            splitTables.RowStyles.Add(new RowStyle(SizeType.Percent, 42f));

            var cardRooms = new ModernCard { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8), Padding = new Padding(12, 8, 12, 8) };
            var lblRoomsHdr = new Label { Text = "🖥  شاشات الفصول الدراسية المرتبطة بالسيرفر:", Dock = DockStyle.Top, Height = 26, ForeColor = UIHelper.DarkTeal, Font = new Font("Segoe UI", 10f, FontStyle.Bold) };
            lvRooms = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, CheckBoxes = true, BorderStyle = BorderStyle.None, BackColor = Color.White, Font = new Font("Segoe UI", 9.5f), RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
            lvRooms.Columns.Add("الرقم", 60);
            lvRooms.Columns.Add("اسم الفصل / الشاشة", 195);
            lvRooms.Columns.Add("عنوان الجهاز (IP / MAC)", 215);
            lvRooms.Columns.Add("الإصدار", 85);
            lvRooms.Columns.Add("حالة الاتصال", 125);
            lvRooms.Columns.Add("الوضع الحالي", 160);
            lvRooms.Columns.Add("آخر مرسل", 140);
            cardRooms.Controls.Add(lvRooms); cardRooms.Controls.Add(lblRoomsHdr);
            splitTables.Controls.Add(cardRooms, 0, 0);

            var cardAdmins = new ModernCard { Dock = DockStyle.Fill, Padding = new Padding(12, 8, 12, 8) };
            var lblAdminsHdr = new Label { Text = "📱💻  الأجهزة الإدارية المتصلة بالسيرفر الآن (الحاسبات المكتبية والجوالات):", Dock = DockStyle.Top, Height = 26, ForeColor = UIHelper.DarkTeal, Font = new Font("Segoe UI", 10f, FontStyle.Bold) };
            lvAdmins = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, BorderStyle = BorderStyle.None, BackColor = Color.White, Font = new Font("Segoe UI", 9.5f), RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
            lvAdmins.Columns.Add("الموظف والصلاحية", 190); lvAdmins.Columns.Add("نوع الجهاز", 115); lvAdmins.Columns.Add("اسم الجهاز الفعلي", 160); lvAdmins.Columns.Add("عنوان IP", 115); lvAdmins.Columns.Add("الماك أدرس (MAC)", 150); lvAdmins.Columns.Add("حالة الاتصال", 130);
            cardAdmins.Controls.Add(lvAdmins); cardAdmins.Controls.Add(lblAdminsHdr);
            splitTables.Controls.Add(cardAdmins, 0, 1);

            mainBox.Controls.Add(splitTables, 0, 2);
        }

        private Label MakeLbl(string txt) => new Label { Text = txt, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    }
}


