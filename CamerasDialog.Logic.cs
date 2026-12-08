using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public partial class CamerasDialog : Form
    {
        private void RefreshProjectorsCombo()
        {
            cmbProjs.Items.Clear();
            cmbProjs.Items.Add("-- اختر بروجكتر للربط --");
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
            using var dlg = new Form { Text = "تعديل بيانات الكاميرا / المسجل", Size = new Size(400, 230), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, RightToLeft = RightToLeft.Yes, RightToLeftLayout = true, BackColor = UIHelper.SlateBg };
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

        private void DeleteSelected()
        {
            if (lvCams.SelectedItems.Count == 0 || lvCams.SelectedItems[0].Tag is not CameraDevice c)
            { MessageBox.Show("يرجى تحديد العنصر المراد حذفه أولاً."); return; }

            if (MessageBox.Show($"هل تريد حذف ({c.name} - {c.ip_address}) من القائمة؟", "تأكيد الحذف", MessageBoxButtons.YesNo) == DialogResult.Yes)
            {
                Store.Cameras.TryRemove(c.mac_address, out _);
                Store.SaveCameras();
                LoadList(rebuild: true);
            }
        }

        private bool IsClassroom(string name)
        {
            if (name.Contains("مسجل")) return false;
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
