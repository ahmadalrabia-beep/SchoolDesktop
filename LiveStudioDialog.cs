using System;
using System.Drawing;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public class LiveStudioDialog : Form
    {
        private PictureBox picPreview;
        private RadioButton rbCamAndMic, rbMicOnly;
        private Button btnToggleBroadcast;
        private Label lblState;
        private Action<bool, bool> onBroadcastStateChanged;

        public LiveStudioDialog(bool startAsAudioOnly, Action<bool, bool> onStateChanged)
        {
            onBroadcastStateChanged = onStateChanged;
            Text = "استوديو البث المباشر والمعاينة الآمنة";
            Size = new Size(720, 560);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            RightToLeft = RightToLeft.Yes; RightToLeftLayout = true;
            Font = new Font("Segoe UI", 10f);
            BackColor = UIHelper.SlateBg;

            var top = UIHelper.MakeHeader("🎥  استوديو البث المباشر (معاينة الكاميرا والصوت قبل الإرسال للفصول)");

            picPreview = new PictureBox
            {
                Dock = DockStyle.Fill, BackColor = Color.FromArgb(15, 23, 42),
                SizeMode = PictureBoxSizeMode.Zoom, Margin = new Padding(16)
            };

            var controlsBox = new Panel { Dock = DockStyle.Bottom, Height = 135, BackColor = Color.White, Padding = new Padding(18, 10, 18, 12) };

            rbCamAndMic = new RadioButton { Text = "🎥 بث فيديو عالي الجودة + صوت (الكاميرا والمايكروفون)", Location = new Point(340, 12), AutoSize = true, Checked = !startAsAudioOnly, Font = new Font("Segoe UI", 10f, FontStyle.Bold) };
            rbMicOnly = new RadioButton { Text = "🎙 إذاعة مدرسية حية (صوت المايكروفون فقط)", Location = new Point(25, 12), AutoSize = true, Checked = startAsAudioOnly, Font = new Font("Segoe UI", 10f, FontStyle.Bold) };

            rbCamAndMic.CheckedChanged += (s, e) => UpdatePreviewMode();
            rbMicOnly.CheckedChanged += (s, e) => UpdatePreviewMode();

            lblState = new Label
            {
                Text = "🟡 وضع المعاينة فقط — الصورة ظاهرة لك وحدك ولم يتم الإرسال للفصول بعد",
                Location = new Point(25, 46), Size = new Size(650, 26), ForeColor = Color.FromArgb(180, 83, 9), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };

            btnToggleBroadcast = UIHelper.MakeBtn("🔴 ابدأ البث المباشر للفصول الآن", UIHelper.Emerald, new Point(25, 80), new Size(650, 42));
            btnToggleBroadcast.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            btnToggleBroadcast.Click += async (s, e) => await ToggleStream();

            controlsBox.Controls.AddRange(new Control[] { rbCamAndMic, rbMicOnly, lblState, btnToggleBroadcast });
            Controls.Add(picPreview); Controls.Add(controlsBox); Controls.Add(top);

            Shown += (s, e) => UpdatePreviewMode();
            FormClosing += (s, e) => { WebcamStreamer.StopPreview(); if (WebcamStreamer.IsStreaming) { WebcamStreamer.StopLive(); onBroadcastStateChanged?.Invoke(false, rbMicOnly.Checked); } };
        }

        private void UpdatePreviewMode()
        {
            if (WebcamStreamer.IsStreaming) return;
            if (rbMicOnly.Checked)
            {
                WebcamStreamer.StopPreview();
                picPreview.Image = null;
                lblState.Text = "🎙 وضع الإذاعة الصوتية جاهز — لن يتم فتح الكاميرا، وسيُبث صوت المايكروفون فقط";
                lblState.ForeColor = UIHelper.DarkTeal;
            }
            else
            {
                lblState.Text = "🟡 وضع المعاينة الآمنة — تأكد من وضوح الصورة قبل الضغط على بدء البث";
                lblState.ForeColor = Color.FromArgb(180, 83, 9);
                _ = WebcamStreamer.StartPreviewAsync(img =>
                {
                    if (!IsDisposed && picPreview.IsHandleCreated)
                    {
                        try { Invoke(() => { var old = picPreview.Image; picPreview.Image = img; old?.Dispose(); }); } catch { img.Dispose(); }
                    }
                    else img.Dispose();
                });
            }
        }

        private async System.Threading.Tasks.Task ToggleStream()
        {
            bool audioOnly = rbMicOnly.Checked;
            if (WebcamStreamer.IsStreaming)
            {
                WebcamStreamer.StopLive();
                onBroadcastStateChanged?.Invoke(false, audioOnly);
                btnToggleBroadcast.Text = "🔴 ابدأ البث المباشر للفصول الآن";
                btnToggleBroadcast.BackColor = UIHelper.Emerald;
                rbCamAndMic.Enabled = true; rbMicOnly.Enabled = true;
                UpdatePreviewMode();
                return;
            }

            btnToggleBroadcast.Enabled = false;
            btnToggleBroadcast.Text = "⏳ جاري بدء البث عالي الجودة...";
            bool ok = await WebcamStreamer.StartLiveAsync(Store.LocalIP, audioOnly);
            btnToggleBroadcast.Enabled = true;

            if (!ok)
            {
                MessageBox.Show("تعذر تشغيل الكاميرا أو المايكروفون! تأكد من عدم استخدامهما في برنامج آخر.");
                btnToggleBroadcast.Text = "🔴 ابدأ البث المباشر للفصول الآن";
                UpdatePreviewMode();
                return;
            }

            rbCamAndMic.Enabled = false; rbMicOnly.Enabled = false;
            lblState.Text = audioOnly ? "🔴 جاري بث الإذاعة الصوتية الحية الآن إلى الفصول المستهدفة!" : "🔴 على الهواء مباشرة الآن — الفيديو والصوت يُبثان للفصول!";
            lblState.ForeColor = Color.FromArgb(220, 38, 38);
            btnToggleBroadcast.Text = "⏹ إيقاف البث المباشر وإعادة الشاشات للساعة";
            btnToggleBroadcast.BackColor = Color.FromArgb(220, 38, 38);
            onBroadcastStateChanged?.Invoke(true, audioOnly);
        }
    }
}
