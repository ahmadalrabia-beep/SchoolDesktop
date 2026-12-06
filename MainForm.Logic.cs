using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public partial class MainForm : Form
    {
        private async Task ToggleLiveBroadcast(bool audioOnly)
        {
            if (WebcamStreamer.IsStreaming)
            {
                WebcamStreamer.Stop();
                btnCamLive.Text = "🎥  بث مباشر (كاميرا ومايك)"; btnCamLive.BackColor = Color.FromArgb(220, 38, 38);
                btnMicLive.Text = "🎙  إذاعة صوتية (مايك فقط)"; btnMicLive.BackColor = Color.FromArgb(217, 119, 6);
                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                ApplyToTarget("idle", "", "", 0, "غرفة التحكم", now);
                return;
            }

            if (Store.Rooms.IsEmpty) { MessageBox.Show("لا توجد شاشات مضافة للبث إليها."); return; }
            btnCamLive.Enabled = false; btnMicLive.Enabled = false;
            bool ok = await WebcamStreamer.StartAsync(Store.LocalIP, audioOnly);
            btnCamLive.Enabled = true; btnMicLive.Enabled = true;

            if (!ok) { MessageBox.Show("تعذر تشغيل الكاميرا أو المايكروفون! تأكد من توصيلهما."); return; }

            if (audioOnly) { btnMicLive.Text = "⏹  إيقاف الإذاعة الصوتية"; btnMicLive.BackColor = Color.Black; }
            else { btnCamLive.Text = "⏹  إيقاف البث المباشر"; btnCamLive.BackColor = Color.Black; }

            long ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            string streamUrl = $"http://{Store.LocalIP}:8090/live_stream";
            ApplyToTarget("live", streamUrl, "", 0, audioOnly ? "إذاعة حية (غرفة التحكم)" : "بث مباشر (غرفة التحكم)", ts);
        }

        private void ApplyToTarget(string mode, string content, string audio, int dur, string sender, long now)
        {
            if (cmbTarget.SelectedIndex == 0)
                foreach (var r in Store.Rooms.Values) { r.mode = mode; r.content = content; r.audio = audio; r.duration = dur; r.sender = sender; r.updated_at = now; }
            else if (cmbTarget.SelectedItem is string item && Store.Rooms.TryGetValue(int.Parse(item.Split('-').First().Trim()), out var r))
                { r.mode = mode; r.content = content; r.audio = audio; r.duration = dur; r.sender = sender; r.updated_at = now; }
            Store.Save(); RefreshList();
        }

        private void RenameSelected()
        {
            int targetId = -1;
            var checkedFirst = lvRooms.CheckedItems.Cast<ListViewItem>().FirstOrDefault();
            var selFirst = lvRooms.SelectedItems.Cast<ListViewItem>().FirstOrDefault();
            if (checkedFirst?.Tag is int cid) targetId = cid;
            else if (selFirst?.Tag is int sid) targetId = sid;
            if (targetId == -1 || !Store.Rooms.TryGetValue(targetId, out var room)) { MessageBox.Show("يرجى تحديد شاشة لتعديل اسمها."); return; }

            using var dlg = new Form { Text = "تعديل اسم الشاشة", Size = new Size(420, 215), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, RightToLeft = RightToLeft.Yes, RightToLeftLayout = true, Font = new Font("Segoe UI", 10f), BackColor = UIHelper.SlateBg };
            var top = UIHelper.MakeHeader("✏  تعديل اسم الفصل أو الشاشة");
            var txt = new TextBox { Text = room.name, Location = new Point(25, 76), Width = 355 };
            var btnOk = UIHelper.MakeBtn("✔ حفظ الاسم الجديد", UIHelper.Emerald, new Point(25, 120), new Size(355, 38));
            btnOk.Click += (s, e) => { dlg.DialogResult = DialogResult.OK; dlg.Close(); };
            dlg.Controls.AddRange(new Control[] { btnOk, txt, top }); dlg.AcceptButton = btnOk;

            if (dlg.ShowDialog() == DialogResult.OK && !string.IsNullOrWhiteSpace(txt.Text))
            { room.name = txt.Text.Trim(); room.updated_at = DateTimeOffset.UtcNow.ToUnixTimeSeconds(); Store.Save(); RefreshList(); }
        }

        private void DeleteChecked()
        {
            var ids = lvRooms.CheckedItems.Cast<ListViewItem>().Where(i => i.Tag is int).Select(i => (int)i.Tag).ToList();
            if (ids.Count == 0) ids = lvRooms.SelectedItems.Cast<ListViewItem>().Where(i => i.Tag is int).Select(i => (int)i.Tag).ToList();
            if (ids.Count == 0) { MessageBox.Show("يرجى وضع علامة صح أمام الشاشة المراد حذفها."); return; }

            if (MessageBox.Show($"هل تريد حذف وفك ارتباط ({ids.Count}) شاشة محددة؟", "تأكيد الحذف", MessageBoxButtons.YesNo) == DialogResult.Yes)
            {
                foreach (int id in ids)
                {
                    if (Store.Rooms.TryRemove(id, out var removed) && !string.IsNullOrEmpty(removed.device_ip))
                    {
                        string ip = removed.device_ip;
                        Task.Run(() => { try { using var tcp = new TcpClient(); if (tcp.ConnectAsync(ip, 8890).Wait(1500)) { byte[] msg = Encoding.UTF8.GetBytes("UNBIND\n"); tcp.GetStream().Write(msg, 0, msg.Length); } } catch { } });
                    }
                }
                Store.Save(); RefreshList();
            }
        }

        private async void SendCommand()
        {
            if (Store.Rooms.IsEmpty) return;
            string mode = cmbMode.SelectedIndex switch { 0 => "live", 1 => "media", 2 => "text", _ => "idle" };
            string content = ""; string audioPath = "";
            int dur = (mode == "text" || mode == "media") ? GetDurationSeconds() : 0;
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            btnSend.Enabled = false; btnSend.Text = "⏳ جاري التجهيز...";
            try
            {
                if (mode == "live") { var ex = await MediaExtractor.PrepareLinkAsync(txtLiveUrl.Text.Trim(), now); mode = ex.mode; content = ex.content; }
                else if (mode == "text") { content = txtMsg.Text.Trim(); if (string.IsNullOrEmpty(content)) return; audioPath = await VoiceGenerator.CreateSpeechAsync(content, now, cmbVoice.SelectedIndex); }
                else if (mode == "media" && File.Exists(selectedFile)) { string dest = now + Path.GetExtension(selectedFile); File.Copy(selectedFile, Path.Combine(Store.UploadsDir, dest), true); content = "uploads/" + dest; }
                ApplyToTarget(mode, content, audioPath, dur, "غرفة التحكم", now);
                if (mode == "text") txtMsg.Clear();
            }
            finally { btnSend.Enabled = true; btnSend.Text = "🚀 تنفيذ الإرسال الآن"; }
        }

        private void RefreshList()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var sorted = Store.Rooms.Values.OrderBy(r => r.id).ToList();
            int onlineCount = sorted.Count(r => (now - r.last_seen) < 35);
            lblTotalCount.Text = sorted.Count.ToString(); lblOnlineCount.Text = onlineCount.ToString(); lblOfflineCount.Text = (sorted.Count - onlineCount).ToString();
            lblStats.Text = $"السيرفر المركزي نشط: http://{Store.LocalIP}:8090   |   ثانوية دار الحكمة بالقطيف";

            int sel = cmbTarget.SelectedIndex;
            cmbTarget.Items.Clear(); cmbTarget.Items.Add("جميع الشاشات (" + sorted.Count + ")");
            foreach (var r in sorted) cmbTarget.Items.Add(r.id + " - " + r.name);
            cmbTarget.SelectedIndex = (sel >= 0 && sel < cmbTarget.Items.Count) ? sel : 0;

            var checkedIds = lvRooms.CheckedItems.Cast<ListViewItem>().Where(i => i.Tag is int).Select(i => (int)i.Tag).ToHashSet();
            lvRooms.BeginUpdate(); lvRooms.Items.Clear();
            foreach (var r in sorted)
            {
                bool on = (now - r.last_seen) < 35;
                var lvi = new ListViewItem(r.id.ToString()) { Tag = r.id, Checked = checkedIds.Contains(r.id) };
                lvi.SubItems.Add(r.name); lvi.SubItems.Add(string.IsNullOrEmpty(r.device_ip) ? "تلقائي" : r.device_ip);
                lvi.SubItems.Add(on ? "● متصل الآن" : "○ غير متصل"); lvi.SubItems.Add(r.mode); lvi.SubItems.Add(string.IsNullOrEmpty(r.sender) ? "غرفة التحكم" : r.sender);
                lvi.ForeColor = on ? UIHelper.Emerald : Color.FromArgb(185, 28, 28);
                lvRooms.Items.Add(lvi);
            }
            lvRooms.EndUpdate();
        }
    }
}
