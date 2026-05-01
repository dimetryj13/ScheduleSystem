using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using ScheduleSystem.Data;

namespace ScheduleSystem.Models
{
    public class ScheduleOptimizer
    {
        private ScheduleRepository _repo = new ScheduleRepository();
        private const int WEEKS_IN_SEMESTER = 17;

        // Максимальный размер потока (групп в одной аудитории)
        private const int MAX_STREAM_SIZE = 3;

        public void GenerateSchedule(bool isAutumn)
        {
            // 1. ЗАГРУЗКА ДАННЫХ
            var allGroups = DataLoader.LoadGroups();
            var fullPlan = DataLoader.LoadAcademicPlan();
            // Загружаем уже существующее расписание (чтобы не ставить поверх ручных правок)
            var currentSchedule = _repo.GetAllSchedule();
            var itemsToSave = new List<ScheduleItem>();

            var allRooms = DataLoader.LoadRoomInfos();
            var allTeachers = DataLoader.LoadTeachers();
            var subjectRequirements = DataLoader.LoadSubjectRequirements();

            if (allRooms.Count == 0)
                allRooms.Add(new RoomInfo { Number = "101", HasComputers = false, Capacity = 100 });

            var groups = allGroups.Where(g => SpecialtyHelper.GetForm(g.Name) == EducationForm.FullTime).ToList();

            // 2. ГЕНЕРАЦИЯ ЗАДАЧ НА ОСНОВЕ ЧАСОВ (РАСЧЕСОВКА)
            var rawTasks = new List<ScheduleTask>();

            foreach (var group in groups)
            {
                // Фильтр семестра
                var groupPlan = fullPlan.Where(p => p.GroupName == group.Name).ToList();
                if (isAutumn) groupPlan = groupPlan.Where(p => p.Semester % 2 != 0).ToList();
                else groupPlan = groupPlan.Where(p => p.Semester % 2 == 0).ToList();

                foreach (var subj in groupPlan)
                {
                    bool dbRequiresPc = subjectRequirements.ContainsKey(subj.SubjectName) && subjectRequirements[subj.SubjectName];

                    // --- ЛЕКЦИИ ---
                    if (!string.IsNullOrEmpty(subj.TeacherLecture) && subj.LectureHours > 0)
                    {
                        // Расчет: 1 пара = 2 часа. 
                        // Если 34 часа лекций -> 17 пар -> 1 пара в неделю.
                        // Если 18 часов лекций -> 9 пар -> 1 пара раз в 2 недели.
                        double weeklyLoad = (subj.LectureHours / 2.0) / WEEKS_IN_SEMESTER;

                        if (weeklyLoad >= 0.85) // Почти каждую неделю (или чаще)
                        {
                            rawTasks.Add(CreateTask(group, subj, subj.TeacherLecture, true, false, TaskFrequency.EveryWeek));
                        }
                        else
                        {
                            // Мало часов - ставим в Числитель (Светлая). 
                            // Алгоритм потом попробует найти пару в Знаменатель (Темная) на это же место.
                            rawTasks.Add(CreateTask(group, subj, subj.TeacherLecture, true, false, TaskFrequency.OddWeek));
                        }
                    }

                    // --- ПРАКТИКИ / ЛАБЫ ---
                    string teacherP = !string.IsNullOrEmpty(subj.TeacherPractice) ? subj.TeacherPractice : "Вакансия";
                    int totalPracHours = subj.PracticeHours + subj.LabHours;

                    if (totalPracHours > 0)
                    {
                        double weeklyLoad = (totalPracHours / 2.0) / WEEKS_IN_SEMESTER;
                        bool needsComp = dbRequiresPc; // Если в базе галочка - нужен комп

                        if (weeklyLoad >= 0.85)
                        {
                            rawTasks.Add(CreateTask(group, subj, teacherP, false, needsComp, TaskFrequency.EveryWeek));
                        }
                        else
                        {
                            // Практики для баланса ставим по умолчанию в Знаменатель (Темная),
                            // чтобы они "спаривались" с лекциями, которые по умолчанию в Числителе.
                            rawTasks.Add(CreateTask(group, subj, teacherP, false, needsComp, TaskFrequency.EvenWeek));
                        }
                    }
                }
            }

            // 3. ГРУППИРОВКА В ПОТОКИ
            var combinedTasks = new List<CombinedTask>();

            // Группируем по (Предмет + Преподаватель + Тип + Частота)
            // Важно: Мы не можем объединить "Еженедельную" группу с "Мигалкой".
            var grouped = rawTasks.GroupBy(t => new { t.Subject.SubjectName, t.TeacherName, t.IsLecture, t.Frequency }).ToList();

            foreach (var grp in grouped)
            {
                if (grp.Key.TeacherName == "Вакансия" && !grp.Key.IsLecture)
                {
                    // Вакансии практик не объединяем
                    foreach (var t in grp) combinedTasks.Add(new CombinedTask { SubTasks = new List<ScheduleTask> { t }, IsStream = false, TeacherName = t.TeacherName, NeedsComputer = t.NeedsComputer, Frequency = t.Frequency });
                }
                else
                {
                    // Делим большие потоки по курсам и размеру
                    var byCourse = grp.GroupBy(t => GetCourseDigit(t.Group.Name));
                    foreach (var courseGroup in byCourse)
                    {
                        var courseTasks = courseGroup.ToList();
                        for (int i = 0; i < courseTasks.Count; i += MAX_STREAM_SIZE)
                        {
                            var chunk = courseTasks.Skip(i).Take(MAX_STREAM_SIZE).ToList();
                            combinedTasks.Add(new CombinedTask
                            {
                                SubTasks = chunk,
                                IsStream = chunk.Count > 1,
                                TeacherName = grp.Key.TeacherName,
                                NeedsComputer = chunk.Any(x => x.NeedsComputer),
                                Frequency = grp.Key.Frequency
                            });
                        }
                    }
                }
            }

            // 4. СОРТИРОВКА (СТРАТЕГИЯ ЗАПОЛНЕНИЯ)
            // Приоритет:
            // 1. Еженедельные Потоки (Самые "жирные" блоки)
            // 2. Еженедельные Практики с ПК (Дефицит ресурсов)
            // 3. Мигающие Потоки (Нужно искать пару)
            // 4. Мигающие Практики
            var sortedQueue = combinedTasks.OrderByDescending(t =>
            {
                int score = 0;
                if (t.Frequency == TaskFrequency.EveryWeek) score += 5000; // Сначала заполняем основу
                if (t.IsStream) score += 1000 + (t.SubTasks.Count * 100);
                if (t.NeedsComputer) score += 500;

                var tInfo = FindTeacherByName(allTeachers, t.TeacherName);
                if (tInfo != null && tInfo.AvailableDays.Count > 0 && tInfo.AvailableDays.Count <= 2) score += 2000; // Редкие преподы

                return score;
            }).ToList();

            // 5. РАСПРЕДЕЛЕНИЕ
            // Мы передаем currentSchedule по ссылке, он будет наполняться
            ProcessQueue(sortedQueue, currentSchedule, itemsToSave, allRooms, allTeachers);

            // 6. СОХРАНЕНИЕ
            if (itemsToSave.Count > 0)
            {
                _repo.SaveList(itemsToSave);
                MessageBox.Show($"Генерация завершена!\nДобавлено занятий: {itemsToSave.Count}", "Успех", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show("Нечего добавлять или нет свободных мест.", "Инфо", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void ProcessQueue(List<CombinedTask> queue, List<ScheduleItem> schedule, List<ScheduleItem> newItems,
                                  List<RoomInfo> rooms, List<TeacherInfo> teachers)
        {
            foreach (var task in queue)
            {
                if (IsTaskScheduled(task, schedule)) continue;

                // В зависимости от частоты, ищем слоты по-разному
                if (task.Frequency == TaskFrequency.EveryWeek)
                {
                    // Ищем слот, свободный И в числителе, И в знаменателе
                    TryFindFullSlot(task, schedule, newItems, rooms, teachers);
                }
                else
                {
                    // Ищем слот для конкретной недели (1 или 2)
                    // С приоритетом на "Заполнение дырок"
                    int weekType = (task.Frequency == TaskFrequency.OddWeek) ? 1 : 2;
                    TryFindHalfSlot(task, weekType, schedule, newItems, rooms, teachers);
                }
            }
        }

        // --- ПОИСК СЛОТА НА КАЖДУЮ НЕДЕЛЮ (FULL) ---
        private void TryFindFullSlot(CombinedTask task, List<ScheduleItem> schedule, List<ScheduleItem> newItems,
                                     List<RoomInfo> rooms, List<TeacherInfo> teachers)
        {
            var teacherInfo = FindTeacherByName(teachers, task.TeacherName);
            int dailyLimit = GetDailyLimit(teacherInfo);

            for (int day = 0; day < 6; day++)
            {
                if (!IsTeacherAvailableDay(teacherInfo, day)) continue;
                if (IsStudentOverload(task, day, 1, schedule, dailyLimit)) continue; // Проверяем перегруз хотя бы по 1 неделе

                for (int pair = 1; pair <= 6; pair++)
                {
                    if (ShouldSkipPair(task, pair, teacherInfo)) continue;

                    // ПРОВЕРКА: Свободно ли в ОБЕИХ неделях?
                    if (IsBusy(task, day, pair, 1, schedule)) continue;
                    if (IsBusy(task, day, pair, 2, schedule)) continue;

                    // Поиск аудитории
                    string room = FindRoom(task, day, pair, new[] { 1, 2 }, schedule, rooms);
                    if (room != null)
                    {
                        // Записываем ДВАЖДЫ (для 1 и 2 недели)
                        AddToSchedule(task, day, pair, 1, room, schedule, newItems);
                        AddToSchedule(task, day, pair, 2, room, schedule, newItems);
                        return;
                    }
                }
            }
        }

        // --- ПОИСК СЛОТА НА ОДНУ НЕДЕЛЮ (HALF) - ШАХМАТЫ ---
        private void TryFindHalfSlot(CombinedTask task, int weekType, List<ScheduleItem> schedule, List<ScheduleItem> newItems,
                                     List<RoomInfo> rooms, List<TeacherInfo> teachers)
        {
            var teacherInfo = FindTeacherByName(teachers, task.TeacherName);
            int dailyLimit = GetDailyLimit(teacherInfo);
            int otherWeek = (weekType == 1) ? 2 : 1;

            ScheduleSlot bestSlot = null;
            int bestScore = int.MinValue;

            for (int day = 0; day < 6; day++)
            {
                if (!IsTeacherAvailableDay(teacherInfo, day)) continue;
                if (IsStudentOverload(task, day, weekType, schedule, dailyLimit)) continue;

                for (int pair = 1; pair <= 6; pair++)
                {
                    if (ShouldSkipPair(task, pair, teacherInfo)) continue;
                    if (IsBusy(task, day, pair, weekType, schedule)) continue;

                    // Поиск аудитории только для ТЕКУЩЕЙ недели
                    // Но мы дадим БОНУС, если в противоположной неделе в этой аудитории уже кто-то сидит (закрываем дырку)

                    var possibleRooms = GetSuitableRooms(task, rooms);
                    foreach (var r in possibleRooms)
                    {
                        if (IsRoomBusy(r.Number, day, pair, weekType, schedule)) continue;

                        int score = CalculateScore(task, day, pair, weekType, schedule);

                        // !!! СТРАТЕГИЯ СПАРИВАНИЯ !!!
                        // Проверяем, что происходит в ЭТОЙ же аудитории в ДРУГУЮ неделю
                        bool otherWeekBusy = IsRoomBusy(r.Number, day, pair, otherWeek, schedule);
                        if (otherWeekBusy)
                        {
                            // Это ИДЕАЛЬНО. Мы нашли пару, где в числителе кто-то есть, а мы встанем в знаменатель.
                            // Аудитория работает эффективно.
                            score += 5000;
                        }

                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestSlot = new ScheduleSlot { Day = day, Pair = pair, Room = r.Number };
                        }
                    }
                }
            }

            if (bestSlot != null)
            {
                AddToSchedule(task, bestSlot.Day, bestSlot.Pair, weekType, bestSlot.Room, schedule, newItems);
            }
        }

        // --- ВСПОМОГАТЕЛЬНАЯ ЛОГИКА ---

        private ScheduleTask CreateTask(Group g, AcademicPlanItem s, string tName, bool isLec, bool pc, TaskFrequency freq)
        {
            return new ScheduleTask { Group = g, Subject = s, TeacherName = tName, IsLecture = isLec, NeedsComputer = pc, Frequency = freq };
        }

        private bool IsBusy(CombinedTask task, int d, int p, int w, List<ScheduleItem> schedule)
        {
            // Учитель занят?
            if (task.TeacherName != "Вакансия" && schedule.Any(s => s.TeacherName == task.TeacherName && s.DayOfWeek == d && s.PairNumber == p && s.WeekType == w)) return true;
            // Группы заняты?
            if (task.SubTasks.Any(sub => schedule.Any(s => s.GroupName == sub.Group.Name && s.DayOfWeek == d && s.PairNumber == p && s.WeekType == w))) return true;
            return false;
        }

        private string FindRoom(CombinedTask task, int d, int p, int[] weeks, List<ScheduleItem> schedule, List<RoomInfo> rooms)
        {
            var suitable = GetSuitableRooms(task, rooms);
            foreach (var r in suitable)
            {
                bool free = true;
                foreach (var w in weeks)
                {
                    if (schedule.Any(s => s.RoomNumber == r.Number && s.DayOfWeek == d && s.PairNumber == p && s.WeekType == w))
                    { free = false; break; }
                }
                if (free) return r.Number;
            }
            return null;
        }

        private List<RoomInfo> GetSuitableRooms(CombinedTask task, List<RoomInfo> rooms)
        {
            int capacity = task.SubTasks.Count * 25; // С запасом
            var list = rooms.Where(r => (!task.NeedsComputer || r.HasComputers) && r.Capacity >= capacity).ToList();
            if (list.Count == 0) list = rooms.Where(r => (!task.NeedsComputer || r.HasComputers)).OrderByDescending(r => r.Capacity).ToList();
            return list;
        }

        private bool IsRoomBusy(string rNum, int d, int p, int w, List<ScheduleItem> schedule)
        {
            return schedule.Any(s => s.RoomNumber == rNum && s.DayOfWeek == d && s.PairNumber == p && s.WeekType == w);
        }

        private void AddToSchedule(CombinedTask task, int d, int p, int w, string r, List<ScheduleItem> sch, List<ScheduleItem> newItems)
        {
            foreach (var sub in task.SubTasks)
            {
                var item = new ScheduleItem
                {
                    GroupName = sub.Group.Name,
                    DayOfWeek = d,
                    PairNumber = p,
                    WeekType = w,
                    SubjectName = sub.Subject.SubjectName,
                    TeacherName = task.TeacherName,
                    RoomNumber = r
                };
                sch.Add(item);
                newItems.Add(item);
            }
        }

        private int GetDailyLimit(TeacherInfo t)
        {
            if (t != null && t.AvailableDays.Count > 0 && t.AvailableDays.Count <= 2) return 5;
            return 4; // Стандарт 4 пары
        }

        private bool IsTeacherAvailableDay(TeacherInfo t, int day)
        {
            if (t == null) return true;
            if (!t.CanWork(day)) return false;
            if (day == 5 && t.AvailableDays.Any(d => d < 5)) return false; // Суббота только для "субботних"
            return true;
        }

        private bool IsStudentOverload(CombinedTask task, int d, int w, List<ScheduleItem> sch, int limit)
        {
            foreach (var sub in task.SubTasks)
            {
                if (sch.Count(s => s.GroupName == sub.Group.Name && s.DayOfWeek == d && s.WeekType == w) >= limit) return true;
            }
            return false;
        }

        private bool ShouldSkipPair(CombinedTask task, int p, TeacherInfo t)
        {
            bool isMaster = task.SubTasks.Any(s => SpecialtyHelper.GetLevel(s.Group.Name) == EducationLevel.Master);
            bool isRare = (t != null && t.AvailableDays.Count > 0 && t.AvailableDays.Count <= 2);
            if (p > 4 && !isMaster && !isRare) return true;
            return false;
        }

        private int CalculateScore(CombinedTask task, int day, int pair, int weekType, List<ScheduleItem> schedule)
        {
            int score = 0;
            foreach (var sub in task.SubTasks)
            {
                var pairs = schedule.Where(s => s.GroupName == sub.Group.Name && s.DayOfWeek == day && s.WeekType == weekType).Select(s => s.PairNumber).ToList();
                if (pairs.Count == 0)
                {
                    if (pair <= 2) score += 500; else score -= 500;
                }
                else
                {
                    int minDiff = pairs.Min(p => Math.Abs(p - pair));
                    if (minDiff == 1) { score += 1000; if (pairs.Count == 1) score += 2000; }
                    else score -= 5000;
                }
            }
            return score;
        }

        private bool IsTaskScheduled(CombinedTask task, List<ScheduleItem> schedule)
        {
            var rep = task.SubTasks.First();
            // Если задача EveryWeek, проверяем наличие в ЛЮБОЙ неделе (так как ставим сразу в обе)
            // Если задача Odd/Even, проверяем конкретно её неделю
            int checkWeek = (task.Frequency == TaskFrequency.EvenWeek) ? 2 : 1;
            return schedule.Any(s => s.GroupName == rep.Group.Name && s.SubjectName == rep.Subject.SubjectName && s.TeacherName == task.TeacherName && s.WeekType == checkWeek);
        }

        private TeacherInfo FindTeacherByName(List<TeacherInfo> list, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            string clean = name.Replace(" ", "").ToLower();
            return list.FirstOrDefault(t => t.Name.Replace(" ", "").ToLower() == clean);
        }

        private int GetCourseDigit(string gName)
        {
            try { return gName.Contains("-") && char.IsDigit(gName.Split('-')[1][0]) ? int.Parse(gName.Split('-')[1][0].ToString()) : 0; } catch { return 0; }
        }

        // --- ТИПЫ ДАННЫХ ---
        private enum TaskFrequency { EveryWeek, OddWeek, EvenWeek }

        private class ScheduleTask
        {
            public Group Group { get; set; }
            public AcademicPlanItem Subject { get; set; }
            public string TeacherName { get; set; }
            public bool IsLecture { get; set; }
            public bool NeedsComputer { get; set; }
            public TaskFrequency Frequency { get; set; }
        }

        private class CombinedTask
        {
            public List<ScheduleTask> SubTasks { get; set; }
            public bool IsStream { get; set; }
            public string TeacherName { get; set; }
            public bool NeedsComputer { get; set; }
            public TaskFrequency Frequency { get; set; }
        }

        private class ScheduleSlot { public int Day; public int Pair; public string Room; }
    }
}