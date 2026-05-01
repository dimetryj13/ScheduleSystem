using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using ScheduleSystem.Data;
using ScheduleSystem.Models;
using Excel = Microsoft.Office.Interop.Excel;

namespace ScheduleSystem
{
    public static class ScheduleExporter
    {
        public static void Export(List<ScheduleItem> schedule, bool asPdf)
        {
            if (schedule == null || schedule.Count == 0)
            {
                MessageBox.Show("Расписание пустое, нечего экспортировать.", "Ошибка");
                return;
            }

            Excel.Application xlApp = null;
            Excel.Workbook xlWorkBook = null;
            Excel.Worksheet xlWorkSheet = null;

            try
            {
                // 1. Запускаем Excel
                xlApp = new Excel.Application();
                if (xlApp == null)
                {
                    MessageBox.Show("Excel не установлен на этом компьютере!");
                    return;
                }

                xlWorkBook = xlApp.Workbooks.Add();
                xlWorkSheet = (Excel.Worksheet)xlWorkBook.Worksheets.get_Item(1);

                // --- ИСПРАВЛЕНИЕ: НАСТРОЙКА ШРИФТА ЧЕРЕЗ CELLS ---
                // Применяем шрифт Times New Roman ко всем ячейкам листа сразу
                xlWorkSheet.Cells.Font.Name = "Times New Roman";
                xlWorkSheet.Cells.Font.Size = 10;

                // 2. Подготовка данных
                var groups = schedule.Select(s => s.GroupName).Distinct().OrderBy(g => g).ToList();
                string[] days = { "Понедельник", "Вторник", "Среда", "Четверг", "Пятница", "Суббота" };

                // --- ЗАГОЛОВКИ (ГРУППЫ) ---
                int colStart = 3; // Начинаем с 3-й колонки (1-День, 2-Пара)
                for (int i = 0; i < groups.Count; i++)
                {
                    xlWorkSheet.Cells[1, colStart + i] = groups[i];
                }

                // Жирный шрифт для заголовков
                var headerRange = xlWorkSheet.Range[xlWorkSheet.Cells[1, 1], xlWorkSheet.Cells[1, colStart + groups.Count - 1]];
                headerRange.Font.Bold = true;
                headerRange.Font.Size = 12;
                headerRange.HorizontalAlignment = Excel.XlHAlign.xlHAlignCenter;

                // --- ЗАПОЛНЕНИЕ СЕТКИ ---
                int currentRow = 2;

                for (int day = 0; day < 6; day++)
                {
                    int startDayRow = currentRow;

                    for (int pair = 1; pair <= 6; pair++)
                    {
                        // Пишем номер пары
                        xlWorkSheet.Cells[currentRow, 2] = pair;

                        // Заполняем группы
                        for (int gIdx = 0; gIdx < groups.Count; gIdx++)
                        {
                            string grp = groups[gIdx];

                            var items = schedule.Where(s => s.DayOfWeek == day && s.PairNumber == pair && s.GroupName == grp).ToList();

                            string cellText = "";
                            if (items.Count > 0)
                            {
                                var w1 = items.FirstOrDefault(s => s.WeekType == 1);
                                var w2 = items.FirstOrDefault(s => s.WeekType == 2);

                                if (w1 != null && w2 != null && w1.SubjectName == w2.SubjectName && w1.RoomNumber == w2.RoomNumber)
                                {
                                    // Одинаковые
                                    cellText = $"{w1.SubjectName}\n{w1.TeacherName}\nАуд. {w1.RoomNumber}";
                                }
                                else
                                {
                                    // Разные
                                    string t1 = w1 != null ? $"{w1.SubjectName} ({w1.RoomNumber})" : "---";
                                    string t2 = w2 != null ? $"{w2.SubjectName} ({w2.RoomNumber})" : "---";

                                    if (w1 == null && w2 == null) cellText = "";
                                    else if (w1 != null && w2 == null) cellText = t1 + "\n---";
                                    else if (w1 == null && w2 != null) cellText = "---\n" + t2;
                                    else cellText = $"{t1}\n----------------\n{t2}";
                                }
                            }

                            xlWorkSheet.Cells[currentRow, colStart + gIdx] = cellText;
                        }
                        currentRow++;
                    }

                    // Объединяем ячейки Дня Недели
                    var dayCell = xlWorkSheet.Range[xlWorkSheet.Cells[startDayRow, 1], xlWorkSheet.Cells[currentRow - 1, 1]];
                    dayCell.Merge();
                    dayCell.Value = days[day];
                    dayCell.Orientation = 90; // Вертикальный текст
                    dayCell.HorizontalAlignment = Excel.XlHAlign.xlHAlignCenter;
                    dayCell.VerticalAlignment = Excel.XlHAlign.xlHAlignCenter;
                    dayCell.Font.Bold = true;
                    dayCell.Font.Size = 12;
                }

                // --- ОФОРМЛЕНИЕ ---
                var fullTable = xlWorkSheet.Range[xlWorkSheet.Cells[1, 1], xlWorkSheet.Cells[currentRow - 1, colStart + groups.Count - 1]];
                fullTable.Borders.LineStyle = Excel.XlLineStyle.xlContinuous;
                fullTable.VerticalAlignment = Excel.XlHAlign.xlHAlignCenter;
                fullTable.HorizontalAlignment = Excel.XlHAlign.xlHAlignCenter;
                fullTable.WrapText = true;

                // Ширина колонок
                xlWorkSheet.Columns.AutoFit();
                ((Excel.Range)xlWorkSheet.Columns[1]).ColumnWidth = 5; // День
                ((Excel.Range)xlWorkSheet.Columns[2]).ColumnWidth = 3; // Пара

                // 3. ФИНАЛ: PDF или EXCEL
                if (asPdf)
                {
                    SaveFileDialog sfd = new SaveFileDialog();
                    sfd.Filter = "PDF Files|*.pdf";
                    sfd.FileName = "Расписание.pdf";

                    if (sfd.ShowDialog() == DialogResult.OK)
                    {
                        xlWorkSheet.PageSetup.Orientation = Excel.XlPageOrientation.xlLandscape;
                        xlWorkSheet.PageSetup.Zoom = false;
                        xlWorkSheet.PageSetup.FitToPagesWide = 1;
                        xlWorkSheet.PageSetup.FitToPagesTall = false;

                        xlWorkBook.ExportAsFixedFormat(Excel.XlFixedFormatType.xlTypePDF, sfd.FileName);
                        MessageBox.Show("PDF успешно сохранен!", "Успех");
                    }

                    xlWorkBook.Close(false);
                    xlApp.Quit();
                    ReleaseObject(xlWorkSheet);
                    ReleaseObject(xlWorkBook);
                    ReleaseObject(xlApp);
                }
                else
                {
                    xlApp.Visible = true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка экспорта: " + ex.Message);
                if (xlWorkBook != null) xlWorkBook.Close(false);
                if (xlApp != null) xlApp.Quit();
            }
        }

        private static void ReleaseObject(object obj)
        {
            try
            {
                System.Runtime.InteropServices.Marshal.ReleaseComObject(obj);
                obj = null;
            }
            catch
            {
                obj = null;
            }
            finally
            {
                GC.Collect();
            }
        }
    }
}