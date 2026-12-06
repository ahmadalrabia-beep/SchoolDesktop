using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public partial class MainForm : Form
    {
        private ComboBox cmbDuration;
        private Panel durationPanel;
        private TableLayoutPanel sendGrid;
        private Panel inputHolder;

        private void BuildSendCard(TableLayoutPanel mainBox)
        {
            var cardSend = new ModernCard { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12) };
            sendGrid = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 6 };
            sendGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120f)); sendGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            sendGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95f)); sendGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
            sendGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 85f)); sendGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28f));
            for (int i = 0; i < 3; i++) sendGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));

            var lblSec = new Label { Text = "مركز البث المباشر وإرسال التنبيهات (يدعم يوتيوب، شورتس، تيك توك، إنستغرام ريلز بدون إعلانات)", AutoSize = true, ForeColor = UIHelper.DarkTeal, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold) };
            sendGrid.Controls.Add(lblSec, 0, 0); sendGrid.SetColumnSpan(lblSec, 6);
            sendGrid.Controls.Add(MakeLbl("الشاشة المستهدفة:"), 0, 1); cmbTarget = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList }; sendGrid.Controls.Add(cmbTarget, 1, 1);
            sendGrid.Controls.Add(MakeLbl("نوع العرض:"), 2, 1); cmbMode = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbMode.Items.AddRange(new object[] { "رابط فيديو / بث (يوتيوب، تيك توك، ريلز)", "ملف صورة أو فيديو أو صوت", "إعلان نصي + نطق صوتي", "إنهاء العرض (شاشة الساعة)" });
            cmbMode.SelectedIndexChanged += (s, e) => UpdateModeUI(); sendGrid.Controls.Add(cmbMode, 3, 1);

            lblVoice = MakeLbl("نوع الصوت:"); sendGrid.Controls.Add(lblVoice, 4, 1);
            cmbVoice = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbVoice.Items.AddRange(new object[] { "الصوت القياسي (طبيعي وواضح)", "الصوت المحلي (احتياطي بدون إنترنت)" });
            cmbVoice.SelectedIndex = 0; sendGrid.Controls.Add(cmbVoice, 5, 1);

            lblDynamic = MakeLbl("رابط الفيديو / البث:"); sendGrid.Controls.Add(lblDynamic, 0, 2);
            inputHolder = new Panel { Dock = DockStyle.Fill };

            livePanel = new Panel { Dock = DockStyle.Fill };
            txtLiveUrl = new TextBox { Dock = DockStyle.Fill, Text = "http://" + Store.LocalIP + "/live_stream", RightToLeft = RightToLeft.No };
            txtLiveUrl.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SendCommand(); } };
            var btnPaste = UIHelper.MakeBtn("📋 لصق", UIHelper.DarkTeal, Point.Empty, new Size(85, 30));
            btnPaste.Dock = DockStyle.Left;
            btnPaste.Click += (s, e) => { if (Clipboard.ContainsText()) { txtLiveUrl.Text = Clipboard.GetText().Trim(); txtLiveUrl.Focus(); } };
            livePanel.Controls.Add(txtLiveUrl); livePanel.Controls.Add(btnPaste);

            txtMsg = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "اكتب نص الإعلان هنا ثم اضغط Enter للإرسال الفوري...", Visible = false };
            txtMsg.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SendCommand(); } };

            filePanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Visible = false };
            var btnPick = UIHelper.MakeBtn("اختيار ملف (صورة/فيديو/صوت)...", Color.FromArgb(71, 85, 105), Point.Empty, new Size(210, 30));
            lblFile = new Label { Text = "لم يتم اختيار ملف", AutoSize = true, ForeColor = Color.Gray, Margin = new Padding(10, 6, 10, 0) };
            btnPick.Click += (s, e) => { using var ofd = new OpenFileDialog { Filter = "Media|*.jpg;*.jpeg;*.png;*.mp4;*.mp3;*.wav" }; if (ofd.ShowDialog() == DialogResult.OK) { selectedFile = ofd.FileName; lblFile.Text = Path.GetFileName(selectedFile); } };
            filePanel.Controls.AddRange(new Control[] { btnPick, lblFile });
            inputHolder.Controls.AddRange(new Control[] { livePanel, txtMsg, filePanel });
            sendGrid.Controls.Add(inputHolder, 1, 2); sendGrid.SetColumnSpan(inputHolder, 4);

            durationPanel = new Panel { Dock = DockStyle.Fill, Visible = false, Padding = new Padding(6, 0, 0, 0) };
            var lblDur = new Label { Text = "مدة العرض:", Dock = DockStyle.Left, Width = 78, TextAlign = ContentAlignment.MiddleLeft };
            cmbDuration = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbDuration.Items.AddRange(new object[] { "30 ثانية", "دقيقة واحدة (60 ثانية)", "دقيقتان (120 ثانية)", "5 دقائق (300 ثانية)", "مفتوح (بدون مؤقت)" });
            cmbDuration.SelectedIndex = 1;
            durationPanel.Controls.Add(cmbDuration); durationPanel.Controls.Add(lblDur);
            sendGrid.Controls.Add(durationPanel, 3, 2); sendGrid.SetColumnSpan(durationPanel, 2);

            btnSend = UIHelper.MakeBtn("🚀 تنفيذ الإرسال الآن", UIHelper.Emerald, Point.Empty, new Size(190, 36));
            btnSend.Dock = DockStyle.Fill; btnSend.Click += (s, e) => SendCommand(); sendGrid.Controls.Add(btnSend, 5, 2);

            cmbMode.SelectedIndex = 0; cardSend.Controls.Add(sendGrid); mainBox.Controls.Add(cardSend, 0, 1);
        }

        private int GetDurationSeconds() => cmbDuration.SelectedIndex switch { 0 => 30, 1 => 60, 2 => 120, 3 => 300, _ => 0 };

        private void BuildRoomsList(TableLayoutPanel mainBox)
        {
            var cardList = new ModernCard { Dock = DockStyle.Fill };
            lvRooms = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, CheckBoxes = true, GridLines = true, BorderStyle = BorderStyle.None, BackColor = Color.White, Font = new Font("Segoe UI", 10f), RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
            lvRooms.Columns.Add("الرقم", 80); lvRooms.Columns.Add("اسم الفصل / الشاشة", 230); lvRooms.Columns.Add("عنوان IP", 150); lvRooms.Columns.Add("حالة الاتصال", 145); lvRooms.Columns.Add("الوضع الحالي", 145); lvRooms.Columns.Add("آخر مرسل", 190);
            cardList.Controls.Add(lvRooms); mainBox.Controls.Add(cardList, 0, 2);
        }

        private void UpdateModeUI()
        {
            int idx = cmbMode.SelectedIndex;
            bool showDur = (idx == 1 || idx == 2);
            livePanel.Visible = (idx == 0); filePanel.Visible = (idx == 1); txtMsg.Visible = (idx == 2);
            lblVoice.Visible = (idx == 2); cmbVoice.Visible = (idx == 2);
            durationPanel.Visible = showDur;
            sendGrid.SetColumnSpan(inputHolder, showDur ? 2 : 4);
            lblDynamic.Text = idx switch { 0 => "رابط الفيديو / البث:", 1 => "ملف العرض:", 2 => "نص الإعلان:", _ => "" };
            if (idx == 2) txtMsg.Focus();
        }

        private Label MakeLbl(string txt) => new Label { Text = txt, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    }
}
