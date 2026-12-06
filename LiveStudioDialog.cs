using System;
using System.Drawing;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public class LiveStudioDialog : Form
    {
        private PictureBox picPreview;
        private Panel radioPreviewCard;
        private RadioButton rbCamAndMic, rbMicOnly;
        private ComboBox cmbQuality, cmbGain;
        private ProgressBar pbMic;
        private Button btnToggleBroadcast;
        private Label lblState;
        private Action<bool, bool> onBroadcastStateChanged;

        public LiveStudioDialog(bool startAsAudioOnly, Action<bool, bool> onStateChanged)
        {
            onBroadcastStateChanged = onStateChanged;
            Text = "استوديو البث المباشر والمعاينة الآمنة";
            Size = new Size(740, 610);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            RightToLeft = RightToLeft.Yes; RightToLeftLayout = true;
            Font = new Font("Segoe UI", 10f);
            BackColor = UIHelper.SlateBg;

            var top = UIHelper.MakeHeader("🎥  استوديو البث المباشر (معاينة الكاميرا ومؤشر المايكروفون قبل الإرسال)");

            var previewHolder = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16) };
            picPreview = new PictureBox { Dock = DockStyle.Fill, BackColor = Color.FromArgb(15, 23, 42), SizeMode = PictureBoxSizeMode.Zoom };

            radioPreviewCard = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(11, 19, 43), Visible = false };
            var lblBadge = new Label { Text = "📢 تنبيه وارد من: إذاعة حية (غرفة التحكم)", Dock = DockStyle.Top, Height = 46, BackColor = Color.FromArgb(220, 38, 38), ForeColor = Color.White, Font = new Font("Segoe UI", 11f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter };
            var lblRadioMsg = new Label { Text = "🎙 إذاعة مدرسية حية الآن\nيرجى الاستماع للتوجيهات الواردة...", Dock = DockStyle.Fill, ForeColor = Color.White, Font = new Font("Segoe UI", 18f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter };
            radioPreviewCard.Controls.Add(lblRadioMsg);
            radioPreviewCard.Controls.Add(lblBadge);

            previewHolder.Controls.Add(picPreview);
            previewHolder.Controls.Add(radioPreviewCard);

            var controlsBox = new Panel { Dock = DockStyle.Bottom, Height = 185, BackColor = Color.White, Padding = new Padding(18, 10, 18, 12) };

            rbCamAndMic = new RadioButton { Text = "🎥 بث فيديو + صوت", Location = new Point(540, 12), AutoSize = true, Checked = !startAsAudioOnly, Font = new Font("Segoe UI", 10f, FontStyle.Bold) };
            rbMicOnly = new RadioButton { Text = "🎙 إذاعة صوتية (مايك فقط)", Location = new Point(340, 12), AutoSize = true, Checked = startAsAudioOnly, Font = new Font("Segoe UI", 10f, FontStyle.Bold) };
            rbCamAndMic.CheckedChanged += (s, e) => UpdatePreviewMode();
            rbMicOnly.CheckedChanged += (s, e) => UpdatePreviewMode();

            cmbQuality = new ComboBox { Location = new Point(175, 10), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbQuality.Items.AddRange(new object[] { "جودة عالية (HD 720p)", "جودة متوسطة (480p)" });
            cmbQuality.SelectedIndex = 0;

            cmbGain = new ComboBox { Location = new Point(20, 10), Width = 145, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbGain.Items.AddRange(new object[] { "صوت قياسي (100%)", "تضخيم الصوت (150%)", "تضخيم عالي (200%)" });
            cmbGain.SelectedIndex = 1;

            var lblMic = new Label { Text = "🎤 مستوى صوت المايكروفون:", Location = new Point(510, 50), AutoSize = true, ForeColor = UIHelper.DarkTeal, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
            pbMic = new ProgressBar { Location = new Point(20, 48), Size = new Size(480, 22), Maximum = 100 };

            lblState = new Label { Text = "🟡 وضع المعاينة فقط — الصورة ظاهرة لك وحدك ولم يتم الإرسال للفصول بعد", Location = new Point(20, 82), Size = new Size(680, 26), ForeColor = Color.FromArgb(180, 83, 9), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };

            btnToggleBroadcast = UIHelper.MakeBtn("🔴 ابدأ البث المباشر للفصول الآن", UIHelper.Emerald, new Point(20, 118), new Size(680, 44));
            btnToggleBroadcast.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            btnToggleBroadcast.Click += async (s, e) => await ToggleStream();

            controlsBox.Controls.AddRange(new Control[] { rbCamAndMic, rbMicOnly, cmbQuality, cmbGain, lblMic, pbMic, lblState, btnToggleBroadcast });
            Controls.Add(previewHolder); Controls.Add(controlsBox); Controls.Add(top);

            Shown += (s, e) =>
            {
                MicMonitor.Start(lvl => { if (!IsDisposed && pbMic.IsHandleCreated) try { BeginInvoke(() => pbMic.Value = lvl); } catch { } });
                UpdatePreviewMode();
            };
            FormClosing += (s, e) =>
            {
                MicMonitor.Stop();
                WebcamStreamer.StopPreview();
                if (WebcamStreamer.IsStreaming) { WebcamStreamer.StopLive(); onBroadcastStateChanged?.Invoke(false, rbMicOnly.Checked); }
            };
        }

        private void ShowFrame(Image img)
        {
            if (!IsDisposed && picPreview.IsHandleCreated)
            {
                try { BeginInvoke(() => { var old = picPreview.Image; picPreview.Image = img; old?.Dispose(); }); } catch { img.Dispose(); }
            }
            else img.Dispose();
        }

        private void UpdatePreviewMode()
        {
            if (WebcamStreamer.IsStreaming) return;
            cmbQuality.Enabled = !rbMicOnly.Checked;
            if (rbMicOnly.Checked)
            {
                WebcamStreamer.StopPreview();
                picPreview.Visible = false;
                radioPreviewCard.Visible = true;
                lblState.Text = "🎙 وضع الإذاعة الصوتية جاهز — هذه البطاقة ستظهر للطلاب أثناء حديثك";
                lblState.ForeColor = UIHelper.DarkTeal;
            }
            else
            {
                radioPreviewCard.Visible = false;
                picPreview.Visible = true;
                lblState.Text = "🟡 وضع المعاينة الآمنة — تأكد من وضوح الصورة وصوت المايك قبل بدء البث";
                lblState.ForeColor = Color.FromArgb(180, 83, 9);
                _ = WebcamStreamer.StartPreviewAsync(ShowFrame);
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
                rbCamAndMic.Enabled = true; rbMicOnly.Enabled = true; cmbGain.Enabled = true;
                UpdatePreviewMode();
                return;
            }

            double gain = cmbGain.SelectedIndex switch { 1 => 1.5, 2 => 2.0, _ => 1.0 };
            bool hd = cmbQuality.SelectedIndex == 0;

            btnToggleBroadcast.Enabled = false;
            btnToggleBroadcast.Text = "⏳ جاري بدء البث عالي الجودة...";
            bool ok = await WebcamStreamer.StartLiveAsync(Store.LocalIP, audioOnly, gain, hd, ShowFrame);
            btnToggleBroadcast.Enabled = true;

            if (!ok)
            {
                MessageBox.Show("تعذر تشغيل الكاميرا أو المايكروفون! تأكد من عدم استخدامهما في برنامج آخر.");
                btnToggleBroadcast.Text = "🔴 ابدأ البث المباشر للفصول الآن";
                UpdatePreviewMode();
                return;
            }

            rbCamAndMic.Enabled = false; rbMicOnly.Enabled = false; cmbQuality.Enabled = false; cmbGain.Enabled = false;
            lblState.Text = audioOnly ? "🔴 الإذاعة الصوتية حية الآن في الفصول المستهدفة!" : "🔴 على الهواء مباشرة الآن — المعاينة مستمرة أمامك والفيديو يُبث للفصول!";
            lblState.ForeColor = Color.FromArgb(220, 38, 38);
            btnToggleBroadcast.Text = "⏹ إيقاف البث المباشر وإعادة الشاشات للساعة";
            btnToggleBroadcast.BackColor = Color.FromArgb(220, 38, 38);
            onBroadcastStateChanged?.Invoke(true, audioOnly);
        }
    }
}
