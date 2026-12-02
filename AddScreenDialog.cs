using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public class AddScreenDialog : Form
    {
        private TextBox txtName, txtIp;
        private NumericUpDown numId;
        private ListBox lstFound;
        private Label lblStatus;

        public AddScreenDialog(int suggestedId)
        {
            Text = "إضافة وربط شاشة جديدة";
            Size = new Size(490, 440);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            RightToLeft = RightToLeft.Yes; RightToLeftLayout = true;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Color.FromArgb(248, 250, 252);

            Controls.Add(new Label { Text = "رقم الشاشة:", Location = new Point(20, 22), Width = 135 });
            numId = new NumericUpDown { Location = new Point(165, 19), Width = 90, Minimum = 1, Maximum = 200, Value = suggestedId };

            Controls.Add(new Label { Text = "اسم الفصل / الشاشة:", Location = new Point(20, 62), Width = 135 });
            txtName = new TextBox { Location = new Point(165, 59), Width = 285, PlaceholderText = "مثال: فصل 1-أ أو شاشة البيت" };

            Controls.Add(new Label { Text = "عنوان IP الشاشة:", Location = new Point(20, 102), Width = 135 });
            txtIp = new TextBox { Location = new Point(165, 99), Width = 285, PlaceholderText = "أدخل الـ IP الظاهر على التلفاز" };

            var btnScan = UIHelper.MakeBtn("🔍 بحث تلقائي (غير المربوطة)", Color.FromArgb(14, 165, 233), new Point(20, 145), new Size(210, 35));
            btnScan.Click += async (s, e) => await ScanNetwork();

            var btnConnect = UIHelper.MakeBtn("🔗 اتصال وربط الآن", Color.FromArgb(22, 163, 74), new Point(240, 145), new Size(210, 35));
            btnConnect.Click += (s, e) => ConnectAndSave();

            lblStatus = new Label { Text = "الشاشات الجديدة غير المربوطة (انقر لاختيار الجهاز):", Location = new Point(20, 192), Width = 430, ForeColor = Color.FromArgb(71, 85, 105) };
            lstFound = new ListBox { Location = new Point(20, 218), Size = new Size(430, 155) };
            lstFound.SelectedIndexChanged += (s, e) => {
                if (lstFound.SelectedItem != null) txtIp.Text = lstFound.SelectedItem.ToString().Split(' ')[0];
            };

            Controls.AddRange(new Control[] { numId, txtName, txtIp, btnScan, btnConnect, lblStatus, lstFound });
        }

        private async Task ScanNetwork()
        {
            lstFound.Items.Clear();
            lblStatus.Text = "جاري البحث عن الشاشات غير المربوطة في الشبكة...";
            var existingIps = Store.Rooms.Values.Select(r => r.device_ip).ToHashSet();
            string prefix = Store.LocalIP.Substring(0, Store.LocalIP.LastIndexOf('.') + 1);
            var tasks = new List<Task>();

            for (int i = 1; i <= 254; i++)
            {
                string ip = prefix + i;
                if (existingIps.Contains(ip)) continue;

                tasks.Add(Task.Run(async () =>
                {
                    try
                    {
                        using var tcp = new TcpClient();
                        var connectTask = tcp.ConnectAsync(ip, 8890);
                        if (await Task.WhenAny(connectTask, Task.Delay(350)) == connectTask && tcp.Connected)
                        {
                            var stream = tcp.GetStream();
                            byte[] msg = Encoding.UTF8.GetBytes("DISCOVER\n");
                            await stream.WriteAsync(msg, 0, msg.Length);
                            byte[] buf = new byte[64];
                            int n = await stream.ReadAsync(buf, 0, buf.Length);
                            if (Encoding.UTF8.GetString(buf, 0, n).Contains("SCHOOLTV_READY"))
                            {
                                Invoke(() => lstFound.Items.Add(ip + "  (شاشة جديدة غير مربوطة)"));
                            }
                        }
                    }
                    catch { }
                }));
            }
            await Task.WhenAll(tasks);
            lblStatus.Text = $"اكتمل البحث: تم العثور على {lstFound.Items.Count} شاشة جديدة.";
        }

        private void ConnectAndSave()
        {
            string ip = txtIp.Text.Trim();
            string name = string.IsNullOrWhiteSpace(txtName.Text) ? "فصل " + numId.Value : txtName.Text.Trim();
            int id = (int)numId.Value;

            if (string.IsNullOrEmpty(ip)) { MessageBox.Show("يرجى إدخال عنوان IP الشاشة أو اختياره من البحث."); return; }

            try
            {
                using var tcp = new TcpClient();
                if (!tcp.ConnectAsync(ip, 8890).Wait(2500))
                {
                    MessageBox.Show("تعذر الوصول للشاشة! تأكد أن تطبيق SchoolTV مفتوح على التلفاز وأن الشبكة متصلة.", "خطأ اتصال", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                var stream = tcp.GetStream();
                string cmd = $"BIND|http://{Store.LocalIP}|{id}|{name}\n";
                byte[] data = Encoding.UTF8.GetBytes(cmd);
                stream.Write(data, 0, data.Length);

                byte[] buf = new byte[64];
                int n = stream.Read(buf, 0, buf.Length);
                if (Encoding.UTF8.GetString(buf, 0, n).Contains("BOUND_OK"))
                {
                    Store.Rooms[id] = new Room { id = id, name = name, device_ip = ip, last_seen = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), updated_at = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
                    Store.Save();
                    MessageBox.Show("تم ربط الشاشة بنجاح تام!", "نجاح", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    DialogResult = DialogResult.OK;
                    Close();
                }
            }
            catch (Exception ex) { MessageBox.Show("حدث خطأ أثناء الربط: " + ex.Message); }
        }
    }
}
