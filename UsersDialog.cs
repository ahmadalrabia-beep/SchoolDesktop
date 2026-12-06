using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public class UsersDialog : Form
    {
        private ListView lvUsers;
        private TextBox txtFullName, txtUser, txtPass;
        private ComboBox cmbRole;

        public UsersDialog()
        {
            Text = "إدارة مستخدمي النظام (المدير، الوكيل، المرشد)";
            Size = new Size(640, 480);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            RightToLeft = RightToLeft.Yes; RightToLeftLayout = true;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Color.FromArgb(248, 250, 252);

            var grid = new TableLayoutPanel { Dock = DockStyle.Top, Height = 155, RowCount = 3, ColumnCount = 4, Padding = new Padding(15) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105f)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95f)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            for (int i = 0; i < 3; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));

            grid.Controls.Add(new Label { Text = "الاسم الكامل:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
            txtFullName = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "مثال: أ. محمد علي" };
            grid.Controls.Add(txtFullName, 1, 0);

            grid.Controls.Add(new Label { Text = "الصفة:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 2, 0);
            cmbRole = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbRole.Items.AddRange(new object[] { "المدير", "الوكيل", "المرشد الطلابي", "رائد النشاط", "مراقب" });
            cmbRole.SelectedIndex = 0;
            grid.Controls.Add(cmbRole, 3, 0);

            grid.Controls.Add(new Label { Text = "اسم المستخدم:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
            txtUser = new TextBox { Dock = DockStyle.Fill, RightToLeft = RightToLeft.No, PlaceholderText = "user1" };
            grid.Controls.Add(txtUser, 1, 1);

            grid.Controls.Add(new Label { Text = "كلمة المرور:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 2, 1);
            txtPass = new TextBox { Dock = DockStyle.Fill, RightToLeft = RightToLeft.No, PlaceholderText = "1234" };
            grid.Controls.Add(txtPass, 3, 1);

            var btnAdd = UIHelper.MakeBtn("+ إضافة مستخدم جديد", Color.FromArgb(22, 163, 74), Point.Empty, new Size(200, 34));
            btnAdd.Dock = DockStyle.Fill;
            btnAdd.Click += (s, e) => AddUser();
            grid.Controls.Add(btnAdd, 0, 2); grid.SetColumnSpan(btnAdd, 4);

            lvUsers = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true,
                RightToLeft = RightToLeft.Yes, RightToLeftLayout = true, BackColor = Color.White
            };
            lvUsers.Columns.Add("الاسم الكامل", 200);
            lvUsers.Columns.Add("الصفة / المنصب", 150);
            lvUsers.Columns.Add("اسم المستخدم", 130);
            lvUsers.Columns.Add("كلمة المرور", 110);

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 50, Padding = new Padding(15, 6, 15, 6) };
            var btnDel = UIHelper.MakeBtn("🗑 حذف المستخدم المحدد", Color.FromArgb(239, 68, 68), new Point(15, 7), new Size(190, 34));
            btnDel.Click += (s, e) => DeleteUser();
            bottom.Controls.Add(btnDel);

            Controls.Add(lvUsers); Controls.Add(grid); Controls.Add(bottom);
            RefreshUsers();
        }

        private void AddUser()
        {
            if (string.IsNullOrWhiteSpace(txtFullName.Text) || string.IsNullOrWhiteSpace(txtUser.Text) || string.IsNullOrWhiteSpace(txtPass.Text))
            { MessageBox.Show("يرجى تعبئة جميع الحقول."); return; }
            if (Store.Users.Any(u => u.username.Equals(txtUser.Text.Trim(), StringComparison.OrdinalIgnoreCase)))
            { MessageBox.Show("اسم المستخدم موجود مسبقاً."); return; }

            Store.Users.Add(new AppUser
            {
                full_name = txtFullName.Text.Trim(),
                role = cmbRole.SelectedItem.ToString(),
                username = txtUser.Text.Trim(),
                password = txtPass.Text.Trim()
            });
            Store.SaveUsers();
            txtFullName.Clear(); txtUser.Clear(); txtPass.Clear();
            RefreshUsers();
        }

        private void DeleteUser()
        {
            if (lvUsers.SelectedItems.Count == 0) return;
            string uname = lvUsers.SelectedItems[0].SubItems[2].Text;
            Store.Users.RemoveAll(u => u.username == uname);
            Store.SaveUsers(); RefreshUsers();
        }

        private void RefreshUsers()
        {
            lvUsers.Items.Clear();
            foreach (var u in Store.Users)
            {
                var lvi = new ListViewItem(u.full_name);
                lvi.SubItems.Add(u.role);
                lvi.SubItems.Add(u.username);
                lvi.SubItems.Add(u.password);
                lvUsers.Items.Add(lvi);
            }
        }
    }
}
