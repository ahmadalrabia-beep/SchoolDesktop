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
        private Label lblFile;
        private string selectedFile = "";

        public MainForm()
        {
            Text = $"نظام البث والعرض المدرسي - السيرفر: {Store.LocalIP}";
            Size = new Size(920, 620);
            StartPosition = FormStartPosition.CenterScreen;
            RightToLeft = RightToLeft.Yes;
            RightToLeftLayout = true;
            Font = new Font("Tahoma", 9.5f);
            BackColor = Color.FromArgb(241, 245, 249);

            var lblHeader = new Label { Text = $"  لوحة التحكم المركزية المستقلة  |  عنوان السيرفر للتطبيقات: http://{Store.LocalIP}", Dock = DockStyle.Top, Height = 45, BackColor = Color.FromArgb(15, 23, 42), ForeColor = Color.White, TextAlign = ContentAlignment.MiddleRight, Font = new Font("Tahoma", 11f, FontStyle.Bold) };
            Controls.Add(lblHeader);

            var grpAdd = new GroupBox { Text = "إضافة شاشة أو فصل جديد", Location = new Point(15, 55), Size = new Size(870, 75), BackColor = Color.White };
            numId = new NumericUpDown { Location = new Point(20, 30), Width = 70, Minimum = 1, Maximum = 100, Value = 1 };
            txtName = new TextBox { Location = new Point(105, 30), Width = 240, PlaceholderText = "اسم الفصل (مثال: فصل 1-أ)" };
            txtIp = new TextBox { Location = new Point(360, 30), Width = 180, PlaceholderText = "IP الجهاز (اختياري)" };
            var btnAdd = new Button { Text = "+ إضافة للقائمة", Location = new Point(560, 28), Size = new Size(140, 30), BackColor = Color.FromArgb(22, 163, 74), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnAdd.Click += (s, e) => AddRoom();
            var btnDel = new Button { Text = "حذف المحدد", Location = new Point(715, 28), Size = new Size(130, 30), BackColor = Color.FromArgb(220, 38, 38), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnDel.Click += (s, e) => DeleteSelected();
            grpAdd.Controls.AddRange(new Control[] { numId, txtName, txtIp, btnAdd, btnDel });
            Controls.Add(grpAdd);

            var grpSend = new GroupBox { Text = "إرسال بث مباشر أو محتوى للشاشات", Location = new Point(15, 140), Size = new Size(870, 175), BackColor = Color.White };
            grpSend.Controls.Add(new Label { Text = "الشاشة المستهدفة:", Location = new Point(20, 30), AutoSize = true });
            cmbTarget = new ComboBox { Location = new Point(140, 27), Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
            grpSend.Controls.Add(new Label { Text = "نوع العرض:", Location = new Point(420, 30), AutoSize = true });
            cmbMode = new ComboBox { Location = new Point(510, 27), Width = 330, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbMode.Items.AddRange(new object[] { "بث مباشر (صوت وصورة)", "ملف صورة أو فيديو MP4", "إعلان نصي عاجل", "إنهاء العرض (شاشة الساعة)" });
            cmbMode.SelectedIndex = 0;

            grpSend.Controls.Add(new Label { Text = "رابط البث:", Location = new Point(20, 70), AutoSize = true });
            txtLiveUrl = new TextBox { Location = new Point(140, 67), Width = 340, Text = $"http://{Store.LocalIP}/live_stream" };
            var btnPick = new Button { Text = "اختيار صورة/فيديو...", Location = new Point(510, 65), Size = new Size(150, 28) };
            lblFile = new Label { Text = "لم يتم اختيار ملف", Location = new Point(670, 70), Width = 180 };
            btnPick.Click += (s, e) => { using var ofd = new OpenFileDialog { Filter = "Media|*.jpg;*.jpeg;*.png;*.mp4" }; if (ofd.ShowDialog() == DialogResult.OK) { selectedFile = ofd.FileName; lblFile.Text = Path.GetFileName(selectedFile); } };

            grpSend.Controls.Add(new Label { Text = "نص الإعلان:", Location = new Point(20, 110), AutoSize = true });
            txtMsg = new TextBox { Location = new Point(140, 107), Width = 520, PlaceholderText = "اكتب نص التنبيه هنا..." };
            var btnSend = new Button { Text = "تنفيذ الإرسال الآن", Location = new Point(680, 103), Size = new Size(165, 36), BackColor = Color.FromArgb(37, 99, 235), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Tahoma", 9.5f, FontStyle.Bold) };
            btnSend.Click += (s, e) => SendCommand();
            grpSend.Controls.AddRange(new Control[] { cmbTarget, cmbMode, txtLiveUrl, btnPick, lblFile, txtMsg, btnSend });
            Controls.Add(grpSend);

            lvRooms = new ListView { Location = new Point(15, 325), Size = new Size(870, 240), View = View.Details, FullRowSelect = true, GridLines = true, BackColor = Color.White };
            lvRooms.Columns.Add("الرقم", 70); lvRooms.Columns.Add("اسم الفصل / الشاشة", 250); lvRooms.Columns.Add("عنوان IP", 160); lvRooms.Columns.Add("الحالة", 130); lvRooms.Columns.Add("الوضع الحالي", 240);
            Controls.Add(lvRooms);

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
            Store.Rooms.TryRemove(int.Parse(lvRooms.SelectedItems[0].Text), out _);
            Store.Save(); RefreshList();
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
            MessageBox.Show("تم إرسال الأمر وتحديث الشاشات بنجاح!", "تم", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void RefreshList()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var sorted = Store.Rooms.Values.OrderBy(r => r.id).ToList();
            int sel = cmbTarget.SelectedIndex;
            cmbTarget.Items.Clear();
            cmbTarget.Items.Add("جميع الشاشات (" + sorted.Count + ")");
            foreach (var r in sorted) cmbTarget.Items.Add(r.id + " - " + r.name);
            cmbTarget.SelectedIndex = (sel >= 0 && sel < cmbTarget.Items.Count) ? sel : 0;

            lvRooms.Items.Clear();
            foreach (var r in sorted)
            {
                bool on = (now - r.last_seen) < 15;
                var lvi = new ListViewItem(r.id.ToString());
                lvi.SubItems.Add(r.name); lvi.SubItems.Add(string.IsNullOrEmpty(r.device_ip) ? "تلقائي" : r.device_ip);
                lvi.SubItems.Add(on ? "متصل الآن" : "غير متصل"); lvi.SubItems.Add(r.mode);
                lvi.ForeColor = on ? Color.DarkGreen : Color.DimGray;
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
