using System;
using System.Data;
using System.Data.OleDb;
using System.Drawing;
using System.Windows.Forms;
using ScheduleSystem.Data;

namespace ScheduleSystem
{
    public partial class SubjectsEditForm : Form
    {
        private DataGridView grid;
        private Button btnSave;

        public SubjectsEditForm()
        {
            InitializeComponent();
            SetupUI();
            this.Load += SubjectsEditForm_Load;
        }

        private void SubjectsEditForm_Load(object sender, EventArgs e)
        {
            LoadData();
        }

        private void SetupUI()
        {
            this.Text = "Справочник дисциплин";
            this.Size = new Size(700, 600);
            this.StartPosition = FormStartPosition.CenterParent;

            // Кнопка Сохранить
            btnSave = new Button { Text = "💾 Сохранить изменения", Dock = DockStyle.Bottom, Height = 50, BackColor = Color.LightCoral, Font = new Font("Arial", 12, FontStyle.Bold) };
            btnSave.Click += BtnSave_Click;
            this.Controls.Add(btnSave);

            // Таблица
            grid = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = true };

            // 1. ID (Скрытое)
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colID", HeaderText = "ID", Visible = false });

            // 2. Название предмета
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colName", HeaderText = "Название дисциплины", Width = 400 });

            // 3. Требуется ПК? (RequiresComputers)
            var checkCol = new DataGridViewCheckBoxColumn { Name = "colPC", HeaderText = "Нужен Комп. класс?", Width = 150 };
            grid.Columns.Add(checkCol);

            this.Controls.Add(grid);
        }

        // --- ЗАГРУЗКА ---
        private void LoadData()
        {
            using (var conn = DbHelper.GetConnection())
            {
                try
                {
                    conn.Open();
                    // См. скриншот image_52d1ae.png
                    var cmd = new OleDbCommand("SELECT SubjectID, SubjectName, RequiresComputers FROM Subjects ORDER BY SubjectName", conn);

                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            int idx = grid.Rows.Add();
                            var row = grid.Rows[idx];

                            row.Cells["colID"].Value = r["SubjectID"];
                            row.Cells["colName"].Value = r["SubjectName"].ToString();

                            // Галочка (безопасное чтение)
                            bool needPc = (r["RequiresComputers"] != DBNull.Value && Convert.ToBoolean(r["RequiresComputers"]));
                            row.Cells["colPC"].Value = needPc;
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка загрузки предметов: " + ex.Message);
                }
            }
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
                        bool needPc = (row.Cells["colPC"].Value != null && (bool)row.Cells["colPC"].Value);

                        if (idObj == null || idObj == DBNull.Value)
                        {
                            // INSERT (Новый предмет)
                            var sql = "INSERT INTO Subjects (SubjectName, RequiresComputers) VALUES (?, ?)";
                            var cmd = new OleDbCommand(sql, conn, trans);
                            cmd.Parameters.AddWithValue("?", name);
                            cmd.Parameters.AddWithValue("?", needPc);
                            cmd.ExecuteNonQuery();
                        }
                        else
                        {
                            // UPDATE (Обновление)
                            int id = Convert.ToInt32(idObj);
                            var sql = "UPDATE Subjects SET SubjectName=?, RequiresComputers=? WHERE SubjectID=?";
                            var cmd = new OleDbCommand(sql, conn, trans);
                            cmd.Parameters.AddWithValue("?", name);
                            cmd.Parameters.AddWithValue("?", needPc);
                            cmd.Parameters.AddWithValue("?", id);
                            cmd.ExecuteNonQuery();
                        }
                    }

                    trans.Commit();
                    MessageBox.Show("Справочник предметов обновлен!", "Успех");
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
    }
}