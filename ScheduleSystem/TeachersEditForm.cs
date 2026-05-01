using System;
using System.Data;
using System.Data.OleDb;
using System.Drawing;
using System.Windows.Forms;
using ScheduleSystem.Data;

namespace ScheduleSystem
{
    public partial class TeachersEditForm : Form
    {
        private DataGridView grid;
        private Button btnSave;

        public TeachersEditForm()
        {
            InitializeComponent();
            SetupUI();
            // LoadData() теперь вызывается в событии Load ниже
        }

        // ВОТ ЭТОТ МЕТОД, КОТОРЫЙ ИСКАЛА VISUAL STUDIO
        private void TeachersEditForm_Load(object sender, EventArgs e)
        {
            LoadData();
        }

        private void SetupUI()
        {
            this.Text = "Управление преподавателями и графиком";
            this.Size = new Size(950, 600);
            this.StartPosition = FormStartPosition.CenterParent;

            // Кнопка Сохранить
            btnSave = new Button { Text = "💾 Сохранить изменения", Dock = DockStyle.Bottom, Height = 50, BackColor = Color.LightGreen, Font = new Font("Arial", 12, FontStyle.Bold) };
            btnSave.Click += BtnSave_Click;
            this.Controls.Add(btnSave);

            // Таблица
            grid = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = true };

            // Колонки
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colID", HeaderText = "ID", Visible = false });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colName", HeaderText = "ФИО Преподавателя", Width = 250 });

            AddCheckCol("colMon", "ПН");
            AddCheckCol("colTue", "ВТ");
            AddCheckCol("colWed", "СР");
            AddCheckCol("colThu", "ЧТ");
            AddCheckCol("colFri", "ПТ");
            AddCheckCol("colSat", "СБ");

            this.Controls.Add(grid);
        }

        private void AddCheckCol(string name, string header)
        {
            var col = new DataGridViewCheckBoxColumn { Name = name, HeaderText = header, Width = 50 };
            grid.Columns.Add(col);
        }

        // --- ЗАГРУЗКА ДАННЫХ ---
        private void LoadData()
        {
            using (var conn = DbHelper.GetConnection())
            {
                try
                {
                    conn.Open();
                    // Объединяем таблицу имен и таблицу графика
                    string sql = @"
                        SELECT 
                            T.TeacherID, 
                            T.FullName, 
                            D.Mon, D.Tue, D.Wed, D.Thu, D.Fri, D.Sat 
                        FROM Teachers AS T 
                        LEFT JOIN TeacherDaysOff AS D ON T.TeacherID = D.TeacherName";

                    var cmd = new OleDbCommand(sql, conn);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            int idx = grid.Rows.Add();
                            var row = grid.Rows[idx];

                            row.Cells["colID"].Value = r["TeacherID"];
                            row.Cells["colName"].Value = r["FullName"].ToString();

                            SetCheck(row, "colMon", r["Mon"]);
                            SetCheck(row, "colTue", r["Tue"]);
                            SetCheck(row, "colWed", r["Wed"]);
                            SetCheck(row, "colThu", r["Thu"]);
                            SetCheck(row, "colFri", r["Fri"]);
                            SetCheck(row, "colSat", r["Sat"]);
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка загрузки: " + ex.Message);
                }
            }
        }

        private void SetCheck(DataGridViewRow row, string colName, object val)
        {
            row.Cells[colName].Value = (val != DBNull.Value && Convert.ToBoolean(val));
        }

        // --- СОХРАНЕНИЕ ---
        private void BtnSave_Click(object sender, EventArgs e)
        {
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

                        string name = row.Cells["colName"].Value?.ToString();
                        if (string.IsNullOrWhiteSpace(name)) continue;

                        object idObj = row.Cells["colID"].Value;
                        int teacherId = 0;

                        // 1. Сохраняем/Обновляем ПРЕПОДАВАТЕЛЯ
                        if (idObj == null || idObj == DBNull.Value)
                        {
                            // INSERT
                            var cmdIns = new OleDbCommand("INSERT INTO Teachers (FullName) VALUES (?)", conn, trans);
                            cmdIns.Parameters.AddWithValue("?", name);
                            cmdIns.ExecuteNonQuery();

                            var cmdId = new OleDbCommand("SELECT @@IDENTITY", conn, trans);
                            teacherId = Convert.ToInt32(cmdId.ExecuteScalar());
                        }
                        else
                        {
                            // UPDATE
                            teacherId = Convert.ToInt32(idObj);
                            var cmdUpd = new OleDbCommand("UPDATE Teachers SET FullName = ? WHERE TeacherID = ?", conn, trans);
                            cmdUpd.Parameters.AddWithValue("?", name);
                            cmdUpd.Parameters.AddWithValue("?", teacherId);
                            cmdUpd.ExecuteNonQuery();
                        }

                        // 2. Сохраняем ГРАФИК
                        var cmdDel = new OleDbCommand("DELETE FROM TeacherDaysOff WHERE TeacherName = ?", conn, trans);
                        cmdDel.Parameters.AddWithValue("?", teacherId);
                        cmdDel.ExecuteNonQuery();

                        string sqlGraph = "INSERT INTO TeacherDaysOff (TeacherName, Mon, Tue, Wed, Thu, Fri, Sat) VALUES (?, ?, ?, ?, ?, ?, ?)";
                        var cmdGraph = new OleDbCommand(sqlGraph, conn, trans);

                        cmdGraph.Parameters.AddWithValue("?", teacherId);
                        cmdGraph.Parameters.AddWithValue("?", IsChecked(row, "colMon"));
                        cmdGraph.Parameters.AddWithValue("?", IsChecked(row, "colTue"));
                        cmdGraph.Parameters.AddWithValue("?", IsChecked(row, "colWed"));
                        cmdGraph.Parameters.AddWithValue("?", IsChecked(row, "colThu"));
                        cmdGraph.Parameters.AddWithValue("?", IsChecked(row, "colFri"));
                        cmdGraph.Parameters.AddWithValue("?", IsChecked(row, "colSat"));

                        cmdGraph.ExecuteNonQuery();
                    }

                    trans.Commit();
                    MessageBox.Show("Данные успешно сохранены!", "Успех");

                    grid.Rows.Clear();
                    LoadData();
                }
                catch (Exception ex)
                {
                    trans.Rollback();
                    MessageBox.Show("Ошибка сохранения: " + ex.Message);
                }
            }
        }

        private bool IsChecked(DataGridViewRow row, string col)
        {
            var val = row.Cells[col].Value;
            if (val == null || val == DBNull.Value) return false;
            return (bool)val;
        }
    }
}