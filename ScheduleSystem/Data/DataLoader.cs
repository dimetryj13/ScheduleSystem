using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Windows.Forms;
using ScheduleSystem.Models;

namespace ScheduleSystem.Data
{
    public static class DataLoader
    {
        // --- КЭШИРОВАНИЕ СПРАВОЧНИКОВ ---
        private static Dictionary<int, string> _teacherMap = null;
        private static Dictionary<int, string> _subjectMap = null;

        // 1. ЗАГРУЗКА СЛОВАРЯ УЧИТЕЛЕЙ (ID -> ФИО)
        private static Dictionary<int, string> GetTeacherMap()
        {
            if (_teacherMap != null) return _teacherMap;
            _teacherMap = new Dictionary<int, string>();

            using (var conn = DbHelper.GetConnection())
            {
                try
                {
                    conn.Open();
                    // Таблица Teachers: TeacherID (счетчик), FullName (текст)
                    var cmd = new OleDbCommand("SELECT TeacherID, FullName FROM Teachers", conn);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            int id = Convert.ToInt32(r["TeacherID"]);
                            string name = r["FullName"].ToString();
                            if (!_teacherMap.ContainsKey(id)) _teacherMap.Add(id, name);
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка загрузки учителей: " + ex.Message);
                }
            }
            return _teacherMap;
        }

        // 2. ЗАГРУЗКА СЛОВАРЯ ПРЕДМЕТОВ (ID -> Название)
        private static Dictionary<int, string> GetSubjectMap()
        {
            if (_subjectMap != null) return _subjectMap;
            _subjectMap = new Dictionary<int, string>();

            using (var conn = DbHelper.GetConnection())
            {
                try
                {
                    conn.Open();
                    // Таблица Subjects: SubjectID (счетчик), SubjectName (текст)
                    var cmd = new OleDbCommand("SELECT SubjectID, SubjectName FROM Subjects", conn);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            int id = Convert.ToInt32(r["SubjectID"]);
                            string name = r["SubjectName"].ToString();
                            if (!_subjectMap.ContainsKey(id)) _subjectMap.Add(id, name);
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка загрузки предметов: " + ex.Message);
                }
            }
            return _subjectMap;
        }

        // 3. ЗАГРУЗКА ГРУПП (Только актуальные)
        public static List<Group> LoadGroups()
        {
            var list = new List<Group>();
            using (var conn = DbHelper.GetConnection())
            {
                try
                {
                    conn.Open();
                    // Фильтр: берем только те, где Actually = True (галочка стоит)
                    var sql = "SELECT GroupName, StudentCount FROM GroupsList WHERE Actually = True";
                    var cmd = new OleDbCommand(sql, conn);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            list.Add(new Group
                            {
                                Name = r["GroupName"].ToString(),
                                StudentCount = r["StudentCount"] != DBNull.Value ? Convert.ToInt32(r["StudentCount"]) : 20
                            });
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка загрузки групп: " + ex.Message);
                }
            }
            return list;
        }

        // 4. ЗАГРУЗКА АУДИТОРИЙ (Свойства)
        public static List<RoomInfo> LoadRoomInfos()
        {
            var list = new List<RoomInfo>();
            using (var conn = DbHelper.GetConnection())
            {
                try
                {
                    conn.Open();
                    var cmd = new OleDbCommand("SELECT RoomNumber, HasComputers, Capacity FROM Classrooms", conn);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            list.Add(new RoomInfo
                            {
                                Number = r["RoomNumber"].ToString(),
                                HasComputers = GetBool(r, "HasComputers"),
                                Capacity = r["Capacity"] != DBNull.Value ? Convert.ToInt32(r["Capacity"]) : 30
                            });
                        }
                    }
                }
                catch { }
            }
            // Сортировка: Сначала большие аудитории
            list.Sort((a, b) => b.Capacity.CompareTo(a.Capacity));
            return list;
        }

        // 5. ЗАГРУЗКА АУДИТОРИЙ (Просто список строк) - ВОТ ЭТОГО МЕТОДА НЕ ХВАТАЛО!
        public static List<string> LoadRooms()
        {
            var infos = LoadRoomInfos();
            var res = new List<string>();
            foreach (var i in infos) res.Add(i.Number);
            return res;
        }

        // 6. ЗАГРУЗКА УЧИТЕЛЕЙ С ГРАФИКОМ
        public static List<TeacherInfo> LoadTeachers()
        {
            var teachersMap = GetTeacherMap();
            var resultList = new List<TeacherInfo>();

            // 1. Создаем всех учителей
            foreach (var kvp in teachersMap)
            {
                resultList.Add(new TeacherInfo { Name = kvp.Value });
            }

            // 2. Накладываем график из TeacherDaysOff
            using (var conn = DbHelper.GetConnection())
            {
                try
                {
                    conn.Open();
                    // В TeacherDaysOff поле TeacherName - это числовой ID
                    var cmd = new OleDbCommand("SELECT TeacherName, Mon, Tue, Wed, Thu, Fri, Sat FROM TeacherDaysOff", conn);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            if (r["TeacherName"] != DBNull.Value)
                            {
                                int id = Convert.ToInt32(r["TeacherName"]);
                                if (teachersMap.ContainsKey(id))
                                {
                                    string name = teachersMap[id];
                                    var t = resultList.Find(x => x.Name == name);
                                    if (t != null)
                                    {
                                        if (GetBool(r, "Mon")) t.AvailableDays.Add(0);
                                        if (GetBool(r, "Tue")) t.AvailableDays.Add(1);
                                        if (GetBool(r, "Wed")) t.AvailableDays.Add(2);
                                        if (GetBool(r, "Thu")) t.AvailableDays.Add(3);
                                        if (GetBool(r, "Fri")) t.AvailableDays.Add(4);
                                        if (GetBool(r, "Sat")) t.AvailableDays.Add(5);
                                    }
                                }
                            }
                        }
                    }
                }
                catch { }
            }
            return resultList;
        }

        // 7. ТРЕБОВАНИЯ К КОМПЬЮТЕРАМ
        public static Dictionary<string, bool> LoadSubjectRequirements()
        {
            var reqs = new Dictionary<string, bool>();
            using (var conn = DbHelper.GetConnection())
            {
                try
                {
                    conn.Open();
                    var cmd = new OleDbCommand("SELECT SubjectName, RequiresComputers FROM Subjects", conn);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            string name = r["SubjectName"].ToString();
                            bool needPc = GetBool(r, "RequiresComputers");
                            if (!reqs.ContainsKey(name)) reqs[name] = needPc;
                        }
                    }
                }
                catch { }
            }
            return reqs;
        }

        // 8. ЗАГРУЗКА УЧЕБНОГО ПЛАНА (ИСПРАВЛЕНЫ ИМЕНА ПОЛЕЙ)
        public static List<AcademicPlanItem> LoadAcademicPlan()
        {
            var teachersMap = GetTeacherMap();
            var subjectsMap = GetSubjectMap();
            var list = new List<AcademicPlanItem>();

            using (var conn = DbHelper.GetConnection())
            {
                try
                {
                    conn.Open();
                    var sql = "SELECT * FROM AcademicPlan";
                    var cmd = new OleDbCommand(sql, conn);

                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var item = new AcademicPlanItem();

                            // Группа
                            item.GroupName = r["GroupID"].ToString();

                            // Предмет (ID -> Имя)
                            if (r["SubjectID"] != DBNull.Value)
                            {
                                int subjId = Convert.ToInt32(r["SubjectID"]);
                                if (subjectsMap.ContainsKey(subjId))
                                    item.SubjectName = subjectsMap[subjId];
                                else
                                    continue; // Пропускаем, если предмета нет в справочнике
                            }

                            // --- КРИТИЧЕСКОЕ ИСПРАВЛЕНИЕ ПОЛЕЙ ЧАСОВ ---
                            // Используем имена из твоей базы (LectureInWeek, PracticeInWeek...)
                            item.LectureHours = r["LectureInWeek"] != DBNull.Value ? Convert.ToInt32(r["LectureInWeek"]) : 0;
                            item.PracticeHours = r["PracticeInWeek"] != DBNull.Value ? Convert.ToInt32(r["PracticeInWeek"]) : 0;
                            item.LabHours = r["LabsInWeek"] != DBNull.Value ? Convert.ToInt32(r["LabsInWeek"]) : 0;

                            item.Semester = r["Semester"] != DBNull.Value ? Convert.ToInt32(r["Semester"]) : 1;

                            // Учителя (ID -> Имя)
                            if (r["LectureTeacher"] != DBNull.Value)
                            {
                                int tid = Convert.ToInt32(r["LectureTeacher"]);
                                if (teachersMap.ContainsKey(tid)) item.TeacherLecture = teachersMap[tid];
                            }

                            if (r["PracticeTeacher"] != DBNull.Value)
                            {
                                int tid = Convert.ToInt32(r["PracticeTeacher"]);
                                if (teachersMap.ContainsKey(tid)) item.TeacherPractice = teachersMap[tid];
                            }

                            // Добавляем, если есть нагрузка
                            if (item.LectureHours > 0 || item.PracticeHours > 0 || item.LabHours > 0)
                            {
                                list.Add(item);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка чтения учебного плана: " + ex.Message);
                }
            }
            return list;
        }

        // Вспомогательный метод
        private static bool GetBool(OleDbDataReader r, string col)
        {
            try
            {
                int i = r.GetOrdinal(col);
                if (r.IsDBNull(i)) return false;
                return Convert.ToBoolean(r.GetValue(i));
            }
            catch { return false; }
        }
    }
}