using System;
using System.Drawing;
using System.Windows.Forms;
using KrCoop.Data;
using KrCoop.Helpers;
using KrCoop.Models;

namespace KrCoop.Forms
{
    public partial class MemberDialogForm : Form
    {
        private readonly MemberRepository _repo = new MemberRepository();
        private readonly int? _editingMemberId;

        // UI Controls
        private Label lblHeader = null!;
        private Label lblFirstName = null!;
        private TextBox txtFirstName = null!;
        private Label lblMiddleName = null!;
        private TextBox txtMiddleName = null!;
        private Label lblLastName = null!;
        private TextBox txtLastName = null!;
        private Label lblSuffix = null!;
        private TextBox txtSuffix = null!;

        private Label lblBirthDate = null!;
        private DateTimePicker dtpBirthDate = null!;
        private Label lblGender = null!;
        private ComboBox cmbGender = null!;
        private Label lblCivilStatus = null!;
        private ComboBox cmbCivilStatus = null!;

        private Label lblContactNo = null!;
        private TextBox txtContactNo = null!;
        private Label lblEmail = null!;
        private TextBox txtEmail = null!;

        private Label lblAddress = null!;
        private TextBox txtAddress = null!;
        private Label lblOccupation = null!;
        private TextBox txtOccupation = null!;
        private Label lblMonthlyIncome = null!;
        private NumericUpDown numMonthlyIncome = null!;
        private Label lblDateJoined = null!;
        private DateTimePicker dtpDateJoined = null!;

        private ModernActionButton btnSave = null!;
        private ModernActionButton btnCancel = null!;

        public bool IsSaved { get; private set; } = false;

        public MemberDialogForm(int? memberIdToEdit = null)
        {
            _editingMemberId = memberIdToEdit;
            try { InitializeComponent(); } catch { }
            BuildUi();
            if (_editingMemberId.HasValue)
            {
                LoadMemberForEdit(_editingMemberId.Value);
            }
        }

        private void BuildUi()
        {
            bool isEdit = _editingMemberId.HasValue;
            this.Text = isEdit ? "Edit Member Profile" : "Register New Cooperative Member";
            this.Size = new Size(680, 620);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.FromArgb(248, 250, 252);
            this.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            var pnlBanner = new Panel
            {
                Dock = DockStyle.Top,
                Height = 65,
                BackColor = Color.FromArgb(20, 60, 95)
            };

            lblHeader = new Label
            {
                Text = isEdit ? "Edit Member Profile" : "New Member Membership Registration",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(20, 18),
                AutoSize = true
            };
            pnlBanner.Controls.Add(lblHeader);
            this.Controls.Add(pnlBanner);

            int xCol1 = 30;
            int xCol2 = 345;
            int inputWidth = 290;

            // Row 1
            lblFirstName = new Label { Text = "First Name *:", Location = new Point(xCol1, 85), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtFirstName = new TextBox { Location = new Point(xCol1, 108), Width = inputWidth };

            lblMiddleName = new Label { Text = "Middle Name:", Location = new Point(xCol2, 85), AutoSize = true };
            txtMiddleName = new TextBox { Location = new Point(xCol2, 108), Width = inputWidth };

            // Row 2
            lblLastName = new Label { Text = "Last Name *:", Location = new Point(xCol1, 145), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtLastName = new TextBox { Location = new Point(xCol1, 168), Width = inputWidth };

            lblSuffix = new Label { Text = "Suffix (e.g. Jr, III):", Location = new Point(xCol2, 145), AutoSize = true };
            txtSuffix = new TextBox { Location = new Point(xCol2, 168), Width = inputWidth };

            // Row 3
            lblBirthDate = new Label { Text = "Birth Date *:", Location = new Point(xCol1, 205), AutoSize = true };
            dtpBirthDate = new DateTimePicker
            {
                Location = new Point(xCol1, 228),
                Width = inputWidth,
                Format = DateTimePickerFormat.Short,
                Value = DateTime.Today.AddYears(-25)
            };

            lblGender = new Label { Text = "Gender *:", Location = new Point(xCol2, 205), AutoSize = true };
            cmbGender = new ComboBox
            {
                Location = new Point(xCol2, 228),
                Width = inputWidth,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cmbGender.Items.AddRange(new object[] { "Male", "Female" });
            cmbGender.SelectedIndex = 0;

            // Row 4
            lblCivilStatus = new Label { Text = "Civil Status *:", Location = new Point(xCol1, 265), AutoSize = true };
            cmbCivilStatus = new ComboBox
            {
                Location = new Point(xCol1, 288),
                Width = inputWidth,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cmbCivilStatus.Items.AddRange(new object[] { "Single", "Married", "Widowed", "Separated" });
            cmbCivilStatus.SelectedIndex = 0;

            lblContactNo = new Label { Text = "Contact Number *:", Location = new Point(xCol2, 265), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtContactNo = new TextBox { Location = new Point(xCol2, 288), Width = inputWidth, PlaceholderText = "e.g. 09171234567" };

            // Row 5
            lblEmail = new Label { Text = "Email Address:", Location = new Point(xCol1, 325), AutoSize = true };
            txtEmail = new TextBox { Location = new Point(xCol1, 348), Width = inputWidth };

            lblAddress = new Label { Text = "Complete Address *:", Location = new Point(xCol2, 325), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtAddress = new TextBox { Location = new Point(xCol2, 348), Width = inputWidth };

            // Row 6
            lblOccupation = new Label { Text = "Occupation / Source of Income:", Location = new Point(xCol1, 385), AutoSize = true };
            txtOccupation = new TextBox { Location = new Point(xCol1, 408), Width = inputWidth };

            lblMonthlyIncome = new Label { Text = "Monthly Income (₱):", Location = new Point(xCol2, 385), AutoSize = true };
            numMonthlyIncome = new NumericUpDown
            {
                Location = new Point(xCol2, 408),
                Width = inputWidth,
                DecimalPlaces = 2,
                ThousandsSeparator = true,
                Maximum = 10000000m,
                Value = 20000.00m
            };

            // Row 7
            lblDateJoined = new Label { Text = "Date Joined *:", Location = new Point(xCol1, 445), AutoSize = true };
            dtpDateJoined = new DateTimePicker
            {
                Location = new Point(xCol1, 468),
                Width = inputWidth,
                Format = DateTimePickerFormat.Short,
                Value = DateTime.Today,
                Enabled = !isEdit
            };

            // Bottom Action Buttons (Cancel left, Primary right)
            btnCancel = new ModernActionButton
            {
                Text = "Cancel",
                Variant = ActionButtonVariant.Ghost,
                Location = new Point(360, 518)
            };
            btnCancel.Click += (s, e) => this.Close();

            btnSave = new ModernActionButton
            {
                Text = isEdit ? "Update Profile" : "Register Member",
                Variant = ActionButtonVariant.Primary,
                Location = new Point(460, 518)
            };
            btnSave.Click += BtnSave_Click;

            this.Controls.Add(lblFirstName);
            this.Controls.Add(txtFirstName);
            this.Controls.Add(lblMiddleName);
            this.Controls.Add(txtMiddleName);
            this.Controls.Add(lblLastName);
            this.Controls.Add(txtLastName);
            this.Controls.Add(lblSuffix);
            this.Controls.Add(txtSuffix);

            this.Controls.Add(lblBirthDate);
            this.Controls.Add(dtpBirthDate);
            this.Controls.Add(lblGender);
            this.Controls.Add(cmbGender);
            this.Controls.Add(lblCivilStatus);
            this.Controls.Add(cmbCivilStatus);

            this.Controls.Add(lblContactNo);
            this.Controls.Add(txtContactNo);
            this.Controls.Add(lblEmail);
            this.Controls.Add(txtEmail);

            this.Controls.Add(lblAddress);
            this.Controls.Add(txtAddress);
            this.Controls.Add(lblOccupation);
            this.Controls.Add(txtOccupation);
            this.Controls.Add(lblMonthlyIncome);
            this.Controls.Add(numMonthlyIncome);
            this.Controls.Add(lblDateJoined);
            this.Controls.Add(dtpDateJoined);

            this.Controls.Add(btnSave);
            this.Controls.Add(btnCancel);
            this.AcceptButton = btnSave;
        }

        private void LoadMemberForEdit(int memberId)
        {
            var m = _repo.GetById(memberId);
            if (m == null)
            {
                MessageBox.Show("Member record not found.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                this.Close();
                return;
            }

            txtFirstName.Text = m.FirstName;
            txtMiddleName.Text = m.MiddleName;
            txtLastName.Text = m.LastName;
            txtSuffix.Text = m.Suffix;
            dtpBirthDate.Value = m.BirthDate;
            cmbGender.SelectedItem = m.Gender;
            cmbCivilStatus.SelectedItem = m.CivilStatus;
            txtContactNo.Text = m.ContactNo;
            txtEmail.Text = m.Email;
            txtAddress.Text = m.Address;
            txtOccupation.Text = m.Occupation;
            numMonthlyIncome.Value = m.MonthlyIncome;
            dtpDateJoined.Value = m.DateJoined;
        }

        private void BtnSave_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtFirstName.Text))
            {
                MessageBox.Show("Please enter member First Name.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtFirstName.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(txtLastName.Text))
            {
                MessageBox.Show("Please enter member Last Name.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtLastName.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(txtContactNo.Text))
            {
                MessageBox.Show("Please enter a valid Contact Number.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtContactNo.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(txtAddress.Text))
            {
                MessageBox.Show("Please enter complete home or business Address.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtAddress.Focus();
                return;
            }

            int age = DateTime.Today.Year - dtpBirthDate.Value.Year;
            if (dtpBirthDate.Value.Date > DateTime.Today.AddYears(-age)) age--;
            if (age < 18)
            {
                MessageBox.Show("Cooperative member must be at least 18 years of age.", "Age Requirement", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                dtpBirthDate.Focus();
                return;
            }

            try
            {
                if (_editingMemberId.HasValue)
                {
                    var m = new Member
                    {
                        MemberId = _editingMemberId.Value,
                        FirstName = txtFirstName.Text.Trim(),
                        MiddleName = txtMiddleName.Text.Trim(),
                        LastName = txtLastName.Text.Trim(),
                        Suffix = txtSuffix.Text.Trim(),
                        BirthDate = dtpBirthDate.Value.Date,
                        Gender = cmbGender.SelectedItem?.ToString() ?? "Male",
                        CivilStatus = cmbCivilStatus.SelectedItem?.ToString() ?? "Single",
                        ContactNo = txtContactNo.Text.Trim(),
                        Email = txtEmail.Text.Trim(),
                        Address = txtAddress.Text.Trim(),
                        Occupation = txtOccupation.Text.Trim(),
                        MonthlyIncome = numMonthlyIncome.Value
                    };

                    _repo.Update(m);
                    AuditLogger.Log("MEMBER_UPDATE", "Member Registry", $"Updated profile for member ID {m.MemberId} ({m.FullName}).");

                    MessageBox.Show("Member profile updated successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    var m = new Member
                    {
                        FirstName = txtFirstName.Text.Trim(),
                        MiddleName = txtMiddleName.Text.Trim(),
                        LastName = txtLastName.Text.Trim(),
                        Suffix = txtSuffix.Text.Trim(),
                        BirthDate = dtpBirthDate.Value.Date,
                        Gender = cmbGender.SelectedItem?.ToString() ?? "Male",
                        CivilStatus = cmbCivilStatus.SelectedItem?.ToString() ?? "Single",
                        ContactNo = txtContactNo.Text.Trim(),
                        Email = txtEmail.Text.Trim(),
                        Address = txtAddress.Text.Trim(),
                        Occupation = txtOccupation.Text.Trim(),
                        MonthlyIncome = numMonthlyIncome.Value,
                        DateJoined = dtpDateJoined.Value.Date
                    };

                    int userId = Session.CurrentUser?.UserId ?? 1;
                    _repo.InsertWithAccounts(m, userId);

                    AuditLogger.Log("MEMBER_REGISTER", "Member Registry", $"Registered new member {m.MemberNo} ({m.FullName}) with Savings and Share Capital accounts.");

                    MessageBox.Show(
                        $"Member Registered Successfully!\n\n" +
                        $"Member No: {m.MemberNo}\n" +
                        $"Full Name: {m.FullName}\n\n" +
                        $"Savings and Share Capital accounts were automatically created.",
                        "Registration Complete",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information
                    );
                }

                this.IsSaved = true;
                this.Close();
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "MemberDialogForm.BtnSave_Click");
                MessageBox.Show($"Failed to save member profile:\n{ex.Message}", "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}