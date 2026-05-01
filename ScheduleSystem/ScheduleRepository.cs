using System;
using System.Collections.Generic;
using System.Data.OleDb;
using ScheduleSystem.Models; // <--- Подключаем, чтобы видеть ScheduleItem

namespace ScheduleSystem.Data // <--- ИСПРАВЛЕНО: Теперь репозиторий лежит в папке Data
{
    public class ScheduleRepository
    {
        // Метод для МАССОВОГО сохранения (быстрое)
        public void SaveList(List<ScheduleItem> newItems)
        {
            if (newItems.Count == 0) return;

            using (var conn = DbHelper.GetConnection())
            {
                conn.Open();
                using (var transaction = conn.BeginTransaction())
                {
                    try
                    {
                        string insertSql = @"
                        INSERT INTO Schedule (GroupName, DayOfWeek, PairNumber, WeekType, SubjectName, TeacherName, RoomNumber) 
                        VALUES (?, ?, ?, ?, ?, ?, ?)";

                        foreach (var item in newItems)
                        {
                            using (var cmd = new OleDbCommand(insertSql, conn, transaction))
                            {
                                // Используем .ToString(), чтобы избежать ошибок с null
                                cmd.Parameters.AddWithValue("?", item.GroupName ?? "");
                                cmd.Parameters.AddWithValue("?", item.DayOfWeek);
                                cmd.Parameters.AddWithValue("?", item.PairNumber);
                                cmd.Parameters.AddWithValue("?", item.WeekType);
                                cmd.Parameters.AddWithValue("?", item.SubjectName ?? "");
                                cmd.Parameters.AddWithValue("?", item.TeacherName ?? "");
                                cmd.Parameters.AddWithValue("?", item.RoomNumber ?? "");
                                cmd.ExecuteNonQuery();
                            }
                        }
                        transaction.Commit();
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }
        }

        // Метод сохранения одной пары
        public void SaveLesson(string groupName, int dayIndex, int pairNumber, int weekType, string subject, string teacher, string room)
        {
            using (var conn = DbHelper.GetConnection())
            {
                conn.Open();

                // 1. Удаляем старое
                string deleteSql = @"DELETE FROM Schedule 
                                     WHERE GroupName = ? AND DayOfWeek = ? AND PairNumber = ? AND WeekType = ?";
                using (var cmdDel = new OleDbCommand(deleteSql, conn))
                {
                    cmdDel.Parameters.AddWithValue("?", groupName);
                    cmdDel.Parameters.AddWithValue("?", dayIndex);
                    cmdDel.Parameters.AddWithValue("?", pairNumber);
                    cmdDel.Parameters.AddWithValue("?", weekType);
                    cmdDel.ExecuteNonQuery();
                }

                // 2. Добавляем новое (если предмет не пустой)
                if (!string.IsNullOrWhiteSpace(subject))
                {
                    string insertSql = @"INSERT INTO Schedule (GroupName, DayOfWeek, PairNumber, WeekType, SubjectName, TeacherName, RoomNumber) 
                                         VALUES (?, ?, ?, ?, ?, ?, ?)";
                    using (var cmdIn = new OleDbCommand(insertSql, conn))
                    {
                        cmdIn.Parameters.AddWithValue("?", groupName);
                        cmdIn.Parameters.AddWithValue("?", dayIndex);
                        cmdIn.Parameters.AddWithValue("?", pairNumber);
                        cmdIn.Parameters.AddWithValue("?", weekType);
                        cmdIn.Parameters.AddWithValue("?", subject);
                        cmdIn.Parameters.AddWithValue("?", teacher);
                        cmdIn.Parameters.AddWithValue("?", room);
                        cmdIn.ExecuteNonQuery();
                    }
                }
            }
        }

        // Метод получения всего расписания
        public List<ScheduleItem> GetAllSchedule()
        {
            var list = new List<ScheduleItem>();
            using (var conn = DbHelper.GetConnection())
            {
                try
                {
                    conn.Open();
                    string sql = "SELECT * FROM Schedule";
                    using (var cmd = new OleDbCommand(sql, conn))
                    {
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                list.Add(new ScheduleItem
                                {
                                    GroupName = reader["GroupName"].ToString(),
                                    DayOfWeek = Convert.ToInt32(reader["DayOfWeek"]),
                                    PairNumber = Convert.ToInt32(reader["PairNumber"]),
                                    WeekType = Convert.ToInt32(reader["WeekType"]),
                                    SubjectName = reader["SubjectName"].ToString(),
                                    TeacherName = reader["TeacherName"].ToString(),
                                    RoomNumber = reader["RoomNumber"].ToString()
                                });
                            }
                        }
                    }
                }
                catch { /* Игнорируем, если таблица пуста */ }
            }
            return list;
        }

        // Метод очистки
        public void ClearAll()
        {
            using (var conn = DbHelper.GetConnection())
            {
                conn.Open();
                new OleDbCommand("DELETE FROM Schedule", conn).ExecuteNonQuery();
            }
        }
    }
}