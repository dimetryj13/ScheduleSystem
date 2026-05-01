using System;
using System.Data;
using System.Data.OleDb;
using System.Drawing;
using System.Windows.Forms;
using ScheduleSystem.Data;

namespace ScheduleSystem
{
    public partial class GroupsEditForm : Form
    {
        private DataGridView grid;
        private Button btnSave;

        public GroupsEditForm()
        {
            InitializeComponent();
            SetupUI();
            this.Load += GroupsEditForm_Load;
        }

        private void GroupsEditForm_Load(object sender, EventArgs e)
        {
            LoadData();
        }

        private void SetupUI()
        {
            this.Text = "Управление студенческими группами";
            this.Size = new Size(800, 600);
            this.StartPosition = FormStartPosition.CenterParent;

            // Кнопка Сохранить
            btnSave = new Button { Text = "💾 Сохранить изменения", Dock = DockStyle.Bottom, Height = 50, BackColor = Color.LightYellow, Font = new Font("Arial", 12, FontStyle.Bold) };
            btnSave.Click += BtnSave_Click;
            this.Controls.Add(btnSave);

            // Таблица
            grid = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = true };

            // 1. ID (Скрытое поле "Код")
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colID", HeaderText = "ID", Visible = false });

            // 2. Название (КР-141 и т.д.)
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colName", HeaderText = "Название группы", Width = 200 });

            // 3. Количество студентов
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colCount", HeaderText = "Студентов", Width = 100 });

            // 4. Очное? (IsFullTime)
            var checkFull = new DataGridViewCheckBoxColumn { Name = "colFull", HeaderText = "Очное обучение?", Width = 120 };
            grid.Columns.Add(checkFull);

            // 5. Актуально? (Actually)
            var checkAct = new DataGridViewCheckBoxColumn { Name = "colAct", HeaderText = "Актуальна (Учится)?", Width = 120 };
            grid.Columns.Add(checkAct);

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
                    // Обрати внимание: поле [Код] нужно брать в квадратные скобки
                    var cmd = new OleDbCommand("SELECT [Код], GroupName, StudentCount, IsFullTime, Actually FROM GroupsList ORDER BY GroupName", conn);

                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            int idx = grid.Rows.Add();
                            var row = grid.Rows[idx];

                            row.Cells["colID"].Value = r["Код"]; // Читаем ID
                            row.Cells["colName"].Value = r["GroupName"].ToString();
                            row.Cells["colCount"].Value = r["StudentCount"].ToString();

                            // Галочки
                            row.Cells["colFull"].Value = GetBool(r, "IsFullTime");
                            row.Cells["colAct"].Value = GetBool(r, "Actually");
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка загрузки групп: " + ex.Message);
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

                        // Парсим количество студентов
                        int count = 20;
                        if (row.Cells["colCount"].Value != null)
                            int.TryParse(row.Cells["colCount"].Value.ToString(), out count);

                        bool isFull = (row.Cells["colFull"].Value != null && (bool)row.Cells["colFull"].Value);
                        bool isAct = (row.Cells["colAct"].Value != null && (bool)row.Cells["colAct"].Value);

                        if (idObj == null || idObj == DBNull.Value)
                        {
                            // INSERT
                            var sql = "INSERT INTO GroupsList (GroupName, StudentCount, IsFullTime, Actually) VALUES (?, ?, ?, ?)";
                            var cmd = new OleDbCommand(sql, conn, trans);
                            cmd.Parameters.AddWithValue("?", name);
                            cmd.Parameters.AddWithValue("?", count);
                            cmd.Parameters.AddWithValue("?", isFull);
                            cmd.Parameters.AddWithValue("?", isAct);
                            cmd.ExecuteNonQuery();
                        }
                        else
                        {
                            // UPDATE по полю [Код]
                            int id = Convert.ToInt32(idObj);
                            var sql = "UPDATE GroupsList SET GroupName=?, StudentCount=?, IsFullTime=?, Actually=? WHERE [Код]=?";
                            var cmd = new OleDbCommand(sql, conn, trans);
                            cmd.Parameters.AddWithValue("?", name);
                            cmd.Parameters.AddWithValue("?", count);
                            cmd.Parameters.AddWithValue("?", isFull);
                            cmd.Parameters.AddWithValue("?", isAct);
                            cmd.Parameters.AddWithValue("?", id);
                            cmd.ExecuteNonQuery();
                        }
                    }

                    trans.Commit();
                    MessageBox.Show("Список групп успешно обновлен!", "Успех");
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

        private bool GetBool(OleDbDataReader r, string col)
        {
            try { return r[col] != DBNull.Value && Convert.ToBoolean(r[col]); } catch { return false; }
        }
    }
}