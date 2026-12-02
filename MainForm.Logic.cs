using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public partial class MainForm : Form
    {
        private void DeleteChecked()
        {
            var ids = new List<int>();
            foreach (ListViewItem item in lvRooms.CheckedItems) if (item.Tag is int id) ids.Add(id);
            if (ids.Count == 0 && lvRooms.SelectedItems.Count > 0 && lvRooms.SelectedItems[0].Tag is int sel) ids.Add(sel);
            if (ids.Count == 0) { MessageBox.Show("يرجى وضع علامة صح أمام الشاشة المراد حذفها."); return; }
            if (MessageBox.Show($"هل تريد حذف ({ids.Count}) شاشة محددة؟", "تأكيد", MessageBoxButtons.YesNo) == DialogResult.Yes)
            {
                foreach (int id in ids) Store.Rooms.TryRemove(id, out _);
                Store.Save(); RefreshList();
            }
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
            lblStats.Text = "السيرفر: http://" + Store.LocalIP + "  |  الشاشات المضافة: " + sorted.Count + "  |  المتصلة: " + onlineCount;

            int sel = cmbTarget.SelectedIndex;
            if (cmbTarget.Items.Count != sorted.Count + 1)
            {
                cmbTarget.Items.Clear();
                cmbTarget.Items.Add("جميع الشاشات (" + sorted.Count + ")");
                foreach (var r in sorted) cmbTarget.Items.Add(r.id + " - " + r.name);
                cmbTarget.SelectedIndex = (sel >= 0 && sel < cmbTarget.Items.Count) ? sel : 0;
            }

            var checkedIds = new HashSet<int>();
            foreach (ListViewItem it in lvRooms.CheckedItems) if (it.Tag is int id) checkedIds.Add(id);

            lvRooms.BeginUpdate();
            lvRooms.Items.Clear();
            foreach (var r in sorted)
            {
                bool on = (now - r.last_seen) < 15;
                var lvi = new ListViewItem("#" + r.id) { Tag = r.id, Checked = checkedIds.Contains(r.id) };
                lvi.SubItems.Add(r.name);
                lvi.SubItems.Add(string.IsNullOrEmpty(r.device_ip) ? "تلقائي" : r.device_ip);
                lvi.SubItems.Add(on ? "● متصل الآن" : "○ غير متصل");
                lvi.SubItems.Add(r.mode);
                lvi.ForeColor = on ? Color.FromArgb(22, 163, 74) : Color.FromArgb(100, 116, 139);
                lvRooms.Items.Add(lvi);
            }
            lvRooms.EndUpdate();
        }
    }
}
