using System;
using System.Data;
using System.Data.OleDb;
using System.Drawing;
using System.Windows.Forms;
using ScheduleSystem.Data;

namespace ScheduleSystem
{
    public partial class AcademicPlanEditForm : Form
    {
        // Элементы шапки
        private ComboBox cboGroup;
        private ComboBox cboSemester;
        private Label lblCourse;
        private Label lblLevel;
        private Label lblForm;

        // Таблица и кнопки
        private DataGridView grid;
        private Button btnSave;
        private Button btnDelete;

        // Данные для выпадающих списков
        private DataTable dtSubjects;
        private DataTable dtTeachers;

        public AcademicPlanEditForm()
        {
            InitializeComponent();
            SetupCustomUI();
            // Мы не подписываемся здесь вручную, так как Дизайнер уже сделал это за нас
            // (именно поэтому он требовал метод с конкретным именем)
        }

        // --- ВОТ ЭТОТ МЕТОД ТЕПЕРЬ НАЗЫВАЕТСЯ ПРАВИЛЬНО ---
        private void AcademicPlanEditForm_Load(object sender, EventArgs e)
        {
            LoadReferences(); // Грузим справочники
            LoadGroups();     // Грузим группы
        }

        private void SetupCustomUI()
        {
            this.Text = "Редактор Учебного Плана";
            this.Size = new Size(1300, 750);
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Color.White;

            // --- 1. ВЕРХНЯЯ ПАНЕЛЬ (ШАПКА) ---
            Panel pnlHeader = new Panel { Dock = DockStyle.Top, Height = 90, BackColor = Color.White };
            this.Controls.Add(pnlHeader);

            // ЛЕВАЯ ЧАСТЬ
            Label lblTitle = new Label { Text = "Направление подготовки:", Location = new Point(10, 10), AutoSize = true, Font = new Font("Arial", 10, FontStyle.Bold), ForeColor = Color.Black };
            pnlHeader.Controls.Add(lblTitle);

            Label lblSpec = new Label { Text = "38.03.05 «Бизнес-информатика»", Location = new Point(10, 35), AutoSize = true, Font = new Font("Times New Roman", 14, FontStyle.Italic | FontStyle.Underline) };
            pnlHeader.Controls.Add(lblSpec);

            // КНОПКИ
            btnSave = CreateButton("💾 Сохранить", 280, 5, Color.LightGreen);
            btnSave.Click += BtnSave_Click;
            pnlHeader.Controls.Add(btnSave);

            btnDelete = CreateButton("❌ Удалить строку", 400, 5, Color.LightCoral);
            btnDelete.Click += BtnDelete_Click;
            pnlHeader.Controls.Add(btnDelete);

            // ПРАВАЯ ЧАСТЬ (Фильтры)
            CreateHeaderField(pnlHeader, "Семестр:", 1180, out cboSemester);
            cboSemester.Width = 60;
            cboSemester.Items.AddRange(new object[] { "1", "2", "3", "4", "5", "6", "7", "8" });
            cboSemester.SelectedIndex = 0;
            cboSemester.SelectedIndexChanged += (s, e) => LoadPlan();

            CreateStaticField(pnlHeader, "Курс:", 1120, out lblCourse);
            lblCourse.Text = "-";

            CreateHeaderField(pnlHeader, "Группа:", 1000, out cboGroup);
            cboGroup.Width = 100;
            cboGroup.SelectedIndexChanged += CboGroup_SelectedIndexChanged;

            CreateStaticField(pnlHeader, "Уровень подготовки", 800, out lblLevel);
            lblLevel.Text = "Бакалавриат";
            lblLevel.Width = 150;

            CreateStaticField(pnlHeader, "Форма обучения:", 650, out lblForm);
            lblForm.Text = "Очная";

            // --- 2. ТАБЛИЦА (GRID) ---
            grid = new DataGridView();
            grid.Dock = DockStyle.Fill;
            grid.BackgroundColor = Color.White;
            grid.BorderStyle = BorderStyle.None;

            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Times New Roman", 10, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.EnableHeadersVisualStyles = false;

            grid.DefaultCellStyle.Font = new Font("Times New Roman", 10);
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(220, 230, 241);
            grid.DefaultCellStyle.SelectionForeColor = Color.Black;
            grid.RowHeadersVisible = false;
            grid.AutoGenerateColumns = false;

            // КОЛОНКИ
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ID", Visible = false });

            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "No", HeaderText = "№", Width = 40, ReadOnly = true });
            grid.Columns["No"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            var colSubj = new DataGridViewComboBoxColumn { Name = "Subject", HeaderText = "Дисциплина", Width = 400, FlatStyle = FlatStyle.Flat };
            grid.Columns.Add(colSubj);

            var colLec = new DataGridViewComboBoxColumn { Name = "LecT", HeaderText = "Лектор", Width = 150, FlatStyle = FlatStyle.Flat };
            grid.Columns.Add(colLec);

            var colPrac = new DataGridViewComboBoxColumn { Name = "PracT", HeaderText = "Практик", Width = 150, FlatStyle = FlatStyle.Flat };
            grid.Columns.Add(colPrac);

            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Total", HeaderText = "Всего часов", Width = 80, ReadOnly = true });
            grid.Columns["Total"].DefaultCellStyle.BackColor = Color.WhiteSmoke;
            grid.Columns["Total"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            AddNumCol("Lec", "Лек.", 50);
            AddNumCol("Lab", "Лаб.", 50);
            AddNumCol("Prac", "Прак.", 50);

            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sem", HeaderText = "Сем.", Width = 50, ReadOnly = true });
            grid.Columns["Sem"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            this.Controls.Add(grid);

            grid.CellValueChanged += Grid_CellValueChanged;
            grid.RowsAdded += (s, e) => UpdateRowNumbers();
            grid.RowsRemoved += (s, e) => UpdateRowNumbers();
            grid.DataError += (s, e) => e.Cancel = true;
        }

        private void AddNumCol(string name, string header, int w)
        {
            var col = new DataGridViewTextBoxColumn { Name = name, HeaderText = header, Width = w };
            col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.Columns.Add(col);
        }

        private void CreateHeaderField(Panel p, string text, int x, out ComboBox cbo)
        {
            Label l = new Label { Text = text, Location = new Point(x, 10), AutoSize = true, Font = new Font("Arial", 9, FontStyle.Bold) };
            p.Controls.Add(l);
            cbo = new ComboBox { Location = new Point(x, 30), DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Arial", 9), FlatStyle = FlatStyle.Flat };
            p.Controls.Add(cbo);
        }

        private void CreateStaticField(Panel p, string text, int x, out Label valParams)
        {
            Label l = new Label { Text = text, Location = new Point(x, 10), AutoSize = true, Font = new Font("Arial", 9, FontStyle.Bold) };
            p.Controls.Add(l);
            valParams = new Label { Location = new Point(x, 30), AutoSize = true, Font = new Font("Times New Roman", 12, FontStyle.Bold) };
            p.Controls.Add(valParams);
        }

        private Button CreateButton(string text, int x, int y, Color bg)
        {
            return new Button { Text = text, Location = new Point(x, y), Width = 110, Height = 25, BackColor = bg, FlatStyle = FlatStyle.Flat, Font = new Font("Arial", 8) };
        }

        // --- ЛОГИКА ДАННЫХ ---

        private void LoadReferences()
        {
            using (var conn = DbHelper.GetConnection())
            {
                conn.Open();
                // Предметы
                dtSubjects = new DataTable();
                new OleDbDataAdapter("SELECT SubjectID, SubjectName FROM Subjects ORDER BY SubjectName", conn).Fill(dtSubjects);
                ((DataGridViewComboBoxColumn)grid.Columns["Subject"]).DataSource = dtSubjects;
                ((DataGridViewComboBoxColumn)grid.Columns["Subject"]).DisplayMember = "SubjectName";
                ((DataGridViewComboBoxColumn)grid.Columns["Subject"]).ValueMember = "SubjectID";

                // Учителя
                dtTeachers = new DataTable();
                new OleDbDataAdapter("SELECT TeacherID, FullName FROM Teachers ORDER BY FullName", conn).Fill(dtTeachers);

                ((DataGridViewComboBoxColumn)grid.Columns["LecT"]).DataSource = dtTeachers;
                ((DataGridViewComboBoxColumn)grid.Columns["LecT"]).DisplayMember = "FullName";
                ((DataGridViewComboBoxColumn)grid.Columns["LecT"]).ValueMember = "TeacherID";

                ((DataGridViewComboBoxColumn)grid.Columns["PracT"]).DataSource = dtTeachers.Copy();
                ((DataGridViewComboBoxColumn)grid.Columns["PracT"]).DisplayMember = "FullName";
                ((DataGridViewComboBoxColumn)grid.Columns["PracT"]).ValueMember = "TeacherID";
            }
        }

        private void LoadGroups()
        {
            cboGroup.Items.Clear();
            using (var conn = DbHelper.GetConnection())
            {
                conn.Open();
                var cmd = new OleDbCommand("SELECT GroupName FROM GroupsList ORDER BY GroupName", conn);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) cboGroup.Items.Add(r["GroupName"].ToString());
                }
            }
            if (cboGroup.Items.Count > 0) cboGroup.SelectedIndex = 0;
        }

        private void CboGroup_SelectedIndexChanged(object sender, EventArgs e)
        {
            string g = cboGroup.SelectedItem?.ToString();
            if (g == null) return;

            if (g.Contains("-") && g.Split('-')[1].Length > 0 && char.IsDigit(g.Split('-')[1][0]))
                lblCourse.Text = g.Split('-')[1][0].ToString();
            else
                lblCourse.Text = "?";

            LoadPlan();
        }

        private void LoadPlan()
        {
            if (cboGroup.SelectedItem == null || cboSemester.SelectedItem == null) return;

            grid.Rows.Clear();
            string grp = cboGroup.SelectedItem.ToString();
            int sem = int.Parse(cboSemester.SelectedItem.ToString());

            using (var conn = DbHelper.GetConnection())
            {
                try
                {
                    conn.Open();
                    string sql = "SELECT * FROM AcademicPlan WHERE GroupID=? AND Semester=?";
                    var cmd = new OleDbCommand(sql, conn);
                    cmd.Parameters.AddWithValue("?", grp);
                    cmd.Parameters.AddWithValue("?", sem);

                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            int idx = grid.Rows.Add();
                            var row = grid.Rows[idx];

                            row.Cells["ID"].Value = r["PlanID"];
                            if (r["SubjectID"] != DBNull.Value) row.Cells["Subject"].Value = Convert.ToInt32(r["SubjectID"]);
                            if (r["LectureTeacher"] != DBNull.Value) row.Cells["LecT"].Value = Convert.ToInt32(r["LectureTeacher"]);
                            if (r["PracticeTeacher"] != DBNull.Value) row.Cells["PracT"].Value = Convert.ToInt32(r["PracticeTeacher"]);

                            // ВАЖНО: Используем правильные имена полей из твоей базы
                            int l = r["LectureInWeek"] != DBNull.Value ? Convert.ToInt32(r["LectureInWeek"]) : 0;
                            int la = r["LabsInWeek"] != DBNull.Value ? Convert.ToInt32(r["LabsInWeek"]) : 0;
                            int p = r["PracticeInWeek"] != DBNull.Value ? Convert.ToInt32(r["PracticeInWeek"]) : 0;

                            row.Cells["Lec"].Value = l;
                            row.Cells["Lab"].Value = la;
                            row.Cells["Prac"].Value = p;
                            row.Cells["Total"].Value = (l + la + p) * 17;
                            row.Cells["Sem"].Value = sem;
                        }
                    }
                }
                catch { }
            }
            UpdateRowNumbers();
        }

        private void Grid_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            var row = grid.Rows[e.RowIndex];

            if (grid.Columns[e.ColumnIndex].Name == "Lec" ||
                grid.Columns[e.ColumnIndex].Name == "Lab" ||
                grid.Columns[e.ColumnIndex].Name == "Prac")
            {
                int l = ParseInt(row.Cells["Lec"].Value);
                int la = ParseInt(row.Cells["Lab"].Value);
                int p = ParseInt(row.Cells["Prac"].Value);
                row.Cells["Total"].Value = (l + la + p) * 17;

                if (cboSemester.SelectedItem != null)
                    row.Cells["Sem"].Value = cboSemester.SelectedItem;
            }
        }

        private void UpdateRowNumbers()
        {
            foreach (DataGridViewRow row in grid.Rows)
            {
                if (!row.IsNewRow)
                    row.Cells["No"].Value = (row.Index + 1).ToString();
            }
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            if (cboGroup.SelectedItem == null) return;
            string grp = cboGroup.SelectedItem.ToString();
            int sem = int.Parse(cboSemester.SelectedItem.ToString());

            grid.EndEdit();

            using (var conn = DbHelper.GetConnection())
            {
                conn.Open();
                var trans = conn.BeginTransaction();

                try
                {
                    foreach (DataGridViewRow row in grid.Rows)
                    {
                        if (row.IsNewRow) continue;
                        if (row.Cells["Subject"].Value == null) continue;

                        int subjId = Convert.ToInt32(row.Cells["Subject"].Value);
                        int lec = ParseInt(row.Cells["Lec"].Value);
                        int lab = ParseInt(row.Cells["Lab"].Value);
                        int prac = ParseInt(row.Cells["Prac"].Value);

                        object idObj = row.Cells["ID"].Value;
                        object tL = row.Cells["LecT"].Value ?? DBNull.Value;
                        object tP = row.Cells["PracT"].Value ?? DBNull.Value;

                        if (idObj == null || idObj == DBNull.Value)
                        {
                            // INSERT
                            string sql = @"INSERT INTO AcademicPlan 
                            (GroupID, SubjectID, Semester, LectureInWeek, LabsInWeek, PracticeInWeek, LectureTeacher, PracticeTeacher)
                            VALUES (?, ?, ?, ?, ?, ?, ?, ?)";
                            var cmd = new OleDbCommand(sql, conn, trans);
                            cmd.Parameters.AddWithValue("?", grp);
                            cmd.Parameters.AddWithValue("?", subjId);
                            cmd.Parameters.AddWithValue("?", sem);
                            cmd.Parameters.AddWithValue("?", lec);
                            cmd.Parameters.AddWithValue("?", lab);
                            cmd.Parameters.AddWithValue("?", prac);
                            cmd.Parameters.AddWithValue("?", tL);
                            cmd.Parameters.AddWithValue("?", tP);
                            cmd.ExecuteNonQuery();
                        }
                        else
                        {
                            // UPDATE
                            string sql = @"UPDATE AcademicPlan SET 
                            SubjectID=?, LectureInWeek=?, LabsInWeek=?, PracticeInWeek=?, LectureTeacher=?, PracticeTeacher=? 
                            WHERE PlanID=?";
                            var cmd = new OleDbCommand(sql, conn, trans);
                            cmd.Parameters.AddWithValue("?", subjId);
                            cmd.Parameters.AddWithValue("?", lec);
                            cmd.Parameters.AddWithValue("?", lab);
                            cmd.Parameters.AddWithValue("?", prac);
                            cmd.Parameters.AddWithValue("?", tL);
                            cmd.Parameters.AddWithValue("?", tP);
                            cmd.Parameters.AddWithValue("?", idObj);
                            cmd.ExecuteNonQuery();
                        }
                    }
                    trans.Commit();
                    MessageBox.Show("План сохранен!", "Успех");
                    LoadPlan();
                }
                catch (Exception ex)
                {
                    trans.Rollback();
                    MessageBox.Show("Ошибка: " + ex.Message);
                }
            }
        }

        private void BtnDelete_Click(object sender, EventArgs e)
        {
            if (grid.CurrentRow == null || grid.CurrentRow.IsNewRow) return;
            if (MessageBox.Show("Удалить строку?", "Подтверждение", MessageBoxButtons.YesNo) == DialogResult.Yes)
            {
                object idObj = grid.CurrentRow.Cells["ID"].Value;
                if (idObj != null)
                {
                    using (var conn = DbHelper.GetConnection())
                    {
                        conn.Open();
                        new OleDbCommand($"DELETE FROM AcademicPlan WHERE PlanID={idObj}", conn).ExecuteNonQuery();
                    }
                }
                grid.Rows.Remove(grid.CurrentRow);
            }
        }

        private int ParseInt(object v) { return (v != null && int.TryParse(v.ToString(), out int r)) ? r : 0; }
    }
}