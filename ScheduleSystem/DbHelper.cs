using System;
using System.Data;
using System.Data.OleDb; // Работа с Access
using System.Windows.Forms; // Для MessageBox и Application.StartupPath
using System.IO;

namespace ScheduleSystem
{
    public static class DbHelper
    {
        // Строка подключения. 
        // Файл базы ищется рядом с .exe файлом (в папке bin/Debug)
        private static string connectionString = $@"Provider=Microsoft.ACE.OLEDB.12.0;Data Source={Application.StartupPath}\University.accdb;Persist Security Info=False;";

        // 1. Метод для получения подключения
        public static OleDbConnection GetConnection()
        {
            return new OleDbConnection(connectionString);
        }

        // 2. Метод для проверки связи (возвращает true/false)
        public static bool TestConnection()
        {
            using (OleDbConnection conn = GetConnection())
            {
                try
                {
                    conn.Open();
                    return true;
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Не удалось подключиться к базе данных:\n" + ex.Message, "Ошибка БД", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
            }
        }

        // 3. НОВЫЙ МЕТОД: Проверка и создание таблицы расписания
        public static void CheckAndCreateScheduleTable()
        {
            using (var conn = GetConnection())
            {
                try
                {
                    conn.Open();

                    // Попытка №1: Проверяем, существует ли таблица и все ли колонки на месте
                    var cmdCheck = new OleDbCommand("SELECT TOP 1 ScheduleID, GroupName, DayOfWeek, PairNumber, WeekType, SubjectName, TeacherName, RoomNumber FROM Schedule", conn);
                    cmdCheck.ExecuteNonQuery();

                    // Если код дошел сюда - значит таблица есть и она правильная. Ничего делать не надо.
                }
                catch
                {
                    // Если вылетела ошибка - значит таблицы нет или она старая/кривая.
                    // ПЕРЕСОЗДАЕМ ЕЁ.

                    // Шаг А: Удаляем старую (на всякий случай)
                    try
                    {
                        var cmdDrop = new OleDbCommand("DROP TABLE Schedule", conn);
                        cmdDrop.ExecuteNonQuery();
                    }
                    catch { /* Игнорируем ошибку, если таблицы и так не было */ }

                    // Шаг Б: Создаем новую таблицу с правильной структурой для "Шахматки"
                    string createSql = @"
                        CREATE TABLE Schedule (
                            ScheduleID AUTOINCREMENT PRIMARY KEY,
                            GroupName Text(50),
                            DayOfWeek Int,
                            PairNumber Int,
                            WeekType Int, 
                            SubjectName Text(150),
                            TeacherName Text(100),
                            RoomNumber Text(50)
                        )";

                    var cmdCreate = new OleDbCommand(createSql, conn);
                    cmdCreate.ExecuteNonQuery();
                }
            }
        }
        // Метод для проверки таблицы Аудиторий
        public static void CheckAndCreateClassroomsTable()
        {
            using (var conn = GetConnection())
            {
                try
                {
                    conn.Open();
                    var cmdCheck = new OleDbCommand("SELECT TOP 1 RoomNumber FROM Classrooms", conn);
                    cmdCheck.ExecuteNonQuery();
                }
                catch
                {
                    // Таблицы нет, создаем
                    try
                    {
                        var cmdCreate = new OleDbCommand("CREATE TABLE Classrooms (RoomID AUTOINCREMENT PRIMARY KEY, RoomNumber Text(50))", conn);
                        cmdCreate.ExecuteNonQuery();

                        // Добавляем стартовые данные, чтобы список не был пустым
                        string[] starters = { "101", "102", "201", "202", "Лекц.1", "Лекц.2", "Комп.Класс", "Спортзал" };
                        foreach (var r in starters)
                        {
                            var cmdInsert = new OleDbCommand($"INSERT INTO Classrooms (RoomNumber) VALUES ('{r}')", conn);
                            cmdInsert.ExecuteNonQuery();
                        }
                    }
                    catch { }
                }
            }
        }

        // Создаем таблицу преподавателей с их доступными днями
        public static void CheckAndCreateTeachersTable()
        {
            using (var conn = GetConnection())
            {
                try
                {
                    conn.Open();
                    var cmdCheck = new OleDbCommand("SELECT TOP 1 TeacherName FROM Teachers", conn);
                    cmdCheck.ExecuteNonQuery();
                }
                catch
                {
                    // Создаем таблицу: Имя, Дни (строка вида "1,2,3,4,5" - пн,вт,ср,чт,пт)
                    try
                    {
                        var cmdCreate = new OleDbCommand("CREATE TABLE Teachers (TeacherID AUTOINCREMENT PRIMARY KEY, TeacherName Text(100), AvailableDays Text(50))", conn);
                        cmdCreate.ExecuteNonQuery();

                        // Для теста не будем заполнять, пусть заполняется по ходу или будет считаться, что все свободны
                    }
                    catch { }
                }
            }
        }
    }
}