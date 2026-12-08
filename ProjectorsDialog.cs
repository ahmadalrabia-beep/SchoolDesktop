using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public class ProjectorsDialog : Form
    {
        private ListView lvProjs;
        private Label lblScanStatus;
        private System.Windows.Forms.Timer refreshTimer;

        public ProjectorsDialog()
        {
            Text = "إدارة والتحكم الشبكي ببروجكترات إبسون (ESC/VP.net)";
            Size = new Size(920, 560);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            RightToLeft = RightToLeft.Yes; RightToLeftLayout = true;
            Font = new Font("Segoe UI", 10f);
            BackColor = UIHelper.SlateBg;

            var top = UIHelper.MakeHeader("📽  وحدة التحكم المركزية ببروجكترات إبسون (اكتشاف تلقائي وربط بالماك أدرس)");

            var bar = new Panel { Location = new Point(16, 66), Size = new Size(872, 46), BackColor = Color.White };
            lblScanStatus = new Label { Text = "● الفحص التلقائي نشط في الخلفية (المنفذ 3629)", Location = new Point(470, 12), AutoSize = true, ForeColor = UIHelper.Emerald, Font = new Font("Segoe UI", 10f, FontStyle.Bold) };
            var btnScanNow = UIHelper.MakeBtn("🔍 فحص الشبكة الآن", UIHelper.DarkTeal, new Point(12, 6), new Size(165, 34));
            btnScanNow.Click += async (s, e) =>
            {
                btnScanNow.Enabled = false; lblScanStatus.Text = "⏳ جاري مسح شبكة المدرسة بحثاً عن البروجكترات...";
                await EpsonControl.ScanAndPollAllAsync();
                LoadList();
                lblScanStatus.Text = "● اكتمل الفحص بنجاح"; btnScanNow.Enabled = true;
            };
            bar.Controls.AddRange(new Control[] { btnScanNow, lblScanStatus });

            lvProjs = new ListView
            {
                Location = new Point(16, 122), Size = new Size(872, 315), View = View.Details,
                FullRowSelect = true, GridLines = true, BackColor = Color.White,
                RightToLeft = RightToLeft.Yes, RightToLeftLayout = true
            };
            lvProjs.Columns.Add("اسم الفصل / البروجكتر", 230);
            lvProjs.Columns.Add("الماك أدرس الثابت (MAC)", 175);
            lvProjs.Columns.Add("عنوان IP الحالي", 135);
            lvProjs.Columns.Add("الحالة الحية والمصدر", 310);

            var btnRename = UIHelper.MakeBtn("✏ تعديل الاسم", Color.FromArgb(20, 83, 92), new Point(748, 452), new Size(140, 40));
            btnRename.Click += (s, e) => RenameProjector();

            var btnOn = UIHelper.MakeBtn("⚡ تشغيل", UIHelper.Emerald, new Point(628, 452), new Size(110, 40));
            btnOn.Click += async (s, e) => await SendSelectedCmd("PWR ON", "تم إرسال أمر التشغيل");

            var btnOff = UIHelper.MakeBtn("💤 إطفاء (سبات)", Color.FromArgb(185, 28, 28), new Point(488, 452), new Size(130, 40));
            btnOff.Click += async (s, e) => await SendSelectedCmd("PWR OFF", "تم إرسال أمر الإطفاء لحماية العدسة");

            var btnBox = UIHelper.MakeBtn("📺 تحويل للبوكس (HDMI)", Color.FromArgb(15, 118, 110), new Point(308, 452), new Size(170, 40));
            btnBox.Click += async (s, e) => await SendSelectedCmd("SOURCE 30", "تم التحويل لمنفذ البوكس HDMI");

            var btnTeacher = UIHelper.MakeBtn("💻 تحويل للمعلم (USB)", Color.FromArgb(217, 119, 6), new Point(128, 452), new Size(170, 40));
            btnTeacher.Click += async (s, e) => await SendSelectedCmd("SOURCE 51", "تم التحويل لمنفذ المعلم USB");

            var btnDel = UIHelper.MakeBtn("🗑 حذف", Color.FromArgb(100, 116, 139), new Point(16, 452), new Size(102, 40));
            btnDel.Click += (s, e) =>
            {
                if (lvProjs.SelectedItems.Count > 0 && lvProjs.SelectedItems[0].Tag is ProjectorDevice p)
                {
                    Store.Projectors.TryRemove(p.mac_address, out _);
                    Store.SaveProjectors(); LoadList();
                }
            };

            Controls.AddRange(new Control[] { btnDel, btnTeacher, btnBox, btnOff, btnOn, btnRename, lvProjs, bar, top });
            LoadList();

            refreshTimer = new System.Windows.Forms.Timer { Interval = 3000 };
            refreshTimer.Tick += (s, e) => LoadList();
            refreshTimer.Start();
            FormClosing += (s, e) => refreshTimer.Stop();
        }

        private async Task SendSelectedCmd(string cmd, string okMsg)
        {
            if (lvProjs.SelectedItems.Count == 0 || lvProjs.SelectedItems[0].Tag is not ProjectorDevice p)
            {
                MessageBox.Show("يرجى تحديد بروجكتر من القائمة أولاً."); return;
            }
            lblScanStatus.Text = $"⏳ جاري إرسال الأمر إلى {p.name}...";
            string res = await EpsonControl.SendCommandAsync(p.ip_address, cmd);
            await EpsonControl.ScanAndPollAllAsync();
            LoadList();
            lblScanStatus.Text = string.IsNullOrEmpty(res) ? $"⚠ تعذر الوصول إلى {p.name}" : $"✅ {okMsg} ({p.name})";
        }

        private void RenameProjector()
        {
            if (lvProjs.SelectedItems.Count == 0 || lvProjs.SelectedItems[0].Tag is not ProjectorDevice p)
            {
                MessageBox.Show("يرجى تحديد بروجكتر لتعديل اسمه."); return;
            }
            using var dlg = new Form { Text = "تعديل اسم البروجكتر", Size = new Size(400, 200), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, RightToLeft = RightToLeft.Yes, RightToLeftLayout = true, BackColor = UIHelper.SlateBg };
            var txt = new TextBox { Text = p.name, Location = new Point(20, 30), Width = 340 };
            var btn = UIHelper.MakeBtn("✔ حفظ الاسم بالماك أدرس", UIHelper.Emerald, new Point(20, 80), new Size(340, 38));
            btn.Click += (s, e) => { dlg.DialogResult = DialogResult.OK; dlg.Close(); };
            dlg.Controls.AddRange(new Control[] { btn, txt }); dlg.AcceptButton = btn;

            if (dlg.ShowDialog() == DialogResult.OK && !string.IsNullOrWhiteSpace(txt.Text))
            {
                p.name = txt.Text.Trim();
                Store.SaveProjectors(); LoadList();
            }
        }

        private void LoadList()
        {
            string selMac = lvProjs.SelectedItems.Count > 0 && lvProjs.SelectedItems[0].Tag is ProjectorDevice sp ? sp.mac_address : "";
            lvProjs.BeginUpdate(); lvProjs.Items.Clear();
            foreach (var p in Store.Projectors.Values.OrderBy(x => x.name))
            {
                var item = new ListViewItem(p.name) { Tag = p };
                item.SubItems.Add(p.mac_address);
                item.SubItems.Add(p.ip_address);
                item.SubItems.Add(p.status_text);
                item.ForeColor = p.power_state switch
                {
                    "box" or "on" => UIHelper.Emerald,
                    "teacher" => Color.FromArgb(180, 83, 9),
                    "standby" => Color.FromArgb(71, 85, 105),
                    _ => Color.FromArgb(185, 28, 28)
                };
                if (p.mac_address == selMac) item.Selected = true;
                lvProjs.Items.Add(item);
            }
            lvProjs.EndUpdate();
        }
    }
}
