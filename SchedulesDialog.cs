using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public class SchedulesDialog : Form
    {
        private ListView lvTasks;
        private TextBox txtTitle, txtTime, txtContent;
        private ComboBox cmbMode, cmbDur;

        public SchedulesDialog()
        {
            Text = "جدولة المهام والتنبيهات التلقائية";
            Size = new Size(760, 560);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            RightToLeft = RightToLeft.Yes; RightToLeftLayout = true;
            Font = new Font("Segoe UI", 10f);
            BackColor = UIHelper.SlateBg;

            var top = UIHelper.MakeHeader("⏰  جدولة المهام التلقائية (السلام الملكي، تنبيهات الصلاة، الحصص)");

            var addCard = new ModernCard { Location = new Point(16, 68), Size = new Size(712, 165) };
            txtTitle = new TextBox { Location = new Point(490, 36), Width = 200, PlaceholderText = "اسم المهمة (مثلاً: السلام الملكي)" };
            txtTime = new TextBox { Location = new Point(380, 36), Width = 95, Text = "06:45", RightToLeft = RightToLeft.No };

            cmbMode = new ComboBox { Location = new Point(185, 36), Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbMode.Items.AddRange(new object[] { "إعلان نصي + صوتي", "ملف صوتي أو فيديو", "رابط بث مباشر" });
            cmbMode.SelectedIndex = 0;

            cmbDur = new ComboBox { Location = new Point(18, 36), Width = 152, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbDur.Items.AddRange(new object[] { "30 ثانية", "دقيقة واحدة (60ث)", "دقيقتان (120ث)", "5 دقائق (300ث)" });
            cmbDur.SelectedIndex = 1;

            txtContent = new TextBox { Location = new Point(250, 82), Width = 440, PlaceholderText = "اكتب نص الإعلان أو رابط البث..." };
            var btnPick = UIHelper.MakeBtn("📁 ملف...", Color.FromArgb(71, 85, 105), new Point(155, 80), new Size(85, 32));
            btnPick.Click += (s, e) =>
            {
                using var ofd = new OpenFileDialog { Filter = "Media|*.mp3;*.wav;*.mp4;*.jpg;*.png" };
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    string dest = "sched_" + DateTimeOffset.UtcNow.ToUnixTimeSeconds() + Path.GetExtension(ofd.FileName);
                    File.Copy(ofd.FileName, Path.Combine(Store.UploadsDir, dest), true);
                    txtContent.Text = "uploads/" + dest;
                    cmbMode.SelectedIndex = 1;
                }
            };

            var btnAdd = UIHelper.MakeBtn("➕ إضافة للجدول", UIHelper.Emerald, new Point(18, 80), new Size(128, 32));
            btnAdd.Click += (s, e) => AddTask();

            addCard.Controls.AddRange(new Control[] {
                new Label { Text = "اسم المهمة:", Location = new Point(595, 12), AutoSize = true }, txtTitle,
                new Label { Text = "الوقت (24س):", Location = new Point(385, 12), AutoSize = true }, txtTime,
                new Label { Text = "النوع:", Location = new Point(315, 12), AutoSize = true }, cmbMode,
                new Label { Text = "المدة:", Location = new Point(120, 12), AutoSize = true }, cmbDur,
                txtContent, btnPick, btnAdd
            });

            lvTasks = new ListView
            {
                Location = new Point(16, 245), Size = new Size(712, 210), View = View.Details,
                FullRowSelect = true, GridLines = true, CheckBoxes = true, BackColor = Color.White,
                RightToLeft = RightToLeft.Yes, RightToLeftLayout = true
            };
            lvTasks.Columns.Add("مفعّلة", 65);
            lvTasks.Columns.Add("الوقت", 85);
            lvTasks.Columns.Add("اسم المهمة", 190);
            lvTasks.Columns.Add("النوع", 125);
            lvTasks.Columns.Add("المحتوى", 230);
            lvTasks.ItemChecked += (s, e) =>
            {
                if (e.Item.Tag is ScheduledTask t) { t.enabled = e.Item.Checked; TaskSchedulerEngine.Save(); }
            };

            var btnDel = UIHelper.MakeBtn("🗑 حذف المهمة المحددة", Color.FromArgb(185, 28, 28), new Point(16, 468), new Size(210, 38));
            btnDel.Click += (s, e) =>
            {
                if (lvTasks.SelectedItems.Count > 0 && lvTasks.SelectedItems[0].Tag is ScheduledTask t)
                {
                    TaskSchedulerEngine.Tasks.Remove(t);
                    TaskSchedulerEngine.Save();
                    LoadTasks();
                }
            };

            Controls.AddRange(new Control[] { btnDel, lvTasks, addCard, top });
            LoadTasks();
        }

        private void AddTask()
        {
            if (string.IsNullOrWhiteSpace(txtTitle.Text) || string.IsNullOrWhiteSpace(txtContent.Text))
            {
                MessageBox.Show("يرجى إدخال اسم المهمة ومحتواها."); return;
            }
            if (!TimeSpan.TryParse(txtTime.Text.Trim(), out var ts))
            {
                MessageBox.Show("صيغة الوقت غير صحيحة؛ اكتبها مثل 06:45 أو 12:15"); return;
            }
            string mode = cmbMode.SelectedIndex switch { 1 => "media", 2 => "live", _ => "text" };
            int dur = cmbDur.SelectedIndex switch { 0 => 30, 1 => 60, 2 => 120, _ => 300 };

            TaskSchedulerEngine.Tasks.Add(new ScheduledTask
            {
                title = txtTitle.Text.Trim(),
                time_hhmm = ts.ToString(@"hh\:mm"),
                mode = mode,
                content = txtContent.Text.Trim(),
                duration = dur,
                enabled = true
            });
            TaskSchedulerEngine.Save();
            txtTitle.Clear(); txtContent.Clear();
            LoadTasks();
        }

        private void LoadTasks()
        {
            lvTasks.Items.Clear();
            foreach (var t in TaskSchedulerEngine.Tasks)
            {
                string mAr = t.mode switch { "media" => "ملف وسائط", "live" => "بث مباشر", _ => "إعلان صوتي" };
                var lvi = new ListViewItem("") { Checked = t.enabled, Tag = t };
                lvi.SubItems.Add(t.time_hhmm);
                lvi.SubItems.Add(t.title);
                lvi.SubItems.Add(mAr);
                lvi.SubItems.Add(t.content);
                lvTasks.Items.Add(lvi);
            }
        }
    }
}
