using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public class MainForm : Form
    {
        private ListView lvRooms;
        private NumericUpDown numId;
        private TextBox txtName, txtIp, txtLiveUrl, txtMsg;
        private ComboBox cmbTarget, cmbMode;
        private Label lblFile, lblStats;
        private string selectedFile = "";

        public MainForm()
        {
            Text = "نظام البث والعرض المدرسي الذكي";
            Size = new Size(980, 680);
            StartPosition = FormStartPosition.CenterScreen;
            RightToLeft = RightToLeft.Yes;
            RightToLeftLayout = true;
            Font = new Font("Segoe UI", 10f);
            BackColor = Color.FromArgb(243, 246, 250);
            if (File.Exists("app.ico")) Icon = new Icon("app.ico");

            var topBar = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Color.FromArgb(15, 23, 42) };
            var lblTitle = new Label { Text = "  نظام البث والعرض المدرسي الذكي", Location = new Point(20, 10), AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI", 13f, FontStyle.Bold) };
            lblStats = new Label { Text = "  عنوان السيرفر: http://" + Store.LocalIP, Location = new Point(20, 38), AutoSize = true, ForeColor = Color.FromArgb(56, 189, 248), Font = new Font("Segoe UI", 9.5f) };
            topBar.Controls.AddRange(new Control[] { lblTitle, lblStats });
            Controls.Add(topBar);

            var cardAdd = new ModernCard { Location = new Point(20, 80), Size = new Size(920, 85) };
            cardAdd.Controls.Add(new Label { Text = "إضافة شاشة أو فصل جديد", Location = new Point(15, 10), AutoSize = true, Font = new Font("Segoe UI", 10f, FontStyle.Bold) });
            numId = new NumericUpDown { Location = new Point(15, 42), Width = 75, Minimum = 1, Maximum = 200, Value = 1 };
            txtName = new TextBox { Location = new Point(105, 42), Width = 260, PlaceholderText = "اسم الفصل (مثال: فصل 1-أ)" };
            txtIp = new TextBox { Location = new Point(380, 42), Width = 190, PlaceholderText = "IP الجهاز (اختياري)" };
            var btnAdd = UIHelper.MakeBtn("+ إضافة شاشة", Color.FromArgb(16, 185, 129), new Point(590, 40), new Size(150, 32));
            btnAdd.Click += (s, e) => AddRoom();
            var btnDel = UIHelper.MakeBtn("حذف المحدد", Color.FromArgb(239, 68, 68), new Point(750, 40), new Size(150, 32));
            btnDel.Click += (s, e) => DeleteSelected();
            cardAdd.Controls.AddRange(new Control[] { numId, txtName, txtIp, btnAdd, btnDel });
            Controls.Add(cardAdd);

            var cardSend = new ModernCard { Location = new Point(20, 180), Size = new Size(920, 185) };
            cardSend.Controls.Add(new Label { Text = "مركز البث المباشر وإرسال المحتوى", Location = new Point(15, 10), AutoSize = true, Font = new Font("Segoe UI", 10f, FontStyle.Bold) });
            cardSend.Controls.Add(new Label { Text = "الشاشة المستهدفة:", Location = new Point(15, 48), AutoSize = true });
            cmbTarget = new ComboBox { Location = new Point(145, 45), Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };
            cardSend.Controls.Add(new Label { Text = "نوع العرض:", Location = new Point(450, 48), AutoSize = true });
            cmbMode = new ComboBox { Location = new Point(540, 45), Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbMode.Items.AddRange(new object[] { "بث مباشر (صوت وصورة)", "ملف صورة أو فيديو MP4", "إعلان نصي عاجل", "إنهاء العرض (شاشة الساعة الهادئة)" });
            cmbMode.SelectedIndex = 0;

            cardSend.Controls.Add(new Label { Text = "رابط البث المباشر:", Location = new Point(15, 92), AutoSize = true });
            txtLiveUrl = new TextBox { Location = new Point(145, 89), Width = 360, Text = "http://" + Store.LocalIP + "/live_stream" };
            var btnPick = UIHelper.MakeBtn("اختيار صورة / فيديو...", Color.FromArgb(71, 85, 105), new Point(540, 87), new Size(165, 32));
            lblFile = new Label { Text = "لم يتم اختيار ملف", Location = new Point(715, 93), Width = 190, ForeColor = Color.Gray };
            btnPick.Click += (s, e) => { using var ofd = new OpenFileDialog { Filter = "Media|*.jpg;*.jpeg;*.png;*.mp4" }; if (ofd.ShowDialog() == DialogResult.OK) { selectedFile = ofd.FileName; lblFile.Text = Path.GetFileName(selectedFile); } };

            cardSend.Controls.Add(new Label { Text = "نص الإعلان العاجل:", Location = new Point(15, 136), AutoSize = true });
            txtMsg = new TextBox { Location = new Point(145, 133), Width = 560, PlaceholderText = "اكتب نص التنبيه الذي سيظهر بملء الشاشة..." };
            var btnSend = UIHelper.MakeBtn("تنفيذ الإرسال الآن", Color.FromArgb(37, 99, 235), new Point(720, 130), new Size(180, 36));
            btnSend.Click += (s, e) => SendCommand();
            cardSend.Controls.AddRange(new Control[] { cmbTarget, cmbMode, txtLiveUrl, btnPick, lblFile, txtMsg, btnSend });
            Controls.Add(cardSend);

            var cardList = new ModernCard { Location = new Point(20, 380), Size = new Size(920, 245) };
            lvRooms = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = false, BorderStyle = BorderStyle.None, BackColor = Color.White, Font = new Font("Segoe UI", 10f) };
            lvRooms.Columns.Add("الرقم", 80); lvRooms.Columns.Add("اسم الفصل / الشاشة", 270); lvRooms.Columns.Add("عنوان IP", 170); lvRooms.Columns.Add("حالة الاتصال", 150); lvRooms.Columns.Add("الوضع الحالي", 210);
            cardList.Controls.Add(lvRooms);
            Controls.Add(cardList);

            RefreshList();
            var timer = new System.Windows.Forms.Timer { Interval = 2000 };
            timer.Tick += (s, e) => RefreshList();
            timer.Start();
        }

        private void AddRoom()
        {
            int id = (int)numId.Value;
            if (string.IsNullOrWhiteSpace(txtName.Text)) return;
            Store.Rooms[id] = new Room { id = id, name = txtName.Text.Trim(), device_ip = txtIp.Text.Trim(), updated_at = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
            txtName.Clear(); txtIp.Clear();
            numId.Value = Store.Rooms.Keys.DefaultIfEmpty(0).Max() + 1;
            Store.Save(); RefreshList();
        }

        private void DeleteSelected()
        {
            if (lvRooms.SelectedItems.Count == 0) return;
            string raw = lvRooms.SelectedItems[0].Text.Replace("#", "").Trim();
            if (int.TryParse(raw, out int id)) { Store.Rooms.TryRemove(id, out _); Store.Save(); RefreshList(); }
        }

        private void SendCommand()
        {
            if (Store.Rooms.IsEmpty) return;
            string mode = cmbMode.SelectedIndex switch { 0 => "live", 1 => "media", 2 => "text", _ => "idle" };
            string content = "";
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (mode == "live") content = txtLiveUrl.Text.Trim();
            else if (mode == "text") content = txtMsg.Text.Trim();
            else if (mode == "media" && File.Exists(selectedFile))
            {
                string dest = now + Path.GetExtension(selectedFile);
                File.Copy(selectedFile, Path.Combine(Store.UploadsDir, dest), true);
                content = "uploads/" + dest;
            }
            if (cmbTarget.SelectedIndex == 0) foreach (var r in Store.Rooms.Values) { r.mode = mode; r.content = content; r.updated_at = now; }
            else if (cmbTarget.SelectedItem is string item && Store.Rooms.TryGetValue(int.Parse(item.Split('-')[0].Trim()), out var r)) { r.mode = mode; r.content = content; r.updated_at = now; }
            Store.Save(); RefreshList();
            MessageBox.Show("تم إرسال الأمر وتحديث الشاشات بنجاح!", "نظام البث المدرسي", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void RefreshList()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var sorted = Store.Rooms.Values.OrderBy(r => r.id).ToList();
            int onlineCount = sorted.Count(r => (now - r.last_seen) < 15);
            lblStats.Text = "  عنوان السيرفر: http://" + Store.LocalIP + "  |  المضافة: " + sorted.Count + "  |  المتصلة: " + onlineCount;

            int sel = cmbTarget.SelectedIndex;
            cmbTarget.Items.Clear();
            cmbTarget.Items.Add("جميع الشاشات (" + sorted.Count + ")");
            foreach (var r in sorted) cmbTarget.Items.Add(r.id + " - " + r.name);
            cmbTarget.SelectedIndex = (sel >= 0 && sel < cmbTarget.Items.Count) ? sel : 0;

            lvRooms.Items.Clear();
            foreach (var r in sorted)
            {
                bool on = (now - r.last_seen) < 15;
                var lvi = new ListViewItem("  #" + r.id);
                lvi.SubItems.Add(r.name); lvi.SubItems.Add(string.IsNullOrEmpty(r.device_ip) ? "تلقائي" : r.device_ip);
                lvi.SubItems.Add(on ? "● متصل الآن" : "○ غير متصل"); lvi.SubItems.Add(r.mode);
                lvi.ForeColor = on ? Color.FromArgb(22, 163, 74) : Color.FromArgb(100, 116, 139);
                lvRooms.Items.Add(lvi);
            }
        }

        [STAThread]
        static void Main()
        {
            Store.Init();
            WebServer.Start();
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
    }
}
