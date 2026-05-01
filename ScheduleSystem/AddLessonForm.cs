using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ScheduleSystem.Data;
using ScheduleSystem.Models;

namespace ScheduleSystem
{
    public partial class AddLessonForm : Form
    {
        public string SelectedSubject { get; private set; }
        public string SelectedTeacher { get; private set; }
        public string SelectedRoom { get; private set; }
        public bool IsSaved { get; private set; } = false;

        private ComboBox cmbSubject;
        private ComboBox cmbTeacher;
        private ComboBox cmbRoom;
        private Button btnSave;
        private Button btnCancel;

        private string _groupName;
        private List<AcademicPlanItem> _groupPlan;

        // НОВЫЙ КОНСТРУКТОР: принимает текущие значения (по умолчанию пустые)
        public AddLessonForm(string groupName, string day, int pair, string weekType,
                             string currentSubj = "", string currentTeach = "", string currentRoom = "")
        {
            InitializeComponent();
            _groupName = groupName;

            this.Text = string.IsNullOrEmpty(currentSubj) ? $"Добавить пару: {groupName}" : $"Редактировать: {groupName}";
            this.Size = new Size(400, 350);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;

            BuildUI(day, pair, weekType);
            LoadDataFromDb();

            // Подключаем событие
            cmbSubject.SelectedIndexChanged += CmbSubject_SelectedIndexChanged;

            // --- ЛОГИКА ПРЕД-ЗАПОЛНЕНИЯ ---
            if (!string.IsNullOrEmpty(currentSubj))
            {
                // 1. Ставим предмет. 
                // В этот момент сработает событие SelectedIndexChanged и подставит "дефолтного" учителя из плана.
                cmbSubject.Text = currentSubj;

                // 2. Если у нас был сохранен конкретный учитель, мы ПЕРЕЗАПИСЫВАЕМ дефолтного.
                // Таким образом, мы видим то, что было сохранено.
                if (!string.IsNullOrEmpty(currentTeach))
                {
                    cmbTeacher.Text = currentTeach;
                }
            }

            if (!string.IsNullOrEmpty(currentRoom))
            {
                cmbRoom.Text = currentRoom;
            }
        }

        private void BuildUI(string day, int pair, string weekType)
        {
            int top = 20;
            int h = 25;
            int lblW = 100;
            int ctrlW = 250;

            Label lblInfo = new Label() { Text = $"{day}, {pair}-я пара ({weekType})", Font = new Font("Segoe UI", 10, FontStyle.Bold), Location = new Point(20, top), AutoSize = true };
            this.Controls.Add(lblInfo);
            top += 40;

            this.Controls.Add(new Label() { Text = "Дисциплина:", Location = new Point(20, top), Size = new Size(lblW, h), TextAlign = ContentAlignment.MiddleLeft });
            cmbSubject = new ComboBox() { Location = new Point(120, top), Size = new Size(ctrlW, h), DropDownStyle = ComboBoxStyle.DropDownList };
            this.Controls.Add(cmbSubject);
            top += h + 15;

            this.Controls.Add(new Label() { Text = "Преподаватель:", Location = new Point(20, top), Size = new Size(lblW, h), TextAlign = ContentAlignment.MiddleLeft });
            cmbTeacher = new ComboBox() { Location = new Point(120, top), Size = new Size(ctrlW, h), DropDownStyle = ComboBoxStyle.DropDown };
            this.Controls.Add(cmbTeacher);
            top += h + 15;

            this.Controls.Add(new Label() { Text = "Аудитория:", Location = new Point(20, top), Size = new Size(lblW, h), TextAlign = ContentAlignment.MiddleLeft });
            cmbRoom = new ComboBox() { Location = new Point(120, top), Size = new Size(ctrlW, h), DropDownStyle = ComboBoxStyle.DropDown };
            this.Controls.Add(cmbRoom);
            top += h + 30;

            btnSave = new Button() { Text = "Сохранить", Location = new Point(120, top), Size = new Size(100, 35), DialogResult = DialogResult.OK };
            btnSave.Click += BtnSave_Click;
            btnCancel = new Button() { Text = "Отмена", Location = new Point(230, top), Size = new Size(100, 35), DialogResult = DialogResult.Cancel };

            this.Controls.Add(btnSave);
            this.Controls.Add(btnCancel);
            this.AcceptButton = btnSave;
            this.CancelButton = btnCancel;
        }

        private void LoadDataFromDb()
        {
            var fullPlan = DataLoader.LoadAcademicPlan();
            _groupPlan = fullPlan.Where(p => p.GroupName == _groupName).ToList();

            var subjects = _groupPlan.Select(p => p.SubjectName).Distinct().OrderBy(s => s).ToArray();
            cmbSubject.Items.AddRange(subjects);

            var allTeachers = fullPlan
                .Select(p => p.TeacherLecture)
                .Union(fullPlan.Select(p => p.TeacherPractice))
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct()
                .OrderBy(t => t)
                .ToArray();
            cmbTeacher.Items.AddRange(allTeachers);

            var dbRooms = DataLoader.LoadRooms();
            if (dbRooms.Count > 0) cmbRoom.Items.AddRange(dbRooms.ToArray());
            else cmbRoom.Items.Add("Нет данных");
        }

        private void CmbSubject_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbSubject.SelectedItem == null) return;
            string selectedSubj = cmbSubject.SelectedItem.ToString();
            var planItem = _groupPlan.FirstOrDefault(p => p.SubjectName == selectedSubj);

            if (planItem != null)
            {
                string teacher = planItem.TeacherLecture;
                if (string.IsNullOrWhiteSpace(teacher)) teacher = planItem.TeacherPractice;

                if (!string.IsNullOrWhiteSpace(teacher)) cmbTeacher.Text = teacher;
                else cmbTeacher.Text = "";
            }
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            SelectedSubject = cmbSubject.Text;
            SelectedTeacher = cmbTeacher.Text;
            SelectedRoom = cmbRoom.Text;

            if (string.IsNullOrWhiteSpace(SelectedSubject))
            {
                MessageBox.Show("Выберите дисциплину!");
                return;
            }
            IsSaved = true;
            this.Close();
        }
    }
}