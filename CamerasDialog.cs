using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public partial class CamerasDialog : Form
    {
        private ListView lvCams;
        private ComboBox cmbFilter, cmbProjs;
        private Label lblStatus;
        private System.Windows.Forms.Timer timer;

        public CamerasDialog()
        {
            Text = "إدارة كاميرات وأجهزة تسجيل المدرسة (EZVIZ / Hikvision / Dahua)";
            Size = new Size(1000, 600);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            RightToLeft = RightToLeft.Yes; RightToLeftLayout = true;
            Font = new Font("Segoe UI", 10f);
            BackColor = UIHelper.SlateBg;

            var top = UIHelper.MakeHeader("📹  نظام إدارة كاميرات الفصول وأجهزة التسجيل (مربوطة بالماك أدرس)");

            var bar = new Panel { Location = new Point(16, 66), Size = new Size(952, 46), BackColor = Color.White };
            cmbFilter = new ComboBox { Location = new Point(725, 9), Width = 215, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbFilter.Items.AddRange(new object[] { "جميع الكاميرات والمسجلات", "كاميرات الفصول والمعامل فقط", "المسجلات والساحات والممرات" });
            cmbFilter.SelectedIndex = 0;
            cmbFilter.SelectedIndexChanged += (s, e) => LoadList(rebuild: true);

            lblStatus = new Label { Text = "● الفحص الشبكي التلقائي نشط", Location = new Point(350, 12), AutoSize = true, ForeColor = UIHelper.Emerald, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };

            var btnSyncPresets = UIHelper.MakeBtn("📥 دمج المسجلات", Color.FromArgb(71, 85, 105), new Point(195, 6), new Size(135, 34));
            btnSyncPresets.Click += (s, e) =>
            {
                EzvizPresets.LoadInitialCameras();
                Store.SaveCameras();
                LoadList(rebuild: true);
                lblStatus.Text = "✅ تم تحديث قائمة المسجلات والكاميرات";
            };

            var btnScan = UIHelper.MakeBtn("🔍 فحص الشبكة الآن", UIHelper.DarkTeal, new Point(12, 6), new Size(175, 34));
            btnScan.Click += async (s, e) =>
            {
                btnScan.Enabled = false; lblStatus.Text = "⏳ جاري فحص اتصال جميع الكاميرات...";
                await EzvizControl.ScanAllCamerasAsync();
                LoadList(rebuild: false);
                lblStatus.Text = "● اكتمل الفحص بنجاح"; btnScan.Enabled = true;
            };
            bar.Controls.AddRange(new Control[] { btnScan, btnSyncPresets, lblStatus, cmbFilter });

            lvCams = new ListView
            {
                Location = new Point(16, 122), Size = new Size(952, 345), View = View.Details,
                FullRowSelect = true, GridLines = true, BackColor = Color.White,
                RightToLeft = RightToLeft.Yes, RightToLeftLayout = true
            };
            lvCams.Columns.Add("الموقع / الفصل / المسجل", 225);
            lvCams.Columns.Add("الرقم التسلسلي", 145);
            lvCams.Columns.Add("الماك أدرس الثابت", 155);
            lvCams.Columns.Add("عنوان IP", 115);
            lvCams.Columns.Add("رمز التحقق", 95);
            lvCams.Columns.Add("الحالة والربط الذكي", 200);

            var btnRename = UIHelper.MakeBtn("✏ تعديل الاسم/الرمز", Color.FromArgb(20, 83, 92), new Point(818, 482), new Size(150, 40));
            btnRename.Click += (s, e) => EditSelected();

            cmbProjs = new ComboBox { Location = new Point(588, 488), Width = 220, DropDownStyle = ComboBoxStyle.DropDownList };
            RefreshProjectorsCombo();

            var btnLink = UIHelper.MakeBtn("🔗 ربط ببروجكتر", UIHelper.Emerald, new Point(448, 482), new Size(130, 40));
            btnLink.Click += (s, e) => LinkProjector();

            var btnTest = UIHelper.MakeBtn("⚡ اختبار البروجكتر", Color.FromArgb(217, 119, 6), new Point(288, 482), new Size(150, 40));
            btnTest.Click += async (s, e) =>
            {
                if (lvCams.SelectedItems.Count > 0 && lvCams.SelectedItems[0].Tag is CameraDevice c)
                {
                    bool ok = await EzvizControl.TriggerMotionTestAsync(c);
                    MessageBox.Show(ok ? $"✅ تم إرسال إشارة تشغيل البروجكتر المرتبط بـ ({c.name})!" : "⚠ يرجى ربط الكاميرا ببروجكتر متصل أولاً.");
                }
            };

            var btnUnlink = UIHelper.MakeBtn("🔓 فك الربط", Color.FromArgb(100, 116, 139), new Point(158, 482), new Size(120, 40));
            btnUnlink.Click += (s, e) =>
            {
                if (lvCams.SelectedItems.Count > 0 && lvCams.SelectedItems[0].Tag is CameraDevice c)
                {
                    c.linked_proj_mac = ""; c.auto_power_proj = false;
                    c.status_text = c.is_online ? "🟢 متصلة ونشطة (RTSP/SDK)" : "🔴 غير متصلة بالشبكة";
                    Store.SaveCameras(); LoadList(rebuild: false);
                }
            };

            var btnDelete = UIHelper.MakeBtn("🗑 حذف المحدد", Color.FromArgb(185, 28, 28), new Point(16, 482), new Size(132, 40));
            btnDelete.Click += (s, e) => DeleteSelected();

            Controls.AddRange(new Control[] { btnDelete, btnUnlink, btnTest, btnLink, cmbProjs, btnRename, lvCams, bar, top });
            LoadList(rebuild: true);

            timer = new System.Windows.Forms.Timer { Interval = 4000 };
            timer.Tick += (s, e) => LoadList(rebuild: false);
            timer.Start();
            FormClosing += (s, e) => timer.Stop();
        }
    }
}
