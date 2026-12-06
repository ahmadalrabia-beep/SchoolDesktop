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
            Size = new Size(530, 500);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            RightToLeft = RightToLeft.Yes; RightToLeftLayout = true;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = UIHelper.SlateBg;

            var top = UIHelper.MakeHeader("➕  إضافة وربط شاشة فصل جديدة");

            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 6, ColumnCount = 2, Padding = new Padding(18) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 48f));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            grid.Controls.Add(new Label { Text = "رقم الشاشة:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
            numId = new NumericUpDown { Width = 100, Minimum = 1, Maximum = 200, Value = suggestedId };
            grid.Controls.Add(numId, 1, 0);

            grid.Controls.Add(new Label { Text = "اسم الفصل / الشاشة:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
            txtName = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "مثال: شعبة 101" };
            grid.Controls.Add(txtName, 1, 1);

            grid.Controls.Add(new Label { Text = "عنوان IP الشاشة:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
            txtIp = new TextBox { Dock = DockStyle.Fill, RightToLeft = RightToLeft.No, PlaceholderText = "10.5.50.xxx" };
            grid.Controls.Add(txtIp, 1, 2);

            var btnRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            var btnScan = UIHelper.MakeBtn("🔍 بحث تلقائي (غير المربوطة)", UIHelper.DarkTeal, Point.Empty, new Size(225, 36));
            btnScan.Click += async (s, e) => await ScanNetwork();
            var btnConnect = UIHelper.MakeBtn("🔗 اتصال وربط الآن", UIHelper.Emerald, Point.Empty, new Size(225, 36));
            btnConnect.Margin = new Padding(10, 0, 0, 0);
            btnConnect.Click += (s, e) => ConnectAndSave();
            btnRow.Controls.AddRange(new Control[] { btnScan, btnConnect });
            grid.Controls.Add(btnRow, 0, 3); grid.SetColumnSpan(btnRow, 2);

            lblStatus = new Label { Text = "الشاشات الجديدة غير المربوطة (انقر لاختيار الجهاز):", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = UIHelper.DarkTeal };
            grid.Controls.Add(lblStatus, 0, 4); grid.SetColumnSpan(lblStatus, 2);

            lstFound = new ListBox { Dock = DockStyle.Fill, RightToLeft = RightToLeft.No, BackColor = Color.White };
            lstFound.SelectedIndexChanged += (s, e) => { if (lstFound.SelectedItem != null) txtIp.Text = lstFound.SelectedItem.ToString().Split(' ')[0]; };
            grid.Controls.Add(lstFound, 0, 5); grid.SetColumnSpan(lstFound, 2);

            Controls.Add(grid); Controls.Add(top);
        }

        private async Task ScanNetwork()
        {
            lstFound.Items.Clear(); lblStatus.Text = "جاري البحث عن الشاشات غير المربوطة...";
            var existingIps = Store.Rooms.Values.Select(r => r.device_ip).ToHashSet();
            string prefix = Store.LocalIP.Substring(0, Store.LocalIP.LastIndexOf('.') + 1);
            var tasks = new List<Task>();
            for (int i = 1; i <= 254; i++)
            {
                string ip = prefix + i; if (existingIps.Contains(ip)) continue;
                tasks.Add(Task.Run(async () => {
                    try {
                        using var tcp = new TcpClient();
                        if (await Task.WhenAny(tcp.ConnectAsync(ip, 8890), Task.Delay(500)) != null && tcp.Connected)
                        {
                            var stream = tcp.GetStream();
                            byte[] msg = Encoding.UTF8.GetBytes("DISCOVER\n"); await stream.WriteAsync(msg, 0, msg.Length);
                            byte[] buf = new byte[64]; int n = await stream.ReadAsync(buf, 0, buf.Length);
                            if (Encoding.UTF8.GetString(buf, 0, n).Contains("SCHOOLTV_READY")) Invoke(() => lstFound.Items.Add(ip + "  (شاشة جاهزة للربط)"));
                        }
                    } catch { }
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
            try {
                using var tcp = new TcpClient();
                if (!tcp.ConnectAsync(ip, 8890).Wait(2500)) { MessageBox.Show("تعذر الوصول للشاشة! تأكد أن تطبيق SchoolTV مفتوح على البوكس."); return; }
                var stream = tcp.GetStream();
                byte[] data = Encoding.UTF8.GetBytes($"BIND|http://{Store.LocalIP}:8090|{id}|{name}\n");
                stream.Write(data, 0, data.Length);
                byte[] buf = new byte[64]; int n = stream.Read(buf, 0, buf.Length);
                if (Encoding.UTF8.GetString(buf, 0, n).Contains("BOUND_OK"))
                {
                    Store.Rooms[id] = new Room { id = id, name = name, device_ip = ip, last_seen = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), updated_at = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
                    Store.Save(); DialogResult = DialogResult.OK; Close();
                }
            } catch (Exception ex) { MessageBox.Show("حدث خطأ أثناء الربط: " + ex.Message); }
        }
    }
}
