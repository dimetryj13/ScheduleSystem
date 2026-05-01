using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ScheduleSystem.Models
{
    public class AcademicPlanItem
    {
        public int PlanId { get; set; }

        // Ссылки на другие объекты
        public string GroupName { get; set; }   // КР-151
        public string SubjectName { get; set; } // История
        public string TeacherLecture { get; set; } // Иванов И.И.
        public string TeacherPractice { get; set; } // Петров П.П.

        // Часы (важно для алгоритма!)
        public int TotalHours { get; set; }

        public int LectureHours { get; set; }  // Лекции (нужна большая аудитория)
        public int LabHours { get; set; }      // Лабораторные (нужны компьютеры!)
        public int PracticeHours { get; set; } // Практика (обычный класс)

        public int Semester { get; set; }
    }
}
