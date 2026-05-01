using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ScheduleSystem.Data;
using ScheduleSystem.Models;

namespace ScheduleSystem
{
    public partial class ScheduleMatrixForm : Form
    {
        private List<Group> _sortedGroups;
        private ScheduleRepository _repo = new ScheduleRepository();

        // Элемент выбора сезона в меню
        private ToolStripComboBox _cmbSeason;

        // --- ПЕРЕМЕННЫЕ ЗУМА ---
        private float _zoomLevel = 1.0f;
        private const float ZOOM_STEP = 0.1f;
        private const float MIN_ZOOM = 0.5f;
        private const float MAX_ZOOM = 2.0f;

        private const int BASE_ROW_HEIGHT = 50;
        private const int BASE_HEADER_HEIGHT = 50;
        private const float BASE_FONT_SIZE_CONTENT = 9f;
        private const float BASE_FONT_SIZE_HEADER = 10f;
        private const float BASE_FONT_SIZE_DAY = 12f;
        private const float BASE_FONT_SIZE_PAIR = 14f;
        private const int BASE_WIDTH_DAY = 40;
        private const int BASE_WIDTH_PAIR = 50;
        private const int BASE_WIDTH_SUBJ = 170;
        private const int BASE_WIDTH_ROOM = 45;

        private Pen _thinPen = new Pen(Color.Gray, 1);
        private Pen _thickPen = new Pen(Color.Black, 3);

        public ScheduleMatrixForm()
        {
            InitializeComponent();

            // --- МЕНЮ С ВЫБОРОМ СЕЗОНА ---
            MenuStrip menu = new MenuStrip();

            // 1. Выпадающий список "Осень/Весна"
            _cmbSeason = new ToolStripComboBox();
            _cmbSeason.Items.AddRange(new object[] { "Осень", "Весна" });
            _cmbSeason.SelectedIndex = 0; // По умолчанию Осень
            _cmbSeason.DropDownStyle = ComboBoxStyle.DropDownList;

            // 2. Кнопки
            ToolStripMenuItem itemAuto = new ToolStripMenuItem("⚙️ Генерировать");
            itemAuto.Click += ItemAuto_Click;

            ToolStripMenuItem itemClear = new ToolStripMenuItem("🗑 Очистить всё");
            itemClear.Click += ItemClear_Click;

            ToolStripMenuItem itemRefresh = new ToolStripMenuItem("🔄 Обновить");
            itemRefresh.Click += (s, e) => { LoadScheduleFromDb(); };

            ToolStripMenuItem itemZoomInfo = new ToolStripMenuItem("🔍 Ctrl+Колесо");
            itemZoomInfo.Enabled = false;

            // НОВЫЙ ПУНКТ: НАСТРОЙКИ
            ToolStripMenuItem itemSettings = new ToolStripMenuItem("🛠 Настройки");

            // Подпункт: Преподаватели
            ToolStripMenuItem subTeachers = new ToolStripMenuItem("👨‍🏫 Преподаватели и График");
            subTeachers.Click += (s, e) => { new TeachersEditForm().ShowDialog(); };

            itemSettings.DropDownItems.Add(subTeachers);

            // ... (предыдущий код кнопки Преподаватели) ...

            // НОВЫЙ ПОДПУНКТ: АУДИТОРИИ
            ToolStripMenuItem subRooms = new ToolStripMenuItem("🏫 Аудиторный фонд");
            subRooms.Click += (s, e) => { new ClassroomsEditForm().ShowDialog(); };
           
            // ... (кнопки Преподаватели и Аудитории) ...

            // НОВЫЙ ПОДПУНКТ: ГРУППЫ
            ToolStripMenuItem subGroups = new ToolStripMenuItem("🎓 Студенческие группы");
            subGroups.Click += (s, e) => { new GroupsEditForm().ShowDialog(); };

            itemSettings.DropDownItems.Add(subGroups);
            
            // ... (кнопки Преподаватели, Аудитории, Группы) ...

            // НОВЫЙ ПОДПУНКТ: ПРЕДМЕТЫ
            ToolStripMenuItem subSubjects = new ToolStripMenuItem("📚 Справочник дисциплин");
            subSubjects.Click += (s, e) => { new SubjectsEditForm().ShowDialog(); };

            itemSettings.DropDownItems.Add(subSubjects);
            // ... (предыдущие кнопки) ...

            // НОВЫЙ ПОДПУНКТ: УЧЕБНЫЙ ПЛАН
            ToolStripMenuItem subPlan = new ToolStripMenuItem("📝 Редактор Учебного Плана");
            subPlan.Click += (s, e) => { new AcademicPlanEditForm().ShowDialog(); };

            itemSettings.DropDownItems.Add(subPlan);
            // ... (где создавались другие кнопки меню) ...

            // --- МЕНЮ ЭКСПОРТА ---
            ToolStripMenuItem itemExport = new ToolStripMenuItem("🖨 Экспорт");

            // Кнопка Excel
            ToolStripMenuItem subExcel = new ToolStripMenuItem("📗 Открыть в Excel");
            subExcel.Click += (s, e) =>
            {
                // Берем текущее расписание из репозитория
                var repo = new ScheduleSystem.Data.ScheduleRepository();
                var data = repo.GetAllSchedule();
                ScheduleExporter.Export(data, false); // false = не PDF, а Excel
            };

            // Кнопка PDF
            ToolStripMenuItem subPdf = new ToolStripMenuItem("📕 Сохранить как PDF");
            subPdf.Click += (s, e) =>
            {
                var repo = new ScheduleSystem.Data.ScheduleRepository();
                var data = repo.GetAllSchedule();
                ScheduleExporter.Export(data, true); // true = PDF
            };

            itemExport.DropDownItems.Add(subExcel);
            itemExport.DropDownItems.Add(subPdf);

            menu.Items.Add(itemExport);
            // ...
            // ...
            // ...
            itemSettings.DropDownItems.Add(subRooms);

            // ... (дальше добавление itemSettings в меню)
            // Добавляем в главное меню
            menu.Items.Add(itemSettings);
            // Добавляем в меню
            menu.Items.Add(_cmbSeason); // Сначала выбор сезона
            menu.Items.Add(itemAuto);   // Потом кнопка "Генерировать"
            menu.Items.Add(itemClear);
            menu.Items.Add(itemRefresh);
            menu.Items.Add(itemZoomInfo);

            this.Controls.Add(menu);
            this.MainMenuStrip = menu;

            this.Load += ScheduleMatrixForm_Load;

            typeof(DataGridView).InvokeMember("DoubleBuffered",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.SetProperty,
                null, dataGridView1, new object[] { true });

            dataGridView1.MouseWheel += DataGridView1_MouseWheel;
            dataGridView1.MouseDown += DataGridView1_MouseDown;
        }

        private void ScheduleMatrixForm_Load(object sender, EventArgs e)
        {
            LoadAndSortGroups();
            BuildColumns();
            BuildRows();
            ConfigureGrid();

            dataGridView1.CellPainting += DataGridView1_CellPainting;
            dataGridView1.Paint += DataGridView1_Paint;
            dataGridView1.Scroll += (s, ev) => dataGridView1.Invalidate();
            dataGridView1.CellDoubleClick += DataGridView1_CellDoubleClick;

            LoadScheduleFromDb();
        }

        // --- ЛОГИКА АВТО-ГЕНЕРАЦИИ ---
        private void ItemAuto_Click(object sender, EventArgs e)
        {
            string selectedSeason = _cmbSeason.SelectedItem.ToString();
            bool isAutumn = (selectedSeason == "Осень");

            if (MessageBox.Show($"Запустить генерацию для сезона: {selectedSeason}?\nПустые ячейки будут заполнены.", "Генерация", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                Cursor.Current = Cursors.WaitCursor;
                try
                {
                    ScheduleOptimizer optimizer = new ScheduleOptimizer();
                    // Передаем выбор пользователя в оптимизатор
                    optimizer.GenerateSchedule(isAutumn);

                    LoadScheduleFromDb();
                }
                catch (Exception ex) { MessageBox.Show("Ошибка: " + ex.Message); }
                finally { Cursor.Current = Cursors.Default; }
            }
        }

        // ... ВЕСЬ ОСТАЛЬНОЙ КОД БЕЗ ИЗМЕНЕНИЙ ...
        // (Zoom, Drawing, CellDoubleClick, LoadScheduleFromDb и т.д. остаются как были)

        private void DataGridView1_MouseWheel(object sender, MouseEventArgs e)
        {
            if (Control.ModifierKeys == Keys.Control)
            {
                if (e.Delta > 0) _zoomLevel += ZOOM_STEP;
                else _zoomLevel -= ZOOM_STEP;
                if (_zoomLevel < MIN_ZOOM) _zoomLevel = MIN_ZOOM;
                if (_zoomLevel > MAX_ZOOM) _zoomLevel = MAX_ZOOM;
                ApplyZoom();
                ((HandledMouseEventArgs)e).Handled = true;
            }
        }

        private void DataGridView1_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Middle)
            {
                _zoomLevel = 1.0f;
                ApplyZoom();
            }
        }

        private void ApplyZoom()
        {
            float currentContentSize = BASE_FONT_SIZE_CONTENT * _zoomLevel;
            float currentHeaderSize = BASE_FONT_SIZE_HEADER * _zoomLevel;

            dataGridView1.DefaultCellStyle.Font = new Font("Times New Roman", currentContentSize, FontStyle.Regular);
            dataGridView1.ColumnHeadersDefaultCellStyle.Font = new Font("Times New Roman", currentHeaderSize, FontStyle.Bold);

            int currentRowHeight = (int)(BASE_ROW_HEIGHT * _zoomLevel);
            int currentHeaderHeight = (int)(BASE_HEADER_HEIGHT * _zoomLevel);

            dataGridView1.ColumnHeadersHeight = currentHeaderHeight;
            foreach (DataGridViewRow row in dataGridView1.Rows) row.Height = currentRowHeight;

            if (dataGridView1.Columns.Contains("colDay")) dataGridView1.Columns["colDay"].Width = (int)(BASE_WIDTH_DAY * _zoomLevel);
            if (dataGridView1.Columns.Contains("colPair")) dataGridView1.Columns["colPair"].Width = (int)(BASE_WIDTH_PAIR * _zoomLevel);

            for (int i = 2; i < dataGridView1.Columns.Count; i += 2)
            {
                dataGridView1.Columns[i].Width = (int)(BASE_WIDTH_SUBJ * _zoomLevel);
                dataGridView1.Columns[i + 1].Width = (int)(BASE_WIDTH_ROOM * _zoomLevel);
            }
            dataGridView1.Invalidate();
        }

        private void ConfigureGrid()
        {
            dataGridView1.RowHeadersVisible = false;
            dataGridView1.AllowUserToResizeRows = false;
            dataGridView1.AllowUserToResizeColumns = false;
            dataGridView1.CellBorderStyle = DataGridViewCellBorderStyle.None;
            dataGridView1.BackgroundColor = Color.White;
            dataGridView1.DefaultCellStyle.SelectionBackColor = Color.FromArgb(220, 230, 240);
            dataGridView1.DefaultCellStyle.SelectionForeColor = Color.Black;
            dataGridView1.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            dataGridView1.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            ApplyZoom();
        }

        private void ItemClear_Click(object sender, EventArgs e)
        {
            if (MessageBox.Show("Удалить ВСЕ расписание?", "Очистка", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
            {
                using (var conn = DbHelper.GetConnection())
                {
                    conn.Open();
                    new System.Data.OleDb.OleDbCommand("DELETE FROM Schedule", conn).ExecuteNonQuery();
                }
                LoadScheduleFromDb();
            }
        }

        private void LoadScheduleFromDb()
        {
            foreach (DataGridViewRow row in dataGridView1.Rows)
                for (int c = 2; c < dataGridView1.Columns.Count; c++) row.Cells[c].Value = null;

            var schedule = _repo.GetAllSchedule();
            if (schedule.Count == 0) return;

            foreach (var lesson in schedule)
            {
                int groupIndex = _sortedGroups.FindIndex(g => g.Name == lesson.GroupName);
                if (groupIndex == -1) continue;

                int rowIndex = (lesson.DayOfWeek * 12) + ((lesson.PairNumber - 1) * 2) + (lesson.WeekType - 1);
                int colSubj = 2 + (groupIndex * 2);
                int colRoom = colSubj + 1;

                if (rowIndex >= 0 && rowIndex < dataGridView1.Rows.Count)
                {
                    dataGridView1.Rows[rowIndex].Cells[colSubj].Value = $"{lesson.SubjectName}\n({lesson.TeacherName})";
                    dataGridView1.Rows[rowIndex].Cells[colRoom].Value = lesson.RoomNumber;
                }
            }
            dataGridView1.Refresh();
        }

        private void DataGridView1_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 2) return;
            int groupIdx = (e.ColumnIndex - 2) / 2;
            if (groupIdx < 0 || groupIdx >= _sortedGroups.Count) return;
            var group = _sortedGroups[groupIdx];

            int dayIndex = e.RowIndex / 12;
            string[] days = { "Понедельник", "Вторник", "Среда", "Четверг", "Пятница", "Суббота" };
            string dayName = (dayIndex >= 0 && dayIndex < 6) ? days[dayIndex] : "???";

            int rowInDay = e.RowIndex % 12;
            int pairNum = (rowInDay / 2) + 1;
            int weekType = (e.RowIndex % 2 == 0) ? 1 : 2;
            string weekName = (weekType == 1) ? "Светлая неделя" : "Темная неделя";

            string currentSubj = "";
            string currentTeach = "";
            string currentRoom = "";

            int colSubj = 2 + (groupIdx * 2);
            object valSubj = dataGridView1.Rows[e.RowIndex].Cells[colSubj].Value;

            if (valSubj != null && !string.IsNullOrWhiteSpace(valSubj.ToString()))
            {
                string rawText = valSubj.ToString();
                var parts = rawText.Split(new char[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 0) currentSubj = parts[0].Trim();
                if (parts.Length > 1) currentTeach = parts[1].Trim().Trim('(', ')');
            }

            int colRoom = colSubj + 1;
            object valRoom = dataGridView1.Rows[e.RowIndex].Cells[colRoom].Value;
            if (valRoom != null) currentRoom = valRoom.ToString();

            using (AddLessonForm form = new AddLessonForm(group.Name, dayName, pairNum, weekName, currentSubj, currentTeach, currentRoom))
            {
                if (form.ShowDialog() == DialogResult.OK && form.IsSaved)
                {
                    _repo.SaveLesson(group.Name, dayIndex, pairNum, weekType, form.SelectedSubject, form.SelectedTeacher, form.SelectedRoom);
                    LoadScheduleFromDb();
                }
            }
        }

        private void LoadAndSortGroups()
        {
            var allGroups = DataLoader.LoadGroups();
            var fullTimeGroups = allGroups.Where(g => SpecialtyHelper.GetForm(g.Name) == EducationForm.FullTime).ToList();
            _sortedGroups = fullTimeGroups.OrderBy(g =>
            {
                var level = SpecialtyHelper.GetLevel(g.Name);
                return level == EducationLevel.Master ? 1 : 0;
            })
            .ThenByDescending(g => GetYearDigit(g.Name))
            .ThenBy(g => g.Name)
            .ToList();
        }

        private int GetYearDigit(string groupName)
        {
            try
            {
                if (!groupName.Contains("-")) return 0;
                string part = groupName.Split('-')[1];
                if (part.Length >= 2 && char.IsDigit(part[1])) return int.Parse(part[1].ToString());
                return 0;
            }
            catch { return 0; }
        }

        private void BuildColumns()
        {
            dataGridView1.Columns.Clear();
            dataGridView1.Columns.Add("colDay", "День");
            dataGridView1.Columns.Add("colPair", "Пара");
            dataGridView1.Columns["colDay"].Frozen = true;
            dataGridView1.Columns["colPair"].Frozen = true;

            foreach (var group in _sortedGroups)
            {
                int idxSubj = dataGridView1.Columns.Add($"g_{group.Name}_subj", group.Name);
                int idxRoom = dataGridView1.Columns.Add($"g_{group.Name}_room", "Ауд.");
            }
            dataGridView1.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            dataGridView1.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        }

        private void BuildRows()
        {
            dataGridView1.Rows.Clear();
            string[] days = { "ПОНЕДЕЛЬНИК", "ВТОРНИК", "СРЕДА", "ЧЕТВЕРГ", "ПЯТНИЦА", "СУББОТА" };
            foreach (var day in days)
            {
                for (int pair = 1; pair <= 6; pair++)
                {
                    int r1 = dataGridView1.Rows.Add();
                    dataGridView1.Rows[r1].Cells["colDay"].Value = day;
                    dataGridView1.Rows[r1].Cells["colPair"].Value = pair;

                    int r2 = dataGridView1.Rows.Add();
                    dataGridView1.Rows[r2].Cells["colDay"].Value = day;
                    dataGridView1.Rows[r2].Cells["colPair"].Value = pair;
                    dataGridView1.Rows[r2].DefaultCellStyle.BackColor = Color.FromArgb(245, 245, 245);
                }
            }
        }

        private void DataGridView1_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (e.ColumnIndex == 0 || e.ColumnIndex == 1) e.PaintBackground(e.CellBounds, false);
            else e.PaintBackground(e.CellBounds, true);
            e.Graphics.DrawLine(_thinPen, e.CellBounds.Right - 1, e.CellBounds.Top, e.CellBounds.Right - 1, e.CellBounds.Bottom);
            e.Graphics.DrawLine(_thinPen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);
            if (e.ColumnIndex == 0 || e.ColumnIndex == 1) e.Handled = true;
            else { e.PaintContent(e.CellBounds); e.Handled = true; }
        }

        private void DataGridView1_Paint(object sender, PaintEventArgs e)
        {
            int firstRow = dataGridView1.FirstDisplayedScrollingRowIndex;
            if (firstRow >= 0)
            {
                int lastRow = firstRow + dataGridView1.DisplayedRowCount(true);
                for (int i = firstRow; i <= lastRow && i < dataGridView1.Rows.Count; i++)
                {
                    if ((i + 1) % 12 == 0)
                    {
                        var rect = dataGridView1.GetRowDisplayRectangle(i, true);
                        if (rect.Height > 0) e.Graphics.DrawLine(_thickPen, rect.Left, rect.Bottom - 1, rect.Right, rect.Bottom - 1);
                    }
                }
            }
            var rectNav = dataGridView1.GetColumnDisplayRectangle(1, true);
            if (rectNav.Width > 0) e.Graphics.DrawLine(_thickPen, rectNav.Right - 1, 0, rectNav.Right - 1, dataGridView1.Height);

            int currentGroupIdx = 0;
            int firstCol = dataGridView1.FirstDisplayedScrollingColumnIndex;
            int lastCol = firstCol + dataGridView1.DisplayedColumnCount(true);

            for (int col = 3; col < dataGridView1.Columns.Count; col += 2)
            {
                bool isVisible = (col >= firstCol - 2 && col <= lastCol + 2);
                if (currentGroupIdx < _sortedGroups.Count - 1)
                {
                    Group currentGroup = _sortedGroups[currentGroupIdx];
                    Group nextGroup = _sortedGroups[currentGroupIdx + 1];
                    bool isMaster1 = SpecialtyHelper.GetLevel(currentGroup.Name) == EducationLevel.Master;
                    bool isMaster2 = SpecialtyHelper.GetLevel(nextGroup.Name) == EducationLevel.Master;
                    int year1 = GetYearDigit(currentGroup.Name);
                    int year2 = GetYearDigit(nextGroup.Name);
                    bool drawLine = false;
                    if (isMaster1 != isMaster2) drawLine = true;
                    else if (!isMaster1 && !isMaster2 && year1 != year2) drawLine = true;

                    if (drawLine && isVisible)
                    {
                        var rect = dataGridView1.GetColumnDisplayRectangle(col, true);
                        if (rect.Width > 0) e.Graphics.DrawLine(_thickPen, rect.Right - 1, 0, rect.Right - 1, dataGridView1.Height);
                    }
                }
                currentGroupIdx++;
            }
            DrawMergedText(e.Graphics);
        }

        private void DrawMergedText(Graphics g)
        {
            int firstRow = dataGridView1.FirstDisplayedScrollingRowIndex;
            if (firstRow < 0) return;
            int lastRow = firstRow + dataGridView1.DisplayedRowCount(true);

            Font fontDay = new Font("Times New Roman", BASE_FONT_SIZE_DAY * _zoomLevel, FontStyle.Bold);
            Font fontPair = new Font("Times New Roman", BASE_FONT_SIZE_PAIR * _zoomLevel, FontStyle.Bold);

            int startDayBlock = (firstRow / 12) * 12;
            for (int i = startDayBlock; i <= lastRow; i += 12)
            {
                if (i >= dataGridView1.Rows.Count) break;
                Rectangle rectDay = GetMergedRectangle(0, i, 12);
                if (rectDay.Height > 20 * _zoomLevel && rectDay.Bottom > 0)
                {
                    string dayText = dataGridView1.Rows[i].Cells["colDay"].Value?.ToString() ?? "";
                    DrawVerticalText(g, dayText, fontDay, rectDay);
                }
            }
            int startPairBlock = (firstRow / 2) * 2;
            for (int i = startPairBlock; i <= lastRow; i += 2)
            {
                if (i >= dataGridView1.Rows.Count) break;
                Rectangle rectPair = GetMergedRectangle(1, i, 2);
                if (rectPair.Height > 10 * _zoomLevel)
                {
                    string pairText = dataGridView1.Rows[i].Cells["colPair"].Value?.ToString() ?? "";
                    TextRenderer.DrawText(g, pairText, fontPair, rectPair, Color.Black, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }
        }

        private Rectangle GetMergedRectangle(int colIndex, int startRow, int count)
        {
            Rectangle res = Rectangle.Empty;
            for (int k = 0; k < count; k++)
            {
                int rowIndex = startRow + k;
                if (rowIndex >= dataGridView1.Rows.Count) break;
                Rectangle r = dataGridView1.GetCellDisplayRectangle(colIndex, rowIndex, false);
                if (r.Width == 0) continue;
                if (res == Rectangle.Empty) res = r;
                else res = Rectangle.Union(res, r);
            }
            return res;
        }

        private void DrawVerticalText(Graphics g, string text, Font font, Rectangle rect)
        {
            var state = g.Save();
            float cx = rect.X + rect.Width / 2f;
            float cy = rect.Y + rect.Height / 2f;
            g.SetClip(new Rectangle(0, 0, dataGridView1.Width, dataGridView1.Height));
            g.TranslateTransform(cx, cy);
            g.RotateTransform(-90);
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(text, font, Brushes.Black, 0, 0, sf);
            }
            g.Restore(state);
        }
    }
}