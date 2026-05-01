using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ScheduleSystem.Models
{
    public class TeacherInfo
    {
        public string Name { get; set; }
        public List<int> AvailableDays { get; set; } = new List<int>(); // 0=ПН, 1=ВТ...

        // Если список пуст - считаем, что может в любой день
        public bool CanWork(int day)
        {
            if (AvailableDays.Count == 0) return true;
            return AvailableDays.Contains(day);
        }
    }
}
