using System;
using System.Collections.Generic;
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
        private void OpenLiveStudio(bool startAsAudioOnly)
        {
            if (Store.Rooms.IsEmpty) { MessageBox.Show("يرجى إضافة شاشة واحدة على الأقل قبل بدء البث."); return; }

            using var studio = new LiveStudioDialog(startAsAudioOnly, (isLive, audioOnly) =>
            {
                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                if (isLive)
                {
                    string streamUrl = audioOnly ? $"http://{Store.LocalIP}:8090/live_stream#radio" : $"http://{Store.LocalIP}:8090/live_stream";
                    ApplyToTarget("live", streamUrl, "", 0, audioOnly ? "إذاعة حية (غرفة التحكم)" : "بث مباشر (غرفة التحكم)", now);
                }
                else
                {
                    ApplyToTarget("idle", "", "", 0, "غرفة التحكم", now);
                }
            });
            studio.ShowDialog();
        }

        private void ApplyToTarget(string mode, string content, string audio, int dur, string sender, long now)
        {
            if (cmbTarget.SelectedIndex == 0)
                foreach (var r in Store.Rooms.Values) { r.mode = mode; r.content = content; r.audio = audio; r.duration = dur; r.sender = sender; r.updated_at = now; }
            else if (cmbTarget.SelectedItem is string item && Store.Rooms.TryGetValue(int.Parse(item.Split('-').First().Trim()), out var r))
                { r.mode = mode; r.content = content; r.audio = audio; r.duration = dur; r.sender = sender; r.updated_at = now; }
            Store.Save(); RefreshList();
            if (mode != "idle" && mode != "error" && mode != "update_apk") _ = EpsonControl.SwitchAllForAnnouncementAsync(dur);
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

            if (WebcamStreamer.IsStreaming)
            {
                WebcamStreamer.StopPreview();
                WebcamStreamer.StopLive();
            }

            string mode = cmbMode.SelectedIndex switch
            {
                0 => "live",
                1 => "media",
                2 or 3 => "text",
                5 => "update_apk",
                _ => "idle"
            };
            string content = ""; string audioPath = "";
            int dur = (mode == "text" || (mode == "media" && cmbDur.Visible)) ? GetDurationSeconds() : 0;
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            btnSend.Enabled = false; btnSend.Text = "⏳ جاري التجهيز...";
            try
            {
                if (mode == "live")
                {
                    string rawUrl = txtLiveUrl.Text.Trim();
                    if (string.IsNullOrEmpty(rawUrl)) return;
                    var ex = await MediaExtractor.PrepareLinkAsync(rawUrl, now);
                    mode = ex.mode; content = ex.content;
                }
                else if (mode == "text")
                {
                    content = txtMsg.Text.Trim();
                    if (string.IsNullOrEmpty(content)) return;
                    audioPath = (cmbMode.SelectedIndex == 3) ? "chime" : await VoiceGenerator.CreateSpeechAsync(content, now, 0);
                }
                else if (mode == "media" && selectedFiles.Length > 0)
                {
                    if (selectedFiles.Length > 1)
                    {
                        var uploadedPaths = new List<string>();
                        int idx = 1;
                        foreach (var f in selectedFiles.Where(File.Exists))
                        {
                            string ext = Path.GetExtension(f);
                            if (ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) || ext.Equals(".png", StringComparison.OrdinalIgnoreCase))
                            {
                                string dest = $"{now}_{idx++}{ext}";
                                File.Copy(f, Path.Combine(Store.UploadsDir, dest), true);
                                uploadedPaths.Add("uploads/" + dest);
                            }
                        }
                        if (uploadedPaths.Count == 0) return;
                        content = string.Join("|", uploadedPaths);
                    }
                    else if (File.Exists(selectedFile))
                    {
                        string ext = Path.GetExtension(selectedFile);
                        string dest = now + ext;
                        File.Copy(selectedFile, Path.Combine(Store.UploadsDir, dest), true);
                        content = "uploads/" + dest;
                        if (ext.Equals(".mp4", StringComparison.OrdinalIgnoreCase) && GetRepeatCount() > 1)
                            content += $"#repeat={GetRepeatCount()}";
                    }
                }
                else if (mode == "update_apk" && File.Exists(selectedFile))
                {
                    string dest = now + Path.GetExtension(selectedFile);
                    File.Copy(selectedFile, Path.Combine(Store.UploadsDir, dest), true);
                    content = "uploads/" + dest;
                }
                ApplyToTarget(mode, content, audioPath, dur, "غرفة التحكم", now);
                if (mode == "text") txtMsg.Clear();
                if (mode == "live") txtLiveUrl.Clear();
            }
            finally { btnSend.Enabled = true; btnSend.Text = "🚀 تنفيذ الإرسال الآن"; }
        }

        private void RefreshList()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var sorted = Store.Rooms.Values.OrderBy(r => r.id).ToList();
            int onlineCount = sorted.Count(r => (now - r.last_seen) < 35);
            int activeProjs = Store.Projectors.Values.Count(p => p.power_state != "offline");
            lblTotalCount.Text = sorted.Count.ToString(); lblOnlineCount.Text = onlineCount.ToString(); lblOfflineCount.Text = (sorted.Count - onlineCount).ToString();
            lblStats.Text = $"السيرفر نشط: http://{Store.LocalIP}:8090   |   بروجكترات إبسون المتصلة: {activeProjs}   |   ثانوية دار الحكمة";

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
                string netInfo = string.IsNullOrEmpty(r.mac_address) ? r.device_ip : $"{r.device_ip} [{r.mac_address}]";
                string modeAr = r.mode switch
                {
                    "emergency" => "🚨 تنبيه طوارئ عاجل",
                    "update_apk" => "📲 جاري تحديث التطبيق...",
                    "error" => "⚠ تعذر تشغيل الرابط (عاد للساعة)",
                    "text" => r.audio == "chime" ? "🔔 إعلان نصي + نغمة" : "📢 إعلان نصي وصوتي",
                    "media" => r.content.Contains("|") ? "🖼 عرض ألبوم صور متتابع" : "🖼 عرض صورة / ملف",
                    "live" => (r.content.Contains("youtube.com") || r.content.Contains("youtu.be")) ? "▶️ تم الفتح عبر يوتيوب" : "📺 بث نظيف (بدون إعلانات)",
                    _ => "🕒 وضع الساعة (انتظار)"
                };
                lvi.SubItems.Add(r.name);
                lvi.SubItems.Add(string.IsNullOrEmpty(netInfo) ? "تلقائي" : netInfo);
                lvi.SubItems.Add(string.IsNullOrEmpty(r.app_version) ? "قديم" : r.app_version);
                lvi.SubItems.Add(on ? "● متصل الآن" : "○ غير متصل");
                lvi.SubItems.Add(modeAr);
                lvi.SubItems.Add(string.IsNullOrEmpty(r.sender) ? "غرفة التحكم" : r.sender);
                lvi.ForeColor = on ? UIHelper.Emerald : Color.FromArgb(185, 28, 28);
                lvRooms.Items.Add(lvi);
            }
            lvRooms.EndUpdate();

            foreach (var staleKey in Store.ActiveAdmins.Where(x => (now - x.Value.last_seen) > 45).Select(x => x.Key).ToList())
                Store.ActiveAdmins.TryRemove(staleKey, out _);

            lvAdmins.BeginUpdate(); lvAdmins.Items.Clear();
            foreach (var a in Store.ActiveAdmins.Values.OrderByDescending(x => x.last_seen))
            {
                bool active = (now - a.last_seen) < 40;
                var item = new ListViewItem(a.user_title);
                item.SubItems.Add(a.device_type);
                item.SubItems.Add(a.device_name);
                item.SubItems.Add(a.device_ip);
                item.SubItems.Add(a.mac_address);
                item.SubItems.Add(active ? "● متصل الآن" : "○ منقطع");
                item.ForeColor = active ? UIHelper.Emerald : Color.FromArgb(185, 28, 28);
                lvAdmins.Items.Add(item);
            }
            lvAdmins.EndUpdate();
        }
    }
}
