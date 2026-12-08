using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public class CamerasDialog : Form
    {
        private ListView lvCams;
        private ComboBox cmbFilter, cmbProjs;
        private Label lblStatus;
        private System.Windows.Forms.Timer timer;

        public CamerasDialog()
        {
            Text = "إدارة كاميرات المدرسة (EZVIZ / Hikvision / Dahua) والربط الذكي";
            Size = new Size(980, 600);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            RightToLeft = RightToLeft.Yes; RightToLeftLayout = true;
            Font = new Font("Segoe UI", 10f);
            BackColor = UIHelper.SlateBg;

            var top = UIHelper.MakeHeader("📹  نظام إدارة كاميرات الفصول والساحات (59 كاميرا — مربوطة بالماك أدرس)");

            var bar = new Panel { Location = new Point(16, 66), Size = new Size(932, 46), BackColor = Color.White };
            cmbFilter = new ComboBox { Location = new Point(710, 9), Width = 205, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbFilter.Items.AddRange(new object[] { "جميع الكاميرات (59)", "كاميرات الفصول والمعامل فقط", "كاميرات الساحات والممرات فقط" });
            cmbFilter.SelectedIndex = 0;
            cmbFilter.SelectedIndexChanged += (s, e) => LoadList(rebuild: true);

            lblStatus = new Label { Text = "● الفحص الشبكي التلقائي نشط", Location = new Point(210, 12), AutoSize = true, ForeColor = UIHelper.Emerald, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
            var btnScan = UIHelper.MakeBtn("🔍 فحص الكاميرات الآن", UIHelper.DarkTeal, new Point(12, 6), new Size(180, 34));
            btnScan.Click += async (s, e) =>
            {
                btnScan.Enabled = false; lblStatus.Text = "⏳ جاري فحص اتصال جميع الكاميرات...";
                await EzvizControl.ScanAllCamerasAsync();
                LoadList(rebuild: false);
                lblStatus.Text = "● اكتمل الفحص بنجاح"; btnScan.Enabled = true;
            };
            bar.Controls.AddRange(new Control[] { btnScan, lblStatus, cmbFilter });

            lvCams = new ListView
            {
                Location = new Point(16, 122), Size = new Size(932, 345), View = View.Details,
                FullRowSelect = true, GridLines = true, BackColor = Color.White,
                RightToLeft = RightToLeft.Yes, RightToLeftLayout = true
            };
            lvCams.Columns.Add("الموقع / الفصل", 205);
            lvCams.Columns.Add("الرقم التسلسلي", 145);
            lvCams.Columns.Add("الماك أدرس الثابت", 155);
            lvCams.Columns.Add("عنوان IP", 115);
            lvCams.Columns.Add("رمز التحقق", 95);
            lvCams.Columns.Add("الحالة والربط الذكي", 200);

            var btnRename = UIHelper.MakeBtn("✏ تعديل الاسم/الرمز", Color.FromArgb(20, 83, 92), new Point(798, 482), new Size(150, 40));
            btnRename.Click += (s, e) => EditSelected();

            cmbProjs = new ComboBox { Location = new Point(548, 488), Width = 235, DropDownStyle = ComboBoxStyle.DropDownList };
            RefreshProjectorsCombo();

            var btnLink = UIHelper.MakeBtn("🔗 ربط ببروجكتر الفصل", UIHelper.Emerald, new Point(378, 482), new Size(160, 40));
            btnLink.Click += (s, e) => LinkProjector();

            var btnTest = UIHelper.MakeBtn("⚡ اختبار تشغيل البروجكتر", Color.FromArgb(217, 119, 6), new Point(188, 482), new Size(180, 40));
            btnTest.Click += async (s, e) =>
            {
                if (lvCams.SelectedItems.Count > 0 && lvCams.SelectedItems[0].Tag is CameraDevice c)
                {
                    bool ok = await EzvizControl.TriggerMotionTestAsync(c);
                    MessageBox.Show(ok ? $"✅ تم إرسال إشارة تشغيل البروجكتر المرتبط بكاميرا ({c.name})!" : "⚠ يرجى ربط الكاميرا ببروجكتر متصل أولاً.");
                }
            };

            var btnUnlink = UIHelper.MakeBtn("❌ فك الربط", Color.FromArgb(185, 28, 28), new Point(16, 482), new Size(160, 40));
            btnUnlink.Click += (s, e) =>
            {
                if (lvCams.SelectedItems.Count > 0 && lvCams.SelectedItems[0].Tag is CameraDevice c)
                {
                    c.linked_proj_mac = ""; c.auto_power_proj = false;
                    c.status_text = c.is_online ? "🟢 متصلة ونشطة (RTSP/SDK)" : "🔴 غير متصلة بالشبكة";
                    Store.SaveCameras(); LoadList(rebuild: false);
                }
            };

            Controls.AddRange(new Control[] { btnUnlink, btnTest, btnLink, cmbProjs, btnRename, lvCams, bar, top });
            LoadList(rebuild: true);

            timer = new System.Windows.Forms.Timer { Interval = 4000 };
            timer.Tick += (s, e) => LoadList(rebuild: false);
            timer.Start();
            FormClosing += (s, e) => timer.Stop();
        }

        private void RefreshProjectorsCombo()
        {
            cmbProjs.Items.Clear();
            cmbProjs.Items.Add("-- اختر بروجكتر الفصل للربط --");
            foreach (var p in Store.Projectors.Values.OrderBy(x => x.name))
                cmbProjs.Items.Add($"{p.name} [{p.mac_address}]");
            cmbProjs.SelectedIndex = 0;
        }

        private void LinkProjector()
        {
            if (lvCams.SelectedItems.Count == 0 || lvCams.SelectedItems[0].Tag is not CameraDevice c)
            { MessageBox.Show("حدد كاميرا الفصل أولاً."); return; }
            if (cmbProjs.SelectedIndex <= 0)
            { MessageBox.Show("اختر بروجكتر من القائمة المجاورة."); return; }

            var proj = Store.Projectors.Values.OrderBy(x => x.name).ElementAtOrDefault(cmbProjs.SelectedIndex - 1);
            if (proj != null)
            {
                c.linked_proj_mac = proj.mac_address;
                c.auto_power_proj = true;
                c.status_text = c.is_online ? "🟢 متصلة (مرتبطة بأتمتة البروجكتر)" : "🔴 غير متصلة (مرتبطة ببروجكتر)";
                Store.SaveCameras(); LoadList(rebuild: false);
            }
        }

        private void EditSelected()
        {
            if (lvCams.SelectedItems.Count == 0 || lvCams.SelectedItems[0].Tag is not CameraDevice c) return;
            using var dlg = new Form { Text = "تعديل بيانات الكاميرا", Size = new Size(400, 230), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, RightToLeft = RightToLeft.Yes, RightToLeftLayout = true, BackColor = UIHelper.SlateBg };
            var txtN = new TextBox { Text = c.name, Location = new Point(20, 30), Width = 340 };
            var txtP = new TextBox { Text = c.password, Location = new Point(20, 75), Width = 340, PlaceholderText = "رمز التحقق (Verification Code)" };
            var btn = UIHelper.MakeBtn("✔ حفظ التعديلات", UIHelper.Emerald, new Point(20, 125), new Size(340, 38));
            btn.Click += (s, e) => { dlg.DialogResult = DialogResult.OK; dlg.Close(); };
            dlg.Controls.AddRange(new Control[] { btn, txtP, txtN });
            if (dlg.ShowDialog() == DialogResult.OK && !string.IsNullOrWhiteSpace(txtN.Text))
            {
                c.name = txtN.Text.Trim(); c.password = txtP.Text.Trim();
                Store.SaveCameras(); LoadList(rebuild: false);
            }
        }

        private bool IsClassroom(string name)
        {
            return name.Contains("-") || name.Contains("معمل") || name.Contains("المكتبة") || name.Contains("قاعة") || name.Contains("library");
        }

        private void LoadList(bool rebuild)
        {
            var list = Store.Cameras.Values.AsEnumerable();
            if (cmbFilter.SelectedIndex == 1) list = list.Where(c => IsClassroom(c.name));
            else if (cmbFilter.SelectedIndex == 2) list = list.Where(c => !IsClassroom(c.name));
            var ordered = list.OrderBy(x => x.name).ToList();

            if (!rebuild && lvCams.Items.Count == ordered.Count)
            {
                for (int i = 0; i < ordered.Count; i++)
                {
                    var c = ordered[i];
                    var item = lvCams.Items[i];
                    item.Tag = c;
                    string macTxt = c.mac_address.StartsWith("SN_") ? "بانتظار الاكتشاف" : c.mac_address;
                    string passTxt = string.IsNullOrEmpty(c.password) ? "---" : c.password;
                    if (item.Text != c.name) item.Text = c.name;
                    if (item.SubItems[1].Text != c.serial_number) item.SubItems[1].Text = c.serial_number;
                    if (item.SubItems[2].Text != macTxt) item.SubItems[2].Text = macTxt;
                    if (item.SubItems[3].Text != c.ip_address) item.SubItems[3].Text = c.ip_address;
                    if (item.SubItems[4].Text != passTxt) item.SubItems[4].Text = passTxt;
                    if (item.SubItems[5].Text != c.status_text) item.SubItems[5].Text = c.status_text;
                    Color targetColor = c.is_online ? UIHelper.Emerald : Color.FromArgb(100, 116, 139);
                    if (item.ForeColor != targetColor) item.ForeColor = targetColor;
                }
                return;
            }

            lvCams.BeginUpdate(); lvCams.Items.Clear();
            foreach (var c in ordered)
            {
                var item = new ListViewItem(c.name) { Tag = c };
                item.SubItems.Add(c.serial_number);
                item.SubItems.Add(c.mac_address.StartsWith("SN_") ? "بانتظار الاكتشاف" : c.mac_address);
                item.SubItems.Add(c.ip_address);
                item.SubItems.Add(string.IsNullOrEmpty(c.password) ? "---" : c.password);
                item.SubItems.Add(c.status_text);
                item.ForeColor = c.is_online ? UIHelper.Emerald : Color.FromArgb(100, 116, 139);
                lvCams.Items.Add(item);
            }
            lvCams.EndUpdate();
        }
    }
}
