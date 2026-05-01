using System;
using System.Data;
using System.Data.OleDb;
using System.Drawing;
using System.Windows.Forms;
using ScheduleSystem.Data;

namespace ScheduleSystem
{
    public partial class ClassroomsEditForm : Form
    {
        private DataGridView grid;
        private Button btnSave;

        public ClassroomsEditForm()
        {
            InitializeComponent();
            SetupUI();

            // Привязываем событие загрузки вручную, чтобы не было ошибок дизайнера
            this.Load += ClassroomsEditForm_Load;
        }

        private void ClassroomsEditForm_Load(object sender, EventArgs e)
        {
            LoadData();
        }

        private void SetupUI()
        {
            this.Text = "Управление Аудиторным фондом";
            this.Size = new Size(600, 500);
            this.StartPosition = FormStartPosition.CenterParent;

            // Кнопка Сохранить
            btnSave = new Button { Text = "💾 Сохранить изменения", Dock = DockStyle.Bottom, Height = 50, BackColor = Color.LightBlue, Font = new Font("Arial", 12, FontStyle.Bold) };
            btnSave.Click += BtnSave_Click;
            this.Controls.Add(btnSave);

            // Таблица
            grid = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = true };

            // 1. ID (Скрытая)
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colID", HeaderText = "ID", Visible = false });

            // 2. Номер аудитории
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colNum", HeaderText = "Номер аудитории", Width = 150 });

            // 3. Вместимость (Число)
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colCap", HeaderText = "Вместимость (чел.)", Width = 150 });

            // 4. Компьютеры (Галочка)
            var checkCol = new DataGridViewCheckBoxColumn { Name = "colPC", HeaderText = "Есть компьютеры?", Width = 120 };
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
                    // Берем данные прямо из таблицы Classrooms (см. твой скриншот image_e47904.png)
                    var cmd = new OleDbCommand("SELECT RoomID, RoomNumber, Capacity, HasComputers FROM Classrooms ORDER BY Capacity DESC", conn);

                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            int idx = grid.Rows.Add();
                            var row = grid.Rows[idx];

                            row.Cells["colID"].Value = r["RoomID"];
                            row.Cells["colNum"].Value = r["RoomNumber"].ToString();
                            row.Cells["colCap"].Value = r["Capacity"].ToString();

                            // Безопасное чтение галочки
                            bool hasPc = (r["HasComputers"] != DBNull.Value && Convert.ToBoolean(r["HasComputers"]));
                            row.Cells["colPC"].Value = hasPc;
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка загрузки аудиторий: " + ex.Message);
                }
            }
        }

        // --- СОХРАНЕНИЕ ---
        private void BtnSave_Click(object sender, EventArgs e)
        {
            grid.EndEdit(); // Завершаем редактирование

            using (var conn = DbHelper.GetConnection())
            {
                conn.Open();
                var trans = conn.BeginTransaction();

                try
                {
                    foreach (DataGridViewRow row in grid.Rows)
                    {
                        if (row.IsNewRow) continue;

                        // Читаем данные из ячеек
                        string num = row.Cells["colNum"].Value?.ToString();
                        string capStr = row.Cells["colCap"].Value?.ToString();
                        bool hasPc = (row.Cells["colPC"].Value != null && (bool)row.Cells["colPC"].Value);
                        object idObj = row.Cells["colID"].Value;

                        if (string.IsNullOrWhiteSpace(num)) continue; // Пропуск пустых строк

                        int capacity = 30; // Значение по умолчанию
                        int.TryParse(capStr, out capacity);

                        if (idObj == null || idObj == DBNull.Value)
                        {
                            // --- INSERT (Новая аудитория) ---
                            var cmd = new OleDbCommand("INSERT INTO Classrooms (RoomNumber, Capacity, HasComputers) VALUES (?, ?, ?)", conn, trans);
                            cmd.Parameters.AddWithValue("?", num);
                            cmd.Parameters.AddWithValue("?", capacity);
                            cmd.Parameters.AddWithValue("?", hasPc);
                            cmd.ExecuteNonQuery();
                        }
                        else
                        {
                            // --- UPDATE (Обновление старой) ---
                            int id = Convert.ToInt32(idObj);
                            var cmd = new OleDbCommand("UPDATE Classrooms SET RoomNumber=?, Capacity=?, HasComputers=? WHERE RoomID=?", conn, trans);
                            cmd.Parameters.AddWithValue("?", num);
                            cmd.Parameters.AddWithValue("?", capacity);
                            cmd.Parameters.AddWithValue("?", hasPc);
                            cmd.Parameters.AddWithValue("?", id);
                            cmd.ExecuteNonQuery();
                        }
                    }

                    trans.Commit();
                    MessageBox.Show("Список аудиторий обновлен!", "Успех");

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